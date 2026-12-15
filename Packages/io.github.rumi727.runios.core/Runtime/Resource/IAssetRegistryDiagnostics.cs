#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
namespace RuniOS.Resource
{
    // 에디터의 추적 UI가 핸들 타입을 모른 채 AssetRegistry<THandle>의 진단 정보를 읽기 위한 인터페이스입니다.
    internal interface IAssetRegistryDiagnostics
    {
        // 마지막 다시 로드에서 우선순위가 더 높은 팩에 가려진 에셋과, 가려진 쪽의 팩입니다.
        IReadOnlyList<(Identifier assetId, ResourcePack resourcePack)> shadowedAssets { get; }
    }
}
#endif
