#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
namespace RuniOS.Resource
{
    internal enum AssetHandleEventKind
    {
        loadStarted,
        loadSucceeded,
        loadFailed,
        unloadScheduled,
        unloadCanceled,
        unloaded
    }
}
#endif
