#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using R3;
using System.Diagnostics;

namespace RuniOS.Resource
{
    public abstract partial class AssetHandle<TAsset> : IAssetHandleDiagnostics
    {
        const int historyCapacity = 32;

        string IAssetHandleDiagnostics.displayName => displayName;

        bool IAssetHandleDiagnostics.isLoaded => assetObject != null && !IsDefaultAsset(assetObject);

        // ReSharper disable once ConvertToAutoProperty
        bool IAssetHandleDiagnostics.lastLoadFailed => lastLoadFailed;

        long? IAssetHandleDiagnostics.unloadRequestedFrame => _unloadSubscription != null ? unloadRequestedFrame : null;
        // 마지막으로 언로드 대기를 시작한 R3 프레임. 대기 중인지는 _unloadSubscription으로 판단합니다.
        long unloadRequestedFrame;

        // 처음 기록할 때 만드는 원형 버퍼. historyStart는 가장 오래된 항목의 위치입니다.
        AssetHandleEvent[]? history;
        int historyStart;
        int historyCount;

        int IAssetHandleDiagnostics.CountLiveScopes()
        {
            int count = 0;
            for (int i = 0; i < assetScopes.Count; i++)
            {
                if (assetScopes[i].TryGetTarget(out _))
                    count++;
            }

            return count;
        }

        void IAssetHandleDiagnostics.CollectLiveScopes(List<IAssetScope> results)
        {
            for (int i = 0; i < assetScopes.Count; i++)
            {
                if (assetScopes[i].TryGetTarget(out AssetScope<TAsset>? scope))
                    results.Add(scope);
            }
        }

        void IAssetHandleDiagnostics.CollectHistory(List<AssetHandleEvent> results)
        {
            if (history == null)
                return;

            for (int i = 0; i < historyCount; i++)
                results.Add(history[(historyStart + i) % historyCapacity]);
        }

        void RecordEvent(AssetHandleEventKind kind, StackTrace? stackTrace = null)
        {
            if (!ResourceDiagnostics.recordStackTraces)
                return;

            history ??= new AssetHandleEvent[historyCapacity];

            AssetHandleEvent item = new AssetHandleEvent(kind, ObservableSystem.DefaultFrameProvider.GetFrameCount(), UnityEngine.Time.realtimeSinceStartupAsDouble, stackTrace);
            if (historyCount < historyCapacity)
            {
                history[(historyStart + historyCount) % historyCapacity] = item;
                historyCount++;
            }
            else
            {
                // 가득 찼으면 가장 오래된 항목을 덮어씁니다.
                history[historyStart] = item;
                historyStart = (historyStart + 1) % historyCapacity;
            }
        }
    }
}
#endif
