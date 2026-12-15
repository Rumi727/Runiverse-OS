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
    }
}
#endif
