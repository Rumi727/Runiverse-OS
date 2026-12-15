#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
namespace RuniOS.Resource
{
    // 에디터의 추적 UI가 에셋 타입을 모른 채 AssetHandle<T>의 상태를 읽기 위한 인터페이스입니다.
    internal interface IAssetHandleDiagnostics
    {
        string displayName { get; }

        bool isLoading { get; }
        bool isLoaded { get; }
        bool lastLoadFailed { get; }

        int unloadDelayFrame { get; }

        // 언로드 대기 중이면 대기를 시작한 R3 프레임, 아니면 null입니다.
        long? unloadRequestedFrame { get; }

        // 반환되지 않았고 아직 GC되지 않은 스코프 수입니다.
        int CountLiveScopes();

        void CollectLiveScopes(List<IAssetScope> results);

        // 오래된 것부터 추가합니다.
        void CollectHistory(List<AssetHandleEvent> results);
    }
}
#endif
