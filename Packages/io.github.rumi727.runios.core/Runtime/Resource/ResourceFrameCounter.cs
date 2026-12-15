#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using R3;

namespace RuniOS.Resource
{
    // R3 기본 프레임 공급자가 돌린 횟수를 셉니다.
    // DebounceFrame은 프레임 번호가 아니라 공급자가 자신을 돌린 횟수를 세므로, 지연 언로드까지 남은 프레임도 같은 방식으로 세야 맞습니다.
    // 에디터 편집 모드에서는 공급자가 돌아도 Time.frameCount가 거의 오르지 않아 GetFrameCount로는 맞지 않습니다.
    sealed class ResourceFrameCounter : IFrameRunnerWorkItem
    {
        // 처음 읽을 때 공급자에 등록합니다. 그 전의 프레임은 셀 필요가 없습니다.
        public static long frameCount
        {
            get
            {
                if (instance == null)
                {
                    instance = new ResourceFrameCounter();
                    ObservableSystem.DefaultFrameProvider.Register(instance);
                }

                return instance.count;
            }
        }
        static ResourceFrameCounter? instance;

        long count;

        bool IFrameRunnerWorkItem.MoveNext(long frameCount)
        {
            count++;
            return true;
        }
    }
}
#endif
