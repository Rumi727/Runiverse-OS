#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
namespace RuniOS.Resource
{
    /// <summary>
    /// Provides diagnostic information about an asset registry without depending on the handle type.<br/>
    /// This type exists only in the editor and in builds with <c>UNITY_ENABLE_CHECKS</c>.
    /// <br/><br/>
    /// 핸들 타입에 의존하지 않고 에셋 레지스트리의 진단 정보를 제공합니다.<br/>
    /// 이 타입은 에디터와 <c>UNITY_ENABLE_CHECKS</c>가 정의된 빌드에만 존재합니다.
    /// </summary>
    public interface IAssetRegistryDiagnostics
    {
        /// <summary>
        /// Gets the assets that were hidden by a resource pack with higher priority in the last reload.<br/>
        /// 마지막 리로드에서 우선순위가 더 높은 리소스팩에 가려진 에셋들을 가져옵니다.
        /// </summary>
        /// <remarks>
        /// Only registries that record them, such as <see cref="SimpleAssetRegistry{THandle}"/>, fill this list. Registries that merge assets from every pack leave it empty.<br/>
        /// <see cref="SimpleAssetRegistry{THandle}"/>처럼 기록하는 레지스트리만 이 목록을 채웁니다. 모든 팩의 에셋을 합치는 레지스트리는 비워 둡니다.
        /// </remarks>
        IReadOnlyList<ShadowedAsset> shadowedAssets { get; }

        /// <summary>
        /// Gets the handles that reloads removed from this registry while they still held an asset or live scopes.<br/>
        /// 리로드로 이 레지스트리에서 빠졌지만 아직 에셋이나 살아 있는 스코프를 가지고 있던 핸들들을 가져옵니다.
        /// </summary>
        /// <remarks>
        /// A handle is removed when a reload replaces it with a new handle or when no resource pack provides its asset any more.<br/>
        /// Entries are added and cleaned up at the end of each reload. An entry stays until a later reload finds that its handle was garbage collected, or that it has no asset and no live scopes.
        /// <br/><br/>
        /// 핸들은 리로드가 새 핸들로 바꾸거나 그 에셋을 제공하는 리소스 팩이 없어지면 빠집니다.<br/>
        /// 항목은 리로드가 끝날 때마다 추가되고 정리됩니다. 이후 리로드에서 핸들이 가비지 컬렉트되었거나, 에셋도 살아 있는 스코프도 없다고 확인될 때까지 남습니다.
        /// </remarks>
        IReadOnlyList<RetiredAssetHandle> retiredHandles { get; }
    }
}
#endif
