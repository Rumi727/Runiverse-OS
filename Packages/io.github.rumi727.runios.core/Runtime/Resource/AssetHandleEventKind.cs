#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
namespace RuniOS.Resource
{
    /// <summary>
    /// Specifies what happened in an <see cref="AssetHandleEvent"/>.<br/>
    /// <see cref="AssetHandleEvent"/>에서 일어난 일을 지정합니다.
    /// </summary>
    public enum AssetHandleEventKind
    {
        /// <summary>
        /// A scope request started loading the asset.<br/>
        /// 스코프 요청이 에셋 로드를 시작했습니다.
        /// </summary>
        loadStarted,

        /// <summary>
        /// The load succeeded.<br/>
        /// 로드가 성공했습니다.
        /// </summary>
        loadSucceeded,

        /// <summary>
        /// The load failed.<br/>
        /// 로드가 실패했습니다.
        /// </summary>
        loadFailed,

        /// <summary>
        /// The last scope was returned and the delayed unload was scheduled.<br/>
        /// 마지막 스코프가 반환되어 지연 언로드가 예약되었습니다.
        /// </summary>
        unloadScheduled,

        /// <summary>
        /// A new scope was created while the unload was scheduled, so the unload was canceled.<br/>
        /// 언로드가 예약된 동안 새 스코프가 만들어져 언로드가 취소되었습니다.
        /// </summary>
        unloadCanceled,

        /// <summary>
        /// The asset was unloaded.<br/>
        /// 에셋이 언로드되었습니다.
        /// </summary>
        unloaded
    }
}
#endif
