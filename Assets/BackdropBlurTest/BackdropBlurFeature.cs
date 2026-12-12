#nullable enable
using RuniOS.Utility;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 투명 오브젝트를 그리기 직전의 카메라 화면으로 블러 피라미드(밉 체인)를 만들어 전역 텍스처 <c>_BackdropBlurTexture</c>로 내보냅니다.
/// UI 셰이더는 원하는 블러 반경에 맞는 밉 레벨을 골라 읽기만 하면 되므로, 반경이 커져도 샘플 수가 늘지 않습니다.
/// </summary>
public sealed class BackdropBlurFeature : ScriptableRendererFeature
{
    const int levelCountLimit = 10;

    [SerializeField] RenderPassEvent renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
    [SerializeField, Range(1, levelCountLimit)] int maxLevelCount = 8;

    BackdropBlurPass? pass;
    Material? material;



    public override void Create()
    {
        // Create는 인스펙터에서 값을 바꿀 때마다 다시 불리므로, 이전에 만든 패스의 텍스처와 머티리얼을 먼저 정리합니다.
        Dispose(true);

        Shader shader = Resources.Load<Shader>("BackdropBlurTest/BackdropBlurDownsample");
        material = CoreUtils.CreateEngineMaterial(shader);

        pass = new BackdropBlurPass(material) { renderPassEvent = renderPassEvent };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (pass == null)
            return;

        CameraType cameraType = renderingData.cameraData.cameraType;
        if (cameraType != CameraType.Game && cameraType != CameraType.SceneView)
            return;

        pass.maxLevelCount = maxLevelCount;
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass?.Dispose();
        pass = null;

        CoreUtils.Destroy(material);
        material = null;
    }



    sealed class BackdropBlurPass : ScriptableRenderPass
    {
        static readonly int blurTextureId = Shader.PropertyToID("_BackdropBlurTexture");
        static readonly int blurParamsId = Shader.PropertyToID("_BackdropBlurParams");
        static readonly int sourceTexelSizeId = Shader.PropertyToID("_BackdropSourceTexelSize");

        public int maxLevelCount { get; set; } = 8;

        readonly Material material;

        // 카메라마다 해상도가 달라서(게임 뷰, 씬 뷰) 피라미드를 카메라별로 따로 둡니다.
        readonly Dictionary<Camera, RTHandle> pyramids = new Dictionary<Camera, RTHandle>();

        // 매 프레임 할당하지 않도록 레벨 핸들 배열을 재사용합니다. 패스 실행은 기록 직후 같은 프레임에 끝나므로 덮어써도 안전합니다.
        readonly TextureHandle[] levels = new TextureHandle[levelCountLimit];
        readonly Vector2Int[] levelSizes = new Vector2Int[levelCountLimit];

        public BackdropBlurPass(Material material) => this.material = material;



        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

            RenderTextureDescriptor cameraDescriptor = cameraData.cameraTargetDescriptor;
            int width = MathUtility.Max(1, cameraDescriptor.width / 2);
            int height = MathUtility.Max(1, cameraDescriptor.height / 2);

            // 가장 작은 레벨이 4픽셀보다 작아지지 않게 레벨 수를 정합니다.
            int levelCount = 1;
            while (levelCount < maxLevelCount && MathUtility.Min(width, height) >> levelCount >= 4)
                levelCount++;

            RTHandle pyramid = GetPyramid(cameraData.camera, width, height);

            using IUnsafeRenderGraphBuilder builder = renderGraph.AddUnsafePass("Backdrop Blur Pyramid", out PassData passData);

            passData.material = material;
            passData.source = resourceData.activeColorTexture;
            passData.levels = levels;
            passData.levelSizes = levelSizes;
            passData.levelCount = levelCount;
            passData.pyramid = renderGraph.ImportTexture(pyramid);
            passData.blurParams = new Vector4(1f / width, 1f / height, levelCount - 1, 0);

            builder.UseTexture(passData.source);
            builder.UseTexture(passData.pyramid, AccessFlags.Write);

            for (int i = 0; i < levelCount; i++)
            {
                Vector2Int size = new Vector2Int(MathUtility.Max(1, width >> i), MathUtility.Max(1, height >> i));
                TextureDesc desc = new TextureDesc(size.x, size.y)
                {
                    format = GraphicsFormat.R16G16B16A16_SFloat,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "Backdrop Blur Level " + i
                };

                levels[i] = renderGraph.CreateTexture(desc);
                levelSizes[i] = size;
                builder.UseTexture(levels[i], AccessFlags.ReadWrite);
            }

            builder.AllowPassCulling(false);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (PassData data, UnsafeGraphContext context) => Execute(data, context));
        }

        static void Execute(PassData data, UnsafeGraphContext context)
        {
            CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);

            for (int i = 0; i < data.levelCount; i++)
            {
                TextureHandle source = i == 0 ? data.source : data.levels[i - 1];
                Vector2Int sourceSize = i == 0 ? data.levelSizes[0] * 2 : data.levelSizes[i - 1];

                cmd.SetGlobalVector(sourceTexelSizeId, new Vector4(1f / sourceSize.x, 1f / sourceSize.y, sourceSize.x, sourceSize.y));
                context.cmd.SetRenderTarget(data.levels[i]);
                Blitter.BlitTexture(cmd, source, new Vector4(1, 1, 0, 0), data.material, 0);

                // 같은 텍스처의 다른 밉을 읽으면서 쓰는 것은 피하려고, 레벨마다 따로 그린 뒤 피라미드의 해당 밉으로 복사합니다.
                context.cmd.CopyTexture(data.levels[i], 0, 0, data.pyramid, 0, i);
            }

            cmd.SetGlobalTexture(blurTextureId, data.pyramid);
            cmd.SetGlobalVector(blurParamsId, data.blurParams);
        }

        RTHandle GetPyramid(Camera camera, int width, int height)
        {
            if (pyramids.TryGetValue(camera, out RTHandle? pyramid))
            {
                if (pyramid.rt.width == width && pyramid.rt.height == height)
                    return pyramid;

                pyramid.Release();
            }

            pyramid = RTHandles.Alloc(
                width,
                height,
                colorFormat: GraphicsFormat.R16G16B16A16_SFloat,
                filterMode: FilterMode.Trilinear,
                wrapMode: TextureWrapMode.Clamp,
                useMipMap: true,
                autoGenerateMips: false,
                name: "Backdrop Blur Pyramid (" + camera.name + ")");

            pyramids[camera] = pyramid;
            return pyramid;
        }

        public void Dispose()
        {
            foreach (RTHandle pyramid in pyramids.Values)
                pyramid.Release();

            pyramids.Clear();
        }



        sealed class PassData
        {
            public Material material = null!;
            public TextureHandle source;
            public TextureHandle[] levels = System.Array.Empty<TextureHandle>();
            public Vector2Int[] levelSizes = System.Array.Empty<Vector2Int>();
            public int levelCount;
            public TextureHandle pyramid;
            public Vector4 blurParams;
        }
    }
}
