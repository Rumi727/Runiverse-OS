#nullable enable
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine.Rendering;

namespace RuniOS.Effects
{
    /// <summary>
    /// 모든 <see cref="SimpleMeshOutline"/>을 모아 카메라마다 한 번에 그림.
    /// 같은 메시 + 같은 가시성 모드끼리 인스턴싱 드로우 콜 하나로 묶고, 색/갭/두께/트랜스폼은 인스턴스별 버퍼로 넘김.
    /// </summary>
    static partial class OutlineRenderer
    {
        [StructLayout(LayoutKind.Sequential)]
        struct InstanceData
        {
            public Matrix4x4 objectToWorld;
            public Matrix4x4 worldToObject;
            public Vector4 color;
            /// <summary>x: 갭, y: 두께, z: 플래그 (1 = 갭 픽셀 단위, 2 = 두께 픽셀 단위, 4 = 각진 모서리)</summary>
            public Vector4 shape;
        }

        struct Item
        {
            public SimpleMeshOutline outline;
            public OutlineSdf sdf;
            public int material;
        }

        const int Stride = (16 * 4 * 2) + (16 * 2);

        static readonly List<SimpleMeshOutline> outlines = new();
        static readonly List<Item> items = new();
        static readonly List<MaterialPropertyBlock> blockPool = new();
        static readonly Material?[] materials = new Material?[3];
        static InstanceData[] data = new InstanceData[64];
        static GraphicsBuffer? buffer;
        static Mesh? boxMesh;
        static Mesh? ringMesh;
        const int RingSegments = 64;
        static bool subscribed;

        static readonly int propInstances = Shader.PropertyToID("_OutlineInstances");
        static readonly int propStartIndex = Shader.PropertyToID("_StartIndex");
        static readonly int propSdf = Shader.PropertyToID("_SdfTex");
        static readonly int propSdfMin = Shader.PropertyToID("_SdfMin");
        static readonly int propSdfSize = Shader.PropertyToID("_SdfSize");
        static readonly int propFar = Shader.PropertyToID("_FarTex");
        static readonly int propFarMin = Shader.PropertyToID("_FarMin");
        static readonly int propFarSize = Shader.PropertyToID("_FarSize");
        static readonly int propSupport = Shader.PropertyToID("_SupportTex");
        static readonly int propConvex = Shader.PropertyToID("_Convex");
        static readonly int propPlanes = Shader.PropertyToID("_PlaneTex");
        static readonly int propPlaneCount = Shader.PropertyToID("_PlaneCount");
        static readonly int propCenterGap = Shader.PropertyToID("_CenterGap");
        static readonly int propZTest = Shader.PropertyToID("_ZTest");
        static readonly int propProxyMode = Shader.PropertyToID("_ProxyMode");
        static readonly int propRingOuterScale = Shader.PropertyToID("_RingOuterScale");

        static readonly Comparison<Item> compareItems = static (a, b) =>
        {
            if (a.material != b.material)
                return a.material.CompareTo(b.material);
            return RuntimeHelpers.GetHashCode(a.sdf).CompareTo(RuntimeHelpers.GetHashCode(b.sdf));
        };

        public static void Register(SimpleMeshOutline outline)
        {
            if (!outlines.Contains(outline))
                outlines.Add(outline);

            if (!subscribed)
            {
                subscribed = true;
                RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
#if !UNITY_7000_0_OR_NEWER
                Camera.onPreCull += OnPreCull;
#endif
            }
        }

        // 버퍼는 외곽선이 모두 사라져도 해제하지 않음. 씬 전환처럼 모두 꺼졌다 바로 켜질 때 해제하면
        // 그 프레임에 이미 예약된 드로우가 버퍼 없이 실행되어 건너뛰어짐 (도메인 리로드 때만 해제)
        public static void Unregister(SimpleMeshOutline outline)
        {
            outlines.Remove(outline);
            if (outlines.Count > 0 || !subscribed)
                return;

            subscribed = false;
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
#if !UNITY_7000_0_OR_NEWER
            Camera.onPreCull -= OnPreCull;
#endif
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void RegisterReloadCleanup() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += static () =>
        {
            buffer?.Release();
            buffer = null;
        };
#endif

        static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera) => Draw(camera);

#if !UNITY_7000_0_OR_NEWER
        static void OnPreCull(Camera camera)
        {
            // Built-in 파이프라인일 때만 (SRP에서는 beginCameraRendering 사용)
            if (GraphicsSettings.currentRenderPipeline == null)
                Draw(camera);
        }
#endif

        static int MaterialIndex(OutlineVisibility visibility) => visibility switch
        {
            OutlineVisibility.AlwaysOnTop => 1,
            OutlineVisibility.OccludedOnly => 2,
            _ => 0
        };

        static Material? GetMaterial(int index)
        {
            if (materials[index] != null)
                return materials[index];
            Shader? shader = Resources.Load<Shader>("RuniOS/Effects/SimpleMeshOutline");
            if (shader == null)
                return null;

            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetInt(propZTest, (int)(index switch
            {
                1 => CompareFunction.Always,
                2 => CompareFunction.Greater,
                _ => CompareFunction.LessEqual
            }));
            return materials[index] = material;
        }

        static bool ShouldDraw(SimpleMeshOutline outline, Camera camera)
        {
            if (!outline.isActiveAndEnabled || outline.color.a <= 0f)
                return false;
            if ((camera.cullingMask & (1 << outline.gameObject.layer)) == 0)
                return false;

            // 프리팹 편집 화면/미리보기처럼 다른 씬을 그리는 카메라에는 그 씬의 외곽선만 그림
            var scene = outline.gameObject.scene;
            if (camera.scene.IsValid())
                return scene == camera.scene;
#if UNITY_EDITOR
            if (UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(scene))
                return false;
#endif
            return true;
        }

        static void Draw(Camera camera)
        {
            if (outlines.Count == 0 || camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection)
                return;

            items.Clear();
            foreach (var outline in outlines)
            {
                if (!ShouldDraw(outline, camera))
                    continue;

                var sdf = outline.GetReadySdf();
                if (sdf == null)
                    continue;

                items.Add(new Item { outline = outline, sdf = sdf, material = MaterialIndex(outline.outlineVisibility) });
            }

            if (items.Count == 0)
                return;

            items.Sort(compareItems);

            if (data.Length < items.Count)
                data = new InstanceData[items.Count.NextPowerOfTwo()];
            if (buffer == null || buffer.count < data.Length)
            {
                buffer?.Release();
                buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, data.Length, Stride);
                // 드로우마다 블록으로도 넘기지만, 블록 없이 이 셰이더를 그리는 경우(에디터 내부 패스 등)에 버퍼 누락 경고가 나므로 전역으로도 지정
                Shader.SetGlobalBuffer(propInstances, buffer);
            }

            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int i = 0; i < items.Count; i++)
            {
                var outline = items[i].outline;
                var transform = outline.transform;
                Color color = linear ? outline.color.linear : outline.color;
                float flags = (outline.usePixelGap ? 1 : 0) + (outline.usePixelWidth ? 2 : 0) + (outline.sharpCorners ? 4 : 0);

                data[i] = new InstanceData
                {
                    objectToWorld = transform.localToWorldMatrix,
                    worldToObject = transform.worldToLocalMatrix,
                    color = color,
                    shape = new Vector4(Max(0f, outline.gap), Max(0f, outline.width), flags, 0)
                };
            }
            buffer.SetData(data, 0, 0, items.Count);

            if (boxMesh == null)
                boxMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (ringMesh == null)
                ringMesh = CreateRingMesh();

            int blockIndex = 0;
            for (int start = 0; start < items.Count;)
            {
                var sdf = items[start].sdf;
                int materialIndex = items[start].material;
                int end = start;
                Bounds bounds = GetWorldBounds(items[start].outline, sdf, camera);
                // 갭이 감싸는 구보다 커서 가운데가 빌 수 있는 외곽선이 있을 때만 고리 프록시도 그림
                float boundRadius = sdf.fineSize.magnitude * 0.5f;
                bool needRing = NeedsRing(items[start].outline, boundRadius + sdf.centerGap);
                while (end + 1 < items.Count && items[end + 1].sdf == sdf && items[end + 1].material == materialIndex)
                {
                    end++;
                    bounds.Encapsulate(GetWorldBounds(items[end].outline, sdf, camera));
                    needRing |= NeedsRing(items[end].outline, boundRadius + sdf.centerGap);
                }

                var material = GetMaterial(materialIndex);
                if (material != null)
                {
                    var block = NextBlock(ref blockIndex);
                    FillBlock(block, 0, start, sdf);

                    var renderParams = new RenderParams(material)
                    {
                        camera = camera,
                        layer = items[start].outline.gameObject.layer,
                        matProps = block,
                        worldBounds = bounds,
                        shadowCastingMode = ShadowCastingMode.Off,
                        receiveShadows = false
                    };
                    Graphics.RenderMeshPrimitives(renderParams, boxMesh, 0, (end - start) + 1);

                    if (needRing)
                    {
                        var ringBlock = NextBlock(ref blockIndex);
                        FillBlock(ringBlock, 1, start, sdf);
                        renderParams.matProps = ringBlock;
                        Graphics.RenderMeshPrimitives(renderParams, ringMesh, 0, (end - start) + 1);
                    }
                }

                start = end + 1;
            }
        }

        static MaterialPropertyBlock NextBlock(ref int index)
        {
            if (blockPool.Count <= index)
                blockPool.Add(new MaterialPropertyBlock());
            var block = blockPool[index++];
            block.Clear();
            return block;
        }

        static void FillBlock(MaterialPropertyBlock block, int proxyMode, int startIndex, OutlineSdf sdf)
        {
            block.SetInteger(propProxyMode, proxyMode);
            block.SetFloat(propRingOuterScale, 1f / (pi / RingSegments).Cos());
            block.SetBuffer(propInstances, buffer);
            block.SetInteger(propStartIndex, startIndex);
            block.SetTexture(propSdf, sdf.fineTexture);
            block.SetVector(propSdfMin, sdf.fineMin);
            block.SetVector(propSdfSize, new Vector4(sdf.fineSize.x, sdf.fineSize.y, sdf.fineSize.z, sdf.fineVoxel));
            block.SetTexture(propFar, sdf.coarseTexture);
            block.SetVector(propFarMin, sdf.coarseMin);
            block.SetVector(propFarSize, sdf.coarseSize);
            block.SetTexture(propSupport, sdf.supportTexture);
            block.SetFloat(propConvex, sdf.isConvex ? 1 : 0);
            // 볼록하지 않은 메시는 평면이 없으므로 아무 텍스처나 넣어 둠 (셰이더는 평면 수가 0이면 읽지 않음)
            block.SetTexture(propPlanes, sdf.planeTexture != null ? sdf.planeTexture : Texture2D.blackTexture);
            block.SetInteger(propPlaneCount, sdf.planeCount);
            block.SetFloat(propCenterGap, sdf.centerGap);
        }

        /// <summary>갭이 감싸는 구보다 크면 가운데가 비므로 고리 프록시가 이득 (실제 선택은 셰이더가 인스턴스마다 함)</summary>
        static bool NeedsRing(SimpleMeshOutline outline, float boundRadius) => outline.usePixelGap || outline.gap > boundRadius;

        /// <summary>
        /// 단위 원 고리 메시. 정점 xy = 원 위 방향, z = 0이면 안쪽 / 1이면 바깥쪽 (반지름은 셰이더가 정함).
        /// 셰이더가 Cull Front라 어느 쪽에서 봐도 그려지도록 양면으로 만듦
        /// </summary>
        static Mesh CreateRingMesh()
        {
            var vertices = new Vector3[RingSegments * 2];
            var indices = new int[RingSegments * 12];
            for (int i = 0; i < RingSegments; i++)
            {
                float angle = (i * pi * 2f) / RingSegments;
                vertices[i * 2] = new Vector3(angle.Cos(), angle.Sin(), 0);
                vertices[(i * 2) + 1] = new Vector3(angle.Cos(), angle.Sin(), 1);

                int a = i * 2, b = a + 1, c = ((i + 1) % RingSegments) * 2, d = c + 1;
                int k = i * 12;
                indices[k + 0] = a; indices[k + 1] = c; indices[k + 2] = b;
                indices[k + 3] = b; indices[k + 4] = c; indices[k + 5] = d;
                indices[k + 6] = a; indices[k + 7] = b; indices[k + 8] = c;
                indices[k + 9] = b; indices[k + 10] = d; indices[k + 11] = c;
            }

            var mesh = new Mesh { name = "OutlineRing", hideFlags = HideFlags.HideAndDontSave, vertices = vertices, triangles = indices };
            // 실제 크기는 셰이더가 정하므로 컬링되지 않게 넉넉한 바운드 (드로우 컬링은 RenderParams.worldBounds가 담당)
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            return mesh;
        }

        /// <summary>외곽선이 그려질 수 있는 영역 전체를 포함하는 월드 바운드</summary>
        static Bounds GetWorldBounds(SimpleMeshOutline outline, OutlineSdf sdf, Camera camera)
        {
            Matrix4x4 matrix = outline.transform.localToWorldMatrix;
            Vector3 center = sdf.fineMin + (sdf.fineSize * 0.5f);
            Vector3 worldCenter = matrix.MultiplyPoint3x4(center);

            float scale = (matrix.GetColumn(0).magnitude + matrix.GetColumn(1).magnitude + matrix.GetColumn(2).magnitude) / 3f;
            float localPerPixel = 0f;
            if ((outline.usePixelGap || outline.usePixelWidth) && camera.pixelHeight > 0 && scale > 0)
            {
                float worldPerPixel;
                if (camera.orthographic)
                    worldPerPixel = (camera.orthographicSize * 2f) / camera.pixelHeight;
                else
                {
                    float depth = Max(Vector3.Dot(worldCenter - camera.transform.position, camera.transform.forward), camera.nearClipPlane);
                    worldPerPixel = (depth * 2f * (camera.fieldOfView * 0.5f * deg2Rad).Tan()) / camera.pixelHeight;
                }
                // 셰이더는 물체 중심 깊이 기준으로 환산하므로 여유를 둠
                localPerPixel = (worldPerPixel / scale) * 2f;
            }

            float distance = (Max(0f, outline.gap) * (outline.usePixelGap ? localPerPixel : 1f))
                + (Max(0f, outline.width) * (outline.usePixelWidth ? localPerPixel : 1f));
            Vector3 extents = (sdf.fineSize * 0.5f) + (Vector3.one * distance);

            // 회전/스케일된 박스의 월드 AABB
            Vector3 worldExtents = new Vector3(
                (matrix.m00.Abs() * extents.x) + (matrix.m01.Abs() * extents.y) + (matrix.m02.Abs() * extents.z),
                (matrix.m10.Abs() * extents.x) + (matrix.m11.Abs() * extents.y) + (matrix.m12.Abs() * extents.z),
                (matrix.m20.Abs() * extents.x) + (matrix.m21.Abs() * extents.y) + (matrix.m22.Abs() * extents.z));
            return new Bounds(worldCenter, worldExtents * 2f);
        }
    }
}
