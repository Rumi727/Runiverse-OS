#nullable enable
using UnityEngine.Rendering;

namespace RuniOS.Effects
{
    // 직렬화된 값을 유지하려고 제거된 Square(0), Octagon(1)의 번호를 비워 둠
    public enum OutlineShape { CircleJFA = 2, SoftBlur = 3 }

    public enum OutlineVisibility
    {
        Normal = CompareFunction.LessEqual,
        AlwaysOnTop = CompareFunction.Always,
        OccludedOnly = CompareFunction.Greater
    }

    /// <summary>
    /// Holds the outline profiles of a camera. The render pipeline backend draws them.<br/>
    /// 카메라의 외곽선 프로필을 보관합니다. 그리기는 렌더 파이프라인 백엔드가 합니다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class MergeOutlineEffect : MonoBehaviour
    {
        [Serializable]
        public class OutlineProfile
        {
            public string name = "New Profile";
            public Color color = Color.white;
            [Range(0, 100)] public float width = 5f;

            [Header("Shape Settings")]
            public OutlineShape shape = OutlineShape.CircleJFA;
            [Range(0, 1)] [Tooltip("CircleJFA 전용")] public float softness = 0.5f;
            [Range(1, 10)] [Tooltip("SoftBlur 전용 (선명도)")] public float hardness = 3f;
            [Range(1, 4)] [Tooltip("SoftBlur 전용 (반복횟수)")] public int iterations = 1;

            public OutlineVisibility visibility = OutlineVisibility.AlwaysOnTop;

            [Header("Optimization")]
            [Range(1, 8)] public int downsample = 1;
        }

        [Header("Settings List")]
        public List<OutlineProfile> profiles => _profiles;
        [SerializeField] List<OutlineProfile> _profiles = new List<OutlineProfile>();
    }
}
