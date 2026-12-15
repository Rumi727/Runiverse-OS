#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
namespace RuniOS.Resource
{
    /// <summary>
    /// Represents the load state of an asset handle observed through <see cref="IAssetHandleDiagnostics"/>.<br/>
    /// <see cref="IAssetHandleDiagnostics"/>로 관찰한 에셋 핸들의 로드 상태를 나타냅니다.
    /// </summary>
    public enum AssetHandleState
    {
        /// <summary>
        /// The asset is not loaded.<br/>
        /// 에셋이 로드되어 있지 않습니다.
        /// </summary>
        unloaded,

        /// <summary>
        /// The asset is being loaded.<br/>
        /// 에셋을 로드하는 중입니다.
        /// </summary>
        loading,

        /// <summary>
        /// The asset is loaded.<br/>
        /// 에셋이 로드되어 있습니다.
        /// </summary>
        loaded,

        /// <summary>
        /// The last load failed and the asset is not loaded.<br/>
        /// 마지막 로드가 실패해서 에셋이 로드되어 있지 않습니다.
        /// </summary>
        failed
    }
}
#endif
