#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
namespace RuniOS.Resource
{
    /// <summary>
    /// Represents a handle that a reload removed from an asset registry while it still held an asset or live scopes.<br/>
    /// This type exists only in the editor and in builds with <c>UNITY_ENABLE_CHECKS</c>.
    /// <br/><br/>
    /// 리로드로 에셋 레지스트리에서 빠졌지만 아직 에셋이나 살아 있는 스코프를 가지고 있던 핸들을 나타냅니다.<br/>
    /// 이 타입은 에디터와 <c>UNITY_ENABLE_CHECKS</c>가 정의된 빌드에만 존재합니다.
    /// </summary>
    /// <remarks>
    /// The handle is referenced weakly, so keeping this entry does not keep the handle alive.<br/>
    /// 핸들은 약한 참조로 가리키므로 이 항목이 있어도 핸들이 살아남지 않습니다.
    /// </remarks>
    public sealed class RetiredAssetHandle
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="RetiredAssetHandle"/> class.<br/>
        /// <see cref="RetiredAssetHandle"/> 클래스의 새 인스턴스를 초기화합니다.
        /// </summary>
        /// <param name="assetId">
        /// The identifier the handle was registered with.<br/>
        /// 핸들이 등록되어 있던 식별자입니다.
        /// </param>
        /// <param name="handle">
        /// The handle that was removed from the registry. It is referenced weakly.<br/>
        /// 레지스트리에서 빠진 핸들입니다. 약한 참조로 가리킵니다.
        /// </param>
        /// <remarks>
        /// <see cref="AssetRegistry{THandle}"/> creates these itself. A registry that implements <see cref="IAssetRegistryDiagnostics"/> directly creates them for <see cref="IAssetRegistryDiagnostics.retiredHandles"/>.<br/>
        /// <see cref="AssetRegistry{THandle}"/>는 이 항목을 스스로 만듭니다. <see cref="IAssetRegistryDiagnostics"/>를 직접 구현한 레지스트리는 <see cref="IAssetRegistryDiagnostics.retiredHandles"/>를 채우려고 이 항목을 만듭니다.
        /// </remarks>
        public RetiredAssetHandle(Identifier assetId, IAssetHandle handle)
        {
            this.assetId = assetId;
            reference = new WeakReference<IAssetHandle>(handle);
        }

        /// <summary>
        /// Gets the identifier the handle was registered with.<br/>
        /// 핸들이 등록되어 있던 식별자를 가져옵니다.
        /// </summary>
        public Identifier assetId { get; }

        /// <summary>
        /// Gets the handle, or <see langword="null"/> if it has been garbage collected.<br/>
        /// 핸들을 가져옵니다. 가비지 컬렉트되었으면 <see langword="null"/>입니다.
        /// </summary>
        public IAssetHandle? handle => reference.TryGetTarget(out IAssetHandle? target) ? target : null;
        readonly WeakReference<IAssetHandle> reference;

        // 에셋도 살아 있는 스코프도 없으면 더 볼 것이 없습니다. 진단 정보가 없는 핸들은 상태를 알 수 없으므로 보지 않습니다.
        internal static bool IsReleased(IAssetHandle? handle) =>
            handle is not IAssetHandleDiagnostics diagnostics
            || (diagnostics.state is AssetHandleState.unloaded or AssetHandleState.failed && diagnostics.scopeCount == 0);
    }
}
#endif
