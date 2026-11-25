#nullable enable
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

namespace RuniOS.Effects
{
    /// <summary>
    /// Draws an outline around the mesh of this object.<br/>
    /// The gap and width can change every frame without rebaking, and all outlines are batched by <see cref="OutlineRenderer"/>.
    /// <br/><br/>
    /// 이 오브젝트의 메시 둘레에 외곽선을 그립니다.<br/>
    /// 갭과 두께를 매 프레임 바꿔도 다시 굽지 않으며, 모든 외곽선은 <see cref="OutlineRenderer"/>가 묶어서 그립니다.
    /// </summary>
    /// <remarks>
    /// The mesh's distance field is baked once by <see cref="OutlineSdf"/>, and the shader raymarches each view ray to test whether it passes between the gap and the gap plus the width from the surface.<br/>
    /// The mesh must have Read/Write enabled. Skinned meshes use their bind pose.
    /// <br/><br/>
    /// 메시의 거리장을 <see cref="OutlineSdf"/>가 한 번 구워 두고, 셰이더가 시선마다 표면에서 갭 ~ 갭+두께 거리 안을 지나가는지 레이마칭으로 판정합니다.<br/>
    /// 메시의 Read/Write가 켜져 있어야 하며, 스킨드 메시는 바인드 포즈 기준으로 그립니다.
    /// <br/><br/>
    /// When a scene loads, distance fields are baked ahead of time for every outline in it, including inactive ones.<br/>
    /// Call <see cref="OutlineSdf.Get"/> while loading for outlines created later from inactive prefabs.
    /// <br/><br/>
    /// 씬이 로드되면 꺼져 있는 것을 포함해 씬 안의 모든 외곽선의 거리장을 미리 굽습니다.<br/>
    /// 나중에 꺼진 프리팹으로 생성하는 외곽선은 로딩 중에 <see cref="OutlineSdf.Get"/>을 호출해 두면 됩니다.
    /// </remarks>
    [ExecuteAlways]
    [RequireComponent(typeof(Renderer))]
    public partial class SimpleMeshOutline : MonoBehaviour
    {
        /// <summary>
        /// Gets or sets the outline color. An alpha of 0 skips drawing.<br/>
        /// 외곽선 색을 가져오거나 설정합니다. 알파가 0이면 그리지 않습니다.
        /// </summary>
        public Color color
        {
            get => _color;
            set => _color = value;
        }
        [SerializeField] Color _color = Color.white;

        /// <summary>
        /// Gets or sets the outline width in local units, or in pixels when <see cref="usePixelWidth"/> is <see langword="true"/>.<br/>
        /// 외곽선 두께를 가져오거나 설정합니다. 로컬 단위이며, <see cref="usePixelWidth"/>가 <see langword="true"/>면 픽셀 단위입니다.
        /// </summary>
        public float width
        {
            get => _width;
            set => _width = value;
        }
        [SerializeField, Min(0)] float _width = 0.05f;

        /// <summary>
        /// Gets or sets a value indicating whether <see cref="width"/> is measured in pixels.<br/>
        /// <see cref="width"/>를 픽셀 단위로 쓸지 여부를 가져오거나 설정합니다.
        /// </summary>
        public bool usePixelWidth
        {
            get => _usePixelWidth;
            set => _usePixelWidth = value;
        }
        [FormerlySerializedAs("_useFixedWidth"), SerializeField] bool _usePixelWidth = false;

        /// <summary>
        /// Gets or sets the gap between the object and the outline in local units, or in pixels when <see cref="usePixelGap"/> is <see langword="true"/>.<br/>
        /// 물체와 외곽선 사이 간격을 가져오거나 설정합니다. 로컬 단위이며, <see cref="usePixelGap"/>이 <see langword="true"/>면 픽셀 단위입니다.
        /// </summary>
        public float gap
        {
            get => _gap;
            set => _gap = value;
        }
        [SerializeField, Min(0)] float _gap = 0f;

        /// <summary>
        /// Gets or sets a value indicating whether <see cref="gap"/> is measured in pixels.<br/>
        /// <see cref="gap"/>을 픽셀 단위로 쓸지 여부를 가져오거나 설정합니다.
        /// </summary>
        public bool usePixelGap
        {
            get => _usePixelGap;
            set => _usePixelGap = value;
        }
        [FormerlySerializedAs("_useFixedGap"), SerializeField] bool _usePixelGap = false;

        /// <summary>
        /// Gets or sets a value indicating whether the outline keeps the sharp corners of the mesh instead of rounding them.<br/>
        /// Only convex meshes with up to <see cref="OutlineSdf.MaxPlaneCount"/> face planes are supported; other meshes always use rounded corners.
        /// <br/><br/>
        /// 외곽선이 모서리를 둥글리지 않고 메시의 각진 모서리를 그대로 따를지 여부를 가져오거나 설정합니다.<br/>
        /// 면 평면이 <see cref="OutlineSdf.MaxPlaneCount"/>개 이하인 볼록한 메시만 지원하며, 그 외의 메시는 항상 둥근 모서리로 그립니다.
        /// </summary>
        public bool sharpCorners
        {
            get => _sharpCorners;
            set => _sharpCorners = value;
        }
        [SerializeField] bool _sharpCorners = false;

        /// <summary>
        /// Gets or sets how the outline is depth-tested against other objects.<br/>
        /// 외곽선을 다른 물체와 어떻게 깊이 비교할지 가져오거나 설정합니다.
        /// </summary>
        public OutlineVisibility outlineVisibility
        {
            get => _outlineVisibility;
            set => _outlineVisibility = value;
        }
        [SerializeField] OutlineVisibility _outlineVisibility = OutlineVisibility.Normal;

        MeshFilter? meshFilter;
        SkinnedMeshRenderer? skinnedMeshRenderer;
        // 에디터는 스크립트를 다시 불러올 때 private 필드도 보존하는데, sdf(일반 클래스)는 사라지고 메시 참조만 남으면
        // 메시가 그대로라고 판단해 거리장을 다시 가져오지 않으므로 둘 다 보존하지 않음
        [NonSerialized] Mesh? sdfMesh;
        [NonSerialized] OutlineSdf? sdf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterScenePrebake()
        {
            // 도메인 리로드 없이 플레이 모드에 들어가면 다시 호출되므로 중복 구독 방지
            SceneManager.sceneLoaded -= PrebakeScene;
            SceneManager.sceneLoaded += PrebakeScene;
        }

        /// <summary>
        /// 꺼진 채로 있다가 나중에 켜지는 외곽선(노트 등)이 켜지는 순간 굽기 시작하면 늦게 나타나므로,
        /// 씬이 로드될 때 꺼진 것까지 찾아 미리 굽기 시작함
        /// </summary>
        static void PrebakeScene(Scene scene, LoadSceneMode mode)
        {
            foreach (SimpleMeshOutline outline in FindObjectsByType<SimpleMeshOutline>(FindObjectsInactive.Include))
            {
                outline.FindRenderers();
                Mesh? mesh = outline.GetSharedMesh();
                if (mesh != null)
                    OutlineSdf.Get(mesh);
            }
        }

        void OnEnable()
        {
            FindRenderers();
            OutlineRenderer.Register(this);
        }

        void OnDisable() => OutlineRenderer.Unregister(this);

        void FindRenderers()
        {
            meshFilter = GetComponent<MeshFilter>();
            skinnedMeshRenderer = GetComponent<SkinnedMeshRenderer>();
        }

        Mesh? GetSharedMesh()
        {
            if (meshFilter != null && meshFilter.sharedMesh != null)
                return meshFilter.sharedMesh;
            if (skinnedMeshRenderer != null && skinnedMeshRenderer.sharedMesh != null)
                return skinnedMeshRenderer.sharedMesh;
            return null;
        }

        /// <summary>그릴 준비가 된 거리장을 가져옴. 메시가 바뀌었으면 새로 받아옴</summary>
        internal OutlineSdf? GetReadySdf()
        {
            Mesh? mesh = GetSharedMesh();
            if (mesh != sdfMesh)
            {
                sdfMesh = mesh;
                sdf = mesh != null ? OutlineSdf.Get(mesh) : null;
            }

            return sdf != null && sdf.Poll() ? sdf : null;
        }
    }
}
