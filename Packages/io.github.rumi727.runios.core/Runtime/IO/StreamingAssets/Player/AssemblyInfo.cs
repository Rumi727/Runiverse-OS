#nullable enable
using UnityEngine.Scripting;

// 아무도 참조하지 않고 OnAssemblyLoaded로 서비스만 등록하므로, 플레이어 빌드에서 어셈블리째 스트리핑되지 않도록 항상 링크함
[assembly: AlwaysLinkAssembly]
