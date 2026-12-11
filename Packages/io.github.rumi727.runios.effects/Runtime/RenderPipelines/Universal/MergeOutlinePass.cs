#nullable enable
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using OutlineProfile = RuniOS.Effects.MergeOutlineEffect.OutlineProfile;

namespace RuniOS.Effects
{
    /// <summary>
    /// <see cref="MergeOutlineEffect"/>의 URP 백엔드. 프로필마다 <see cref="MergeOutlineDrawer"/>의 패스들을 RenderGraph에 기록함.
    /// 중간 텍스처는 모두 RenderGraph 임시 텍스처라서 수명이 겹치지 않는 프로필끼리 메모리를 공유함
    /// </summary>
    sealed class MergeOutlinePass : ScriptableRenderPass
    {
        sealed class MaskData
        {
            public Camera camera = null!;
            public TextureHandle mask;
            public RectInt rect;
            public readonly List<MergeOutlineTarget> targets = new();
        }

        sealed class FullscreenData
        {
            public OutlineProfile profile = null!;
            public Material material = null!;
            public int pass;
            public TextureHandle mask;
            public TextureHandle source;
            public int sourceProperty;
            public float stepSize;
            public Vector2Int maskSize;
            public Vector2Int lowSize;
            public RectInt lowRect;
            public RectInt scissor;
        }

        static readonly List<MergeOutlineTarget> targets = new();
        static readonly MaterialPropertyBlock block = new();

        public MergeOutlinePass()
        {
            // 기존 빌트인의 ImageEffectOpaque와 같은 시점 (불투명 뒤, 투명 앞)
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            // 백버퍼에 바로 그리면 Y 방향이 마스크와 달라지므로 항상 중간 텍스처를 씀
            requiresIntermediateTexture = true;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var cameraData = frameData.Get<UniversalCameraData>();
            var resourceData = frameData.Get<UniversalResourceData>();

            Camera camera = cameraData.camera;
            MergeOutlineEffect? effect = MergeOutlineUniversalHook.GetEffect(camera);
            if (effect == null)
                return;

            TextureDesc colorDesc = renderGraph.GetTextureDesc(resourceData.activeColorTexture);
            Vector2Int size = new Vector2Int(colorDesc.width, colorDesc.height);

            for (int i = 0; i < effect.profiles.Count; i++)
            {
                OutlineProfile profile = effect.profiles[i];
                if (!MergeOutlineDrawer.CollectTargets(camera, profile, i, size, targets, out RectInt rect))
                    continue;

                Material? material = MergeOutlineDrawer.GetMaterial(profile.visibility);
                if (material == null)
                    return;

                TextureHandle mask = RecordMask(renderGraph, camera, size, rect);

                Vector2Int lowSize = MergeOutlineDrawer.GetLowSize(profile, size);
                RectInt lowRect = MergeOutlineDrawer.GetLowRect(profile, rect, lowSize);

                var lowDesc = new TextureDesc(lowSize.x, lowSize.y) { filterMode = FilterMode.Point };
                TextureHandle result;
                int resultProperty;
                int compositePass;

                if (profile.shape == OutlineShape.SoftBlur)
                {
                    lowDesc.format = MergeOutlineDrawer.BlurFormat;
                    lowDesc.filterMode = FilterMode.Bilinear;
                    lowDesc.name = "MergeOutline Blur";
                    TextureHandle current = renderGraph.CreateTexture(lowDesc);
                    TextureHandle next = renderGraph.CreateTexture(lowDesc);

                    RecordFullscreen(renderGraph, "MergeOutline Blur Prepare", MergeOutlineDrawer.BlurPreparePass, current, default, 0, 0, profile, material, mask, size, lowSize, lowRect, lowRect);
                    for (int k = 0; k < profile.iterations; k++)
                    {
                        RecordFullscreen(renderGraph, "MergeOutline Blur Horizontal", MergeOutlineDrawer.BlurHorizontalPass, next, current, MergeOutlineDrawer.blurProperty, 0, profile, material, mask, size, lowSize, lowRect, lowRect);
                        RecordFullscreen(renderGraph, "MergeOutline Blur Vertical", MergeOutlineDrawer.BlurVerticalPass, current, next, MergeOutlineDrawer.blurProperty, 0, profile, material, mask, size, lowSize, lowRect, lowRect);
                    }

                    result = current;
                    resultProperty = MergeOutlineDrawer.blurProperty;
                    compositePass = MergeOutlineDrawer.BlurCompositePass;
                }
                else
                {
                    lowDesc.format = MergeOutlineDrawer.SeedFormat;
                    lowDesc.name = "MergeOutline Seeds";
                    TextureHandle current = renderGraph.CreateTexture(lowDesc);
                    TextureHandle next = renderGraph.CreateTexture(lowDesc);

                    RecordFullscreen(renderGraph, "MergeOutline JFA Init", MergeOutlineDrawer.JfaInitPass, current, default, 0, 0, profile, material, mask, size, lowSize, lowRect, lowRect);
                    for (int step = MergeOutlineDrawer.GetJfaStartStep(profile); step >= 1; step >>= 1)
                    {
                        RecordFullscreen(renderGraph, "MergeOutline JFA Flood", MergeOutlineDrawer.JfaFloodPass, next, current, MergeOutlineDrawer.seedsProperty, step, profile, material, mask, size, lowSize, lowRect, lowRect);
                        (current, next) = (next, current);
                    }

                    result = current;
                    resultProperty = MergeOutlineDrawer.seedsProperty;
                    compositePass = MergeOutlineDrawer.JfaCompositePass;
                }

                RecordComposite(renderGraph, resourceData, compositePass, result, resultProperty, profile, material, mask, size, lowSize, lowRect, rect);
            }
        }

        // 렌더러마다 알파 텍스처를 전역으로 바꿔야 해서 CommandBuffer를 쓰는 unsafe 패스로 그림
        static TextureHandle RecordMask(RenderGraph renderGraph, Camera camera, Vector2Int size, RectInt rect)
        {
            var desc = new TextureDesc(size.x, size.y) { depthBufferBits = DepthBits.Depth32, filterMode = FilterMode.Point, name = "MergeOutline Mask" };
            TextureHandle mask = renderGraph.CreateTexture(desc);

            using var builder = renderGraph.AddUnsafePass<MaskData>("MergeOutline Mask", out var data);
            data.camera = camera;
            data.mask = mask;
            data.rect = rect;
            data.targets.Clear();
            data.targets.AddRange(targets);

            builder.UseTexture(mask, AccessFlags.Write);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (MaskData data, UnsafeGraphContext context) =>
            {
                CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                CoreUtils.SetRenderTarget(cmd, (RTHandle)data.mask, ClearFlag.Depth);
                MergeOutlineDrawer.DrawMask(cmd, data.camera, data.targets, data.rect);
            });

            return mask;
        }

        static void RecordFullscreen(RenderGraph renderGraph, string name, int pass, TextureHandle target, TextureHandle source, int sourceProperty, float stepSize, OutlineProfile profile, Material material, TextureHandle mask, Vector2Int maskSize, Vector2Int lowSize, RectInt lowRect, RectInt scissor)
        {
            using var builder = renderGraph.AddRasterRenderPass<FullscreenData>(name, out var data);
            Fill(data, pass, source, sourceProperty, stepSize, profile, material, mask, maskSize, lowSize, lowRect, scissor);

            builder.SetRenderAttachment(target, 0);
            builder.UseTexture(mask);
            if (source.IsValid())
                builder.UseTexture(source);
            builder.SetRenderFunc(static (FullscreenData data, RasterGraphContext context) => Draw(data, context.cmd));
        }

        static void RecordComposite(RenderGraph renderGraph, UniversalResourceData resourceData, int pass, TextureHandle source, int sourceProperty, OutlineProfile profile, Material material, TextureHandle mask, Vector2Int maskSize, Vector2Int lowSize, RectInt lowRect, RectInt scissor)
        {
            using var builder = renderGraph.AddRasterRenderPass<FullscreenData>("MergeOutline Composite", out var data);
            Fill(data, pass, source, sourceProperty, 0, profile, material, mask, maskSize, lowSize, lowRect, scissor);

            builder.SetRenderAttachment(resourceData.activeColorTexture, 0);
            // 셰이더가 대상의 깊이를 SV_Depth로 내보내 카메라 깊이와 하드웨어로 비교함 (깊이 텍스처 복사가 필요 없음)
            builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.Read);
            builder.UseTexture(mask);
            builder.UseTexture(source);
            builder.SetRenderFunc(static (FullscreenData data, RasterGraphContext context) => Draw(data, context.cmd));
        }

        static void Fill(FullscreenData data, int pass, TextureHandle source, int sourceProperty, float stepSize, OutlineProfile profile, Material material, TextureHandle mask, Vector2Int maskSize, Vector2Int lowSize, RectInt lowRect, RectInt scissor)
        {
            data.profile = profile;
            data.material = material;
            data.pass = pass;
            data.mask = mask;
            data.source = source;
            data.sourceProperty = sourceProperty;
            data.stepSize = stepSize;
            data.maskSize = maskSize;
            data.lowSize = lowSize;
            data.lowRect = lowRect;
            data.scissor = scissor;
        }

        static void Draw(FullscreenData data, RasterCommandBuffer cmd)
        {
            MergeOutlineDrawer.SetupBlock(block, data.profile, data.mask, data.maskSize, data.lowSize, data.lowRect);
            if (data.source.IsValid())
                block.SetTexture(data.sourceProperty, data.source);
            block.SetFloat(MergeOutlineDrawer.stepSizeProperty, data.stepSize);

            MergeOutlineDrawer.DrawFullscreen(cmd, data.material, data.pass, block, data.scissor);
        }
    }
}
