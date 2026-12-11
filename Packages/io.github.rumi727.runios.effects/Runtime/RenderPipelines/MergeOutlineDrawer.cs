#nullable enable
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using OutlineProfile = RuniOS.Effects.MergeOutlineEffect.OutlineProfile;

namespace RuniOS.Effects
{
    /// <summary>
    /// Pipeline-independent core of <see cref="MergeOutlineEffect"/>.<br/>
    /// Each render pipeline backend collects targets and draws the passes through this class, and only decides how the passes are scheduled.
    /// <br/><br/>
    /// <see cref="MergeOutlineEffect"/>의 파이프라인 공용 코어입니다.<br/>
    /// 렌더 파이프라인 백엔드는 이 클래스로 대상을 모으고 패스를 그리며, 패스를 어떻게 배치할지만 정합니다.
    /// </summary>
    /// <remarks>
    /// Per profile: mask (full resolution depth) → CircleJFA (init, flood) or SoftBlur (prepare, horizontal/vertical blur) at low resolution → composite into the camera color, depth-tested against the camera depth.<br/>
    /// Every pass is limited to the screen rectangle of the profile's targets.
    /// <br/><br/>
    /// 프로필마다: 마스크(풀해상도 깊이) → 저해상도에서 CircleJFA(초기화, 전파) 또는 SoftBlur(준비, 가로/세로 블러) → 카메라 깊이와 비교하며 카메라 컬러에 합성.<br/>
    /// 모든 패스는 프로필 대상들의 화면 사각형 안에서만 처리합니다.
    /// </remarks>
    public static class MergeOutlineDrawer
    {
        public const int JfaInitPass = 0;
        public const int JfaFloodPass = 1;
        public const int JfaCompositePass = 2;
        public const int BlurPreparePass = 3;
        public const int BlurHorizontalPass = 4;
        public const int BlurVerticalPass = 5;
        public const int BlurCompositePass = 6;

        public const GraphicsFormat SeedFormat = GraphicsFormat.R16G16_UInt;
        public const GraphicsFormat BlurFormat = GraphicsFormat.R16G16_SFloat;

        /// <summary>깊이 비교 허용 오차 (월드 단위)</summary>
        const float JfaDepthBias = 0.05f;
        const float BlurDepthBias = 0.1f;



        public static readonly int maskDepthProperty = Shader.PropertyToID("_MaskDepth");
        public static readonly int seedsProperty = Shader.PropertyToID("_Seeds");
        public static readonly int blurProperty = Shader.PropertyToID("_Blur");
        public static readonly int stepSizeProperty = Shader.PropertyToID("_StepSize");

        static readonly int propMatrixVP = Shader.PropertyToID("_MergeOutlineMatrixVP");
        static readonly int propObjectTex = Shader.PropertyToID("_ObjectTex");
        static readonly int propZTest = Shader.PropertyToID("_ZTest");
        static readonly int propMaskSize = Shader.PropertyToID("_MaskSize");
        static readonly int propLowSize = Shader.PropertyToID("_LowSize");
        static readonly int propLowRect = Shader.PropertyToID("_LowRect");
        static readonly int propDownsample = Shader.PropertyToID("_Downsample");
        static readonly int propColor = Shader.PropertyToID("_Color");
        static readonly int propWidth = Shader.PropertyToID("_Width");
        static readonly int propSoftness = Shader.PropertyToID("_Softness");
        static readonly int propHardness = Shader.PropertyToID("_Hardness");
        static readonly int propDepthBias = Shader.PropertyToID("_DepthBias");

        static readonly Material?[] materials = new Material?[3];
        static Material? maskMaterial;

        static readonly Plane[] frustumPlanes = new Plane[6];
        static readonly List<Material> sharedMaterials = new();



        /// <summary>
        /// Gets the material for the fullscreen passes, whose composite passes depth-test with <paramref name="visibility"/>.<br/>
        /// 전체 화면 패스용 머티리얼을 가져오며, 합성 패스는 <paramref name="visibility"/>로 깊이 비교합니다.
        /// </summary>
        public static Material? GetMaterial(OutlineVisibility visibility)
        {
            int index = visibility switch
            {
                OutlineVisibility.AlwaysOnTop => 1,
                OutlineVisibility.OccludedOnly => 2,
                _ => 0
            };

            if (materials[index] != null)
                return materials[index];

            Shader? shader = Resources.Load<Shader>("RuniOS/Effects/MergeOutline");
            if (shader == null)
                return null;

            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetInt(propZTest, (int)visibility);
            return materials[index] = material;
        }

        static Material? GetMaskMaterial()
        {
            if (maskMaterial != null)
                return maskMaterial;

            Shader? shader = Resources.Load<Shader>("RuniOS/Effects/MergeOutline_Mask");
            if (shader == null)
                return null;

            return maskMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }



        /// <summary>
        /// Collects the targets of a profile that <paramref name="camera"/> sees, and the screen rectangle the outline can cover.<br/>
        /// <paramref name="camera"/>에 보이는 프로필 대상과, 외곽선이 덮을 수 있는 화면 사각형을 모읍니다.
        /// </summary>
        /// <param name="targetSize">
        /// The pixel size of the camera color target.<br/>
        /// 카메라 컬러 타깃의 픽셀 크기입니다.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if there is anything to draw; otherwise, <see langword="false"/>.<br/>
        /// 그릴 것이 있으면 <see langword="true"/>, 없으면 <see langword="false"/>입니다.
        /// </returns>
        public static bool CollectTargets(Camera camera, OutlineProfile profile, int profileIndex, Vector2Int targetSize, List<MergeOutlineTarget> results, out RectInt rect)
        {
            results.Clear();
            rect = default;

            var outlines = MergeOutlineManager.GetTargets(profileIndex);
            if (outlines == null || outlines.Count == 0)
                return false;

            GeometryUtility.CalculateFrustumPlanes(camera, frustumPlanes);

            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            foreach (var outline in outlines)
            {
                if (outline == null)
                    continue;

                Renderer? renderer = outline.renderer;
                if (renderer == null || !renderer.isVisible)
                    continue;

                Bounds bounds = renderer.bounds;
                if (!GeometryUtility.TestPlanesAABB(frustumPlanes, bounds))
                    continue;

                renderer.GetSharedMaterials(sharedMaterials);
                results.Add(new MergeOutlineTarget(renderer, GetClipTexture(renderer), Max(1, sharedMaterials.Count)));
                EncapsulateViewport(camera, bounds, ref min, ref max);
            }

            if (results.Count == 0)
                return false;

            float margin = GetScreenMargin(profile);
            int xMin = Max(0, ((min.x * targetSize.x) - margin).FloorToInt());
            int yMin = Max(0, ((min.y * targetSize.y) - margin).FloorToInt());
            int xMax = Min(targetSize.x, ((max.x * targetSize.x) + margin).CeilToInt());
            int yMax = Min(targetSize.y, ((max.y * targetSize.y) + margin).CeilToInt());

            rect = new RectInt(xMin, yMin, xMax - xMin, yMax - yMin);
            return rect.width > 0 && rect.height > 0;
        }

        static Texture GetClipTexture(Renderer renderer)
        {
            // ReSharper disable once Unity.NoNullPatternMatching
            if (renderer is SpriteRenderer spriteRenderer && spriteRenderer.sprite != null)
                return spriteRenderer.sprite.texture;

            Material material = renderer.sharedMaterial;
            if (material != null && material.mainTexture != null)
                return material.mainTexture;

            return Texture2D.whiteTexture;
        }

        /// <summary>바운드 8꼭짓점의 뷰포트 범위를 합침. 꼭짓점이 카메라 뒤에 있으면 투영이 뒤집히므로 화면 전체로 봄</summary>
        static void EncapsulateViewport(Camera camera, Bounds bounds, ref Vector2 min, ref Vector2 max)
        {
            Vector3 center = bounds.center;
            Vector3 extents = bounds.extents;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    center.x + ((i & 1) == 0 ? -extents.x : extents.x),
                    center.y + ((i & 2) == 0 ? -extents.y : extents.y),
                    center.z + ((i & 4) == 0 ? -extents.z : extents.z));

                Vector3 viewport = camera.WorldToViewportPoint(corner);
                if (viewport.z <= 0)
                {
                    min = Vector2.zero;
                    max = Vector2.one;
                    return;
                }

                min = Vector2.Min(min, viewport);
                max = Vector2.Max(max, viewport);
            }
        }

        /// <summary>외곽선이 대상 바깥으로 퍼질 수 있는 최대 거리 (풀해상도 픽셀). 저해상도 반올림 여유를 더함</summary>
        static float GetScreenMargin(OutlineProfile profile)
        {
            float spread = profile.shape == OutlineShape.SoftBlur ? profile.width * 2f * profile.iterations : profile.width;
            return spread + (profile.downsample * 2f);
        }



        /// <summary>
        /// Gets the size of the low resolution textures of a profile.<br/>
        /// 프로필의 저해상도 텍스처 크기를 가져옵니다.
        /// </summary>
        public static Vector2Int GetLowSize(OutlineProfile profile, Vector2Int targetSize) => new Vector2Int(Max(1, targetSize.x / profile.downsample), Max(1, targetSize.y / profile.downsample));

        /// <summary>
        /// Converts the screen rectangle from <see cref="CollectTargets"/> to low resolution pixels.<br/>
        /// <see cref="CollectTargets"/>의 화면 사각형을 저해상도 픽셀로 변환합니다.
        /// </summary>
        public static RectInt GetLowRect(OutlineProfile profile, RectInt rect, Vector2Int lowSize)
        {
            int ds = profile.downsample;
            int xMin = rect.xMin / ds;
            int yMin = rect.yMin / ds;
            int xMax = Min(lowSize.x, ((rect.xMax + ds) - 1) / ds);
            int yMax = Min(lowSize.y, ((rect.yMax + ds) - 1) / ds);
            return new RectInt(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        /// <summary>
        /// Gets the step of the first JFA flood pass. Each next pass halves it down to 1.<br/>
        /// Only distances up to the outline width matter, so the flood starts there instead of at the screen size.
        /// <br/><br/>
        /// 첫 JFA 전파 패스의 간격을 가져옵니다. 다음 패스마다 절반으로 줄여 1까지 진행합니다.<br/>
        /// 외곽선 두께까지의 거리만 필요하므로 화면 크기가 아닌 두께에서 시작합니다.
        /// </summary>
        public static int GetJfaStartStep(OutlineProfile profile) => Max(1, (profile.width / profile.downsample).CeilToInt()).NextPowerOfTwo();



        /// <summary>
        /// Draws the targets into the bound depth-only mask target.<br/>
        /// Takes a <see cref="CommandBuffer"/> because the clip texture changes per renderer through a global texture.
        /// <br/><br/>
        /// 바인딩된 깊이 전용 마스크 타깃에 대상을 그립니다.<br/>
        /// 알파 텍스처를 렌더러마다 전역 텍스처로 바꾸므로 <see cref="CommandBuffer"/>를 받습니다.
        /// </summary>
        public static void DrawMask(CommandBuffer cmd, Camera camera, List<MergeOutlineTarget> targets, RectInt rect)
        {
            Material? material = GetMaskMaterial();
            if (material == null)
                return;

            cmd.SetGlobalMatrix(propMatrixVP, GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * camera.worldToCameraMatrix);
            cmd.EnableScissorRect(ToRect(rect));

            foreach (var target in targets)
            {
                cmd.SetGlobalTexture(propObjectTex, target.texture);
                for (int i = 0; i < target.subMeshCount; i++)
                    cmd.DrawRenderer(target.renderer, material, i, 0);
            }

            cmd.DisableScissorRect();
        }

        /// <summary>
        /// Sets the properties every fullscreen pass of a profile shares.<br/>
        /// 프로필의 모든 전체 화면 패스가 공유하는 속성을 지정합니다.
        /// </summary>
        public static void SetupBlock(MaterialPropertyBlock block, OutlineProfile profile, RTHandle maskDepth, Vector2Int maskSize, Vector2Int lowSize, RectInt lowRect)
        {
            bool blur = profile.shape == OutlineShape.SoftBlur;
            float bias = blur ? BlurDepthBias : JfaDepthBias;

            block.Clear();
            block.SetTexture(maskDepthProperty, maskDepth);
            block.SetVector(propMaskSize, new Vector4(maskSize.x, maskSize.y, 1f / maskSize.x, 1f / maskSize.y));
            block.SetVector(propLowSize, new Vector4(lowSize.x, lowSize.y, 1f / lowSize.x, 1f / lowSize.y));
            block.SetVector(propLowRect, new Vector4(lowRect.xMin, lowRect.yMin, lowRect.xMax, lowRect.yMax));
            block.SetFloat(propDownsample, profile.downsample);
            block.SetColor(propColor, profile.color);
            // 블러는 저해상도 텍셀 간격, JFA는 풀해상도 픽셀 거리
            block.SetFloat(propWidth, blur ? profile.width / profile.downsample : profile.width);
            block.SetFloat(propSoftness, profile.softness);
            block.SetFloat(propHardness, profile.hardness);
            // Normal은 대상이 장면보다 오차 이상 앞일 때만, OccludedOnly는 오차 이상 뒤일 때만 그려지도록 깊이를 밀어 둠
            block.SetFloat(propDepthBias, profile.visibility switch
            {
                OutlineVisibility.Normal => bias,
                OutlineVisibility.OccludedOnly => -bias,
                _ => 0f
            });
        }

        /// <summary>
        /// Draws one fullscreen pass of the MergeOutline shader inside <paramref name="scissor"/>.<br/>
        /// MergeOutline 셰이더의 전체 화면 패스 하나를 <paramref name="scissor"/> 안에 그립니다.
        /// </summary>
        public static void DrawFullscreen(RasterCommandBuffer cmd, Material material, int pass, MaterialPropertyBlock block, RectInt scissor)
        {
            cmd.EnableScissorRect(ToRect(scissor));
            cmd.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, 3, 1, block);
            cmd.DisableScissorRect();
        }

        static Rect ToRect(RectInt rect) => new Rect(rect.x, rect.y, rect.width, rect.height);
    }
}
