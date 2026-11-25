#nullable enable
using Unity.Mathematics;

namespace RuniOS.Effects
{
    /// <summary>
    /// A signed distance field of one mesh, baked once and shared by every outline that uses the same mesh.<br/>
    /// Baking runs on worker threads, so the field may not be ready for the first few frames.<br/>
    /// The field is kept until the mesh is destroyed, so outlines that are disabled and enabled again do not rebake.
    /// <br/><br/>
    /// 메시 하나의 거리장(SDF)으로, 한 번 구워서 같은 메시를 쓰는 모든 외곽선이 공유합니다.<br/>
    /// 굽기는 워커 스레드에서 진행되므로 처음 몇 프레임 동안은 준비되지 않았을 수 있습니다.<br/>
    /// 거리장은 메시가 파괴될 때까지 유지되므로, 외곽선을 껐다 켜도 다시 굽지 않습니다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><description>
    ///   Fine volume: densely covers the mesh bounds. Each voxel stores the distance to the surface, negative only just inside the surface.
    /// </description></item>
    /// <item><description>
    ///   Coarse volume: sparsely covers three times the mesh size. xyz stores the vector to the closest surface point and w stores the distance.
    /// </description></item>
    /// <item><description>
    ///   Support map: for each octahedral-mapped direction, the mesh point farthest in that direction.
    /// </description></item>
    /// </list>
    /// <br/><br/>
    /// <list type="bullet">
    /// <item><description>
    ///   정밀 볼륨: 메시 바운드를 촘촘히 덮습니다. 복셀마다 표면까지의 거리를 저장하며, 표면 바로 안쪽만 음수입니다.
    /// </description></item>
    /// <item><description>
    ///   넓은 볼륨: 메시 크기의 3배 범위를 성기게 덮습니다. xyz에 최근접 표면점까지의 벡터를, w에 거리를 저장합니다.
    /// </description></item>
    /// <item><description>
    ///   지지 함수 맵: 팔면체 매핑된 방향마다 그 방향으로 가장 먼 메시 위의 점을 저장합니다.
    /// </description></item>
    /// </list>
    /// </remarks>
    public sealed partial class OutlineSdf
    {
        /// <summary>
        /// The number of voxels along the longest axis of the fine volume.<br/>
        /// 정밀 볼륨의 가장 긴 축 복셀 수입니다.
        /// </summary>
        public const int FineResolution = 64;
        /// <summary>
        /// The number of voxels along the longest axis of the coarse volume.<br/>
        /// 넓은 볼륨의 가장 긴 축 복셀 수입니다.
        /// </summary>
        public const int CoarseResolution = 48;
        /// <summary>
        /// The width and height of the octahedral-mapped support map.<br/>
        /// 팔면체 매핑된 지지 함수 맵의 한 변 크기입니다.
        /// </summary>
        public const int SupportResolution = 64;
        /// <summary>
        /// The maximum number of face planes for sharp corners. Meshes with more planes always use rounded corners, since checking every plane per pixel is expensive and such meshes look nearly the same either way.<br/>
        /// 각진 모서리를 그릴 수 있는 최대 면 평면 수입니다. 픽셀마다 모든 평면을 확인해야 해서 비용이 크고, 면이 이보다 많은 메시는 어느 쪽이든 거의 같아 보이므로 항상 둥근 모서리로 그립니다.
        /// </summary>
        public const int MaxPlaneCount = 64;

        /// <summary>
        /// Gets the fine volume texture, or <see langword="null"/> while baking.<br/>
        /// 정밀 볼륨 텍스처를 가져오며, 굽는 중에는 <see langword="null"/>입니다.
        /// </summary>
        public Texture3D? fineTexture { get; private set; }
        /// <summary>
        /// Gets the coarse volume texture, or <see langword="null"/> while baking.<br/>
        /// 넓은 볼륨 텍스처를 가져오며, 굽는 중에는 <see langword="null"/>입니다.
        /// </summary>
        public Texture3D? coarseTexture { get; private set; }
        /// <summary>
        /// Gets the local-space minimum corner of the fine volume.<br/>
        /// 정밀 볼륨의 로컬 최소 좌표를 가져옵니다.
        /// </summary>
        public Vector3 fineMin { get; private set; }
        /// <summary>
        /// Gets the local-space size of the fine volume.<br/>
        /// 정밀 볼륨의 로컬 크기를 가져옵니다.
        /// </summary>
        public Vector3 fineSize { get; private set; }
        /// <summary>
        /// Gets the local-space size of one fine voxel.<br/>
        /// 정밀 볼륨 복셀 하나의 로컬 크기를 가져옵니다.
        /// </summary>
        public float fineVoxel { get; private set; }
        /// <summary>
        /// Gets the local-space minimum corner of the coarse volume.<br/>
        /// 넓은 볼륨의 로컬 최소 좌표를 가져옵니다.
        /// </summary>
        public Vector3 coarseMin { get; private set; }
        /// <summary>
        /// Gets the local-space size of the coarse volume.<br/>
        /// 넓은 볼륨의 로컬 크기를 가져옵니다.
        /// </summary>
        public Vector3 coarseSize { get; private set; }
        /// <summary>
        /// Gets the support map, or <see langword="null"/> while baking.<br/>
        /// xyz is the farthest point relative to the fine volume center and w is its distance along the direction.
        /// <br/><br/>
        /// 지지 함수 맵을 가져오며, 굽는 중에는 <see langword="null"/>입니다.<br/>
        /// xyz는 정밀 볼륨 중심 기준으로 가장 먼 점이고, w는 그 방향으로의 거리입니다.
        /// </summary>
        public Texture2D? supportTexture { get; private set; }
        /// <summary>
        /// Gets a value indicating whether the mesh is convex, in which case the shader computes the outline analytically without raymarching.<br/>
        /// 메시가 볼록한지 여부를 가져옵니다. 볼록하면 셰이더가 레이마칭 없이 외곽선을 직접 계산합니다.
        /// </summary>
        public bool isConvex { get; private set; }
        /// <summary>
        /// Gets the face planes of a convex mesh, or <see langword="null"/> when the mesh is not convex, has more than <see cref="MaxPlaneCount"/> planes, or is still baking.<br/>
        /// Each texel stores an outward normal in xyz and its local-space offset in w, used to draw outlines with sharp corners.
        /// <br/><br/>
        /// 볼록한 메시의 면 평면들을 가져오며, 볼록하지 않거나 평면이 <see cref="MaxPlaneCount"/>개보다 많거나 굽는 중에는 <see langword="null"/>입니다.<br/>
        /// 텍셀마다 xyz에 바깥 노멀을, w에 로컬 좌표 기준 위치를 저장하며, 모서리가 각진 외곽선을 그릴 때 씁니다.
        /// </summary>
        public Texture2D? planeTexture { get; private set; }
        /// <summary>
        /// Gets the number of face planes in <see cref="planeTexture"/>.<br/>
        /// <see cref="planeTexture"/>에 담긴 면 평면 수를 가져옵니다.
        /// </summary>
        public int planeCount { get; private set; }
        /// <summary>
        /// Gets the distance from the fine volume center to the mesh, or 0 when the mesh is convex.<br/>
        /// 정밀 볼륨 중심에서 메시까지의 거리를 가져오며, 볼록한 메시면 0입니다.
        /// </summary>
        public float centerGap { get; private set; }
        /// <summary>
        /// Gets a value indicating whether baking has finished and every texture has been created.<br/>
        /// 굽기가 끝나 모든 텍스처가 만들어졌는지 여부를 가져옵니다.
        /// </summary>
        public bool isReady => fineTexture != null && coarseTexture != null && supportTexture != null;

        readonly Mesh mesh;
        Baking? baking;

        static readonly Dictionary<Mesh, OutlineSdf> cache = new();
        static readonly HashSet<Mesh> warnedMeshes = new();
        // 파괴된 메시의 거리장을 지울 때 쓰는 재사용 목록 (딕셔너리를 순회하면서 지울 수 없음)
        static readonly List<OutlineSdf> destroyedSdfs = new();

        OutlineSdf(Mesh mesh) => this.mesh = mesh;

        /// <summary>
        /// Gets the shared distance field of <paramref name="mesh"/>, and starts baking it if it does not exist yet.<br/>
        /// Calling this ahead of time, such as while loading, makes the outline appear without waiting for the bake.
        /// <br/><br/>
        /// <paramref name="mesh"/>의 공유 거리장을 가져오며, 아직 없으면 굽기를 시작합니다.<br/>
        /// 로딩 중처럼 미리 호출해 두면 외곽선이 굽기를 기다리지 않고 바로 나타납니다.
        /// </summary>
        /// <param name="mesh">
        /// The mesh to bake. Read/Write must be enabled.<br/>
        /// 구울 메시입니다. Read/Write가 켜져 있어야 합니다.
        /// </param>
        /// <returns>
        /// The shared distance field; or <see langword="null"/> if <paramref name="mesh"/> is not readable.<br/>
        /// 공유 거리장을 반환하고, <paramref name="mesh"/>를 읽을 수 없으면 <see langword="null"/>을 반환합니다.
        /// </returns>
        public static OutlineSdf? Get(Mesh mesh)
        {
            if (cache.TryGetValue(mesh, out OutlineSdf? sdf))
                return sdf;

            if (!mesh.isReadable)
            {
                if (warnedMeshes.Add(mesh))
                    Debug.LogWarning($"'{mesh.name}' 메시의 Read/Write가 꺼져 있어 외곽선을 그릴 수 없습니다.");
                return null;
            }

            RemoveDestroyedMeshes();

            sdf = new OutlineSdf(mesh);
            sdf.baking = Baking.Schedule(mesh);
            cache[mesh] = sdf;
            return sdf;
        }

        /// <summary>새 거리장을 만들 때마다 이미 파괴된 메시의 거리장을 정리함 (런타임에 메시를 만들고 버리는 경우)</summary>
        static void RemoveDestroyedMeshes()
        {
            foreach (KeyValuePair<Mesh, OutlineSdf> pair in cache)
            {
                if (pair.Key == null)
                    destroyedSdfs.Add(pair.Value);
            }

            foreach (OutlineSdf destroyed in destroyedSdfs)
            {
                destroyed.Destroy();
                cache.Remove(destroyed.mesh);
            }
            destroyedSdfs.Clear();
        }

        void Destroy()
        {
            baking?.Dispose();
            baking = null;

            DestroyTexture(fineTexture);
            DestroyTexture(coarseTexture);
            DestroyTexture(supportTexture);
            DestroyTexture(planeTexture);
            fineTexture = null;
            coarseTexture = null;
            supportTexture = null;
            planeTexture = null;
            planeCount = 0;
        }

        static void DestroyTexture(Texture? texture)
        {
            if (texture == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(texture);
            else
                Object.DestroyImmediate(texture);
        }

        /// <summary>
        /// Blocks until every pending bake finishes and creates its textures. Useful for loading screens and tests.<br/>
        /// 진행 중인 모든 굽기가 끝날 때까지 기다린 뒤 텍스처를 만듭니다. 로딩 화면이나 테스트에 사용합니다.
        /// </summary>
        public static void CompleteAll()
        {
            foreach (OutlineSdf sdf in cache.Values)
            {
                sdf.baking?.handle.Complete();
                sdf.Poll();
            }
        }

        /// <summary>
        /// Creates the textures if baking has finished. Must be called on the main thread.<br/>
        /// 굽기가 끝났으면 텍스처를 만듭니다. 메인 스레드에서 호출해야 합니다.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if the distance field is ready; otherwise, <see langword="false"/>.<br/>
        /// 거리장이 준비되었으면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public bool Poll()
        {
            if (isReady)
                return true;
            if (baking == null || !baking.handle.IsCompleted)
                return false;

            baking.handle.Complete();

            isConvex = baking.nonConvex[0] == 0;
            centerGap = baking.centerGap[0];

            fineTexture = CreateTexture(baking.fine, TextureFormat.RHalf, "_OutlineSdf");
            coarseTexture = CreateTexture(baking.coarse, TextureFormat.RGBAHalf, "_OutlineSdfFar");
            fineMin = baking.fine.layout.min;
            fineSize = baking.fine.layout.size;
            fineVoxel = baking.fine.layout.voxel;
            coarseMin = baking.coarse.layout.min;
            coarseSize = baking.coarse.layout.size;

            supportTexture = new Texture2D(SupportResolution, SupportResolution, TextureFormat.RGBAFloat, false, true)
            {
                name = mesh.name + "_OutlineSupport",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };
            supportTexture.SetPixelData(baking.support, 0);
            supportTexture.Apply(false, true);

            planeCount = baking.planeCount[0];
            if (planeCount > 0)
            {
                planeTexture = new Texture2D(planeCount, 1, TextureFormat.RGBAFloat, false, true)
                {
                    name = mesh.name + "_OutlinePlanes",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Point
                };
                planeTexture.SetPixelData(baking.planes.GetSubArray(0, planeCount), 0);
                planeTexture.Apply(false, true);
            }

            baking.Dispose();
            baking = null;
            return true;
        }

        Texture3D CreateTexture(Volume volume, TextureFormat format, string suffix)
        {
            int3 dims = volume.layout.dims;
            Texture3D texture = new Texture3D(dims.x, dims.y, dims.z, format, false)
            {
                name = mesh.name + suffix,
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixelData(volume.data, 0);
            texture.Apply(false, true);
            return texture;
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void RegisterReloadCleanup()
        {
            // 도메인 리로드 시 캐시 참조가 사라지므로 진행 중인 잡과 텍스처를 미리 정리
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += static () =>
            {
                foreach (OutlineSdf sdf in cache.Values)
                    sdf.Destroy();
                cache.Clear();
            };
        }
#endif
    }
}
