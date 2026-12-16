#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System.Diagnostics;

namespace RuniOS.Resource
{
    public abstract partial class AssetHandle<TAsset> : IAssetHandleDiagnostics
    {
        string IAssetHandleDiagnostics.displayName => displayName;

        AssetHandleState IAssetHandleDiagnostics.state
        {
            get
            {
                if (isLoading)
                    return AssetHandleState.loading;
                if (assetObject != null && !IsDefaultAsset(assetObject))
                    return AssetHandleState.loaded;

                return lastLoadFailed ? AssetHandleState.failed : AssetHandleState.unloaded;
            }
        }

        int IAssetHandleDiagnostics.unloadDelayFrame => unloadDelayFrame;

        int? IAssetHandleDiagnostics.remainingUnloadFrames
        {
            get
            {
                if (_unloadSubscription == null)
                    return null;

                long elapsed = ResourceFrameCounter.frameCount - unloadRequestedFrame;
                return (int)Max(unloadDelayFrame - elapsed, 0L);
            }
        }
        // 마지막으로 언로드 대기를 시작한 ResourceFrameCounter 프레임. 대기 중인지는 _unloadSubscription으로 판단합니다.
        long unloadRequestedFrame;

        int IAssetHandleDiagnostics.scopeCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < assetScopes.Count; i++)
                {
                    if (assetScopes[i].TryGetTarget(out _))
                        count++;
                }

                return count;
            }
        }

        // 상세 정보를 볼 때만 열거하므로 반복기 할당을 허용합니다.
        IEnumerable<IAssetScope> IAssetHandleDiagnostics.scopes
        {
            get
            {
                for (int i = 0; i < assetScopes.Count; i++)
                {
                    if (assetScopes[i].TryGetTarget(out AssetScope<TAsset>? scope))
                        yield return scope;
                }
            }
        }

        IReadOnlyList<AssetHandleEvent> IAssetHandleDiagnostics.history => (IReadOnlyList<AssetHandleEvent>?)history ?? Array.Empty<AssetHandleEvent>();
        // 처음 기록할 때 만듭니다.
        AssetHandleHistory? history;

        void RecordEvent(AssetHandleEventKind kind, StackTrace? stackTrace = null)
        {
            if (!ResourceDiagnostics.recordStackTraces)
                return;

            history ??= new AssetHandleHistory();
            history.Add(new AssetHandleEvent(kind, ResourceFrameCounter.frameCount, UnityEngine.Time.realtimeSinceStartupAsDouble, stackTrace));
        }
    }
}
#endif
