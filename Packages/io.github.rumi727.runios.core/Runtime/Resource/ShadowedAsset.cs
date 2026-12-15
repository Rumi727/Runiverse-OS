#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
namespace RuniOS.Resource
{
    /// <summary>
    /// Represents an asset that a resource pack provides but that is hidden by a resource pack with higher priority.<br/>
    /// 리소스팩이 제공하지만 우선순위가 더 높은 리소스팩에 가려진 에셋을 나타냅니다.
    /// </summary>
    /// <param name="assetId">
    /// The identifier of the hidden asset.<br/>
    /// 가려진 에셋의 식별자입니다.
    /// </param>
    /// <param name="resourcePack">
    /// The resource pack whose asset is hidden.<br/>
    /// 에셋이 가려진 쪽의 리소스팩입니다.
    /// </param>
    public readonly record struct ShadowedAsset(Identifier assetId, ResourcePack resourcePack);
}
#endif
