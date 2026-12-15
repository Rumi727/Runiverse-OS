#nullable enable
namespace RuniOS.Resource
{
    /// <summary>
    /// 에셋 핸들에 대한 사용(참조)을 추적하고, 사용 완료 시 자동으로 핸들에 반환되도록 하는 래퍼 클래스입니다.
    /// <br/>이 클래스는 <see cref="IDisposable"/> 패턴을 사용하여 에셋의 생명주기를 관리합니다.
    /// </summary>
    public sealed class AssetScope<TAsset> : IAssetScope<TAsset>
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        , IAssetScopeDiagnostics
#endif
        where TAsset : notnull
    {
        /// <summary>
        /// 이 스코프가 참조하는 <see cref="AssetHandle{T}"/>을 가져옵니다.
        /// </summary>
        public AssetHandle<TAsset> handle { get; }
        IAssetHandle<TAsset> IAssetScope<TAsset>.handle => handle;
        
        public TAsset asset { get; }

        // 핸들의 assetScopes에서 이 스코프의 위치. 이미 반환했으면 -1입니다.
        internal int index;

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        System.Diagnostics.StackTrace? IAssetScopeDiagnostics.creationStackTrace => creationStackTrace;
        // 로드를 기다린 뒤에 스코프가 만들어지면 그때의 스택은 요청한 곳이 아니므로, 핸들이 첫 await 전에 잡아서 넣어 줍니다.
        internal System.Diagnostics.StackTrace? creationStackTrace;
#endif

        /// <summary>
        /// <see cref="AssetScope{T}"/> 클래스의 새 인스턴스를 초기화합니다.
        /// </summary>
        internal AssetScope(AssetHandle<TAsset> handle, TAsset asset, int index)
        {
            this.handle = handle;
            this.asset = asset;
            this.index = index;
        }

        /// <summary>
        /// 이 <see cref="AssetScope{T}"/>에 대한 참조를 <see cref="handle"/>에 반환하고, 관련된 리소스를 정리합니다.
        /// </summary>
        public void Dispose()
        {
            handle.ReturnScope(this);
            GC.SuppressFinalize(this);
        }
        
        /// <summary>
        /// <see cref="AssetScope{T}"/>가 <see cref="Dispose()"/>를 통해 명시적으로 정리되지 않고 가비지 컬렉터에 의해 정리될 때 경고를 기록합니다.
        /// </summary>
        ~AssetScope()
        {
            string message = $"AssetScope for handle '{handle.displayName}' was finalized without being properly disposed.\n" +
                "This is likely a resource leak. Ensure 'Dispose()' or 'using' is used to dispose this IDisposable asset.";

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            if (creationStackTrace != null)
                message += $"\nThe scope's creation stack trace is as follows: {creationStackTrace}";
#endif

            Debug.RuntimeLogError(message);
        }
    }
}