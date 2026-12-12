> 보류된 설계입니다. 구현되지 않았습니다. 다시 시작하기 전에 조회 비용부터 해결해야 합니다.
>
> - 에셋 타입별로 정렬된 후보 배열을 캐시해, 관계없는 서비스를 확인하지 않는다.
> - 레지스트리처럼 바로 답할 수 있는 서비스는 비동기 단계를 거치지 않는 동기 경로로 먼저 조회한다.
> - "없음"도 다음 리로드나 서비스 변경 때까지 기억해, 같은 id로 Resources에 반복해서 묻지 않는다.
> - `IsSameTarget`에서 찾은 핸들을 로드에 다시 써서 조회를 한 번으로 줄인다.
> - 오브젝트 수천 개로 지금 구조와 비교 측정한 뒤에 결정한다.

# 리소스 서비스: 레지스트리를 그 하위로

## Context

`AssetRef`는 지금 리소스 레지스트리나 직접 넣은 에셋만 가리킬 수 있다. 프레임워크 사용자가 core를 고치지 않고 Unity Resources, Addressables, AssetBundle, 모드 같은 출처를 붙일 수 있게 한다.

확정된 원칙:
- **내부 코드도 외부 코드처럼 취급한다.** 레지스트리는 리소스 서비스의 하위이고, 외부 리소스 서비스와 똑같이 `ServiceRegistry`에 등록한다. 전용 관리자를 두지 않는다.
- **네임스페이스는 누가 만들었는지를 나타낸다.** core가 만든 것은 Unity 기능을 감싼 것이라도 `runios`다. 서비스 id는 `{만든 쪽}:resources/{이름}`으로 통일한다.
- 키는 `Identifier`다. 출처의 주소가 아니라 프로젝트 안의 식별자이며, 실제 대상으로 바꾸는 규칙은 리소스 서비스의 책임이다.
- 계약은 타입 체크(`CanProvide`), 비동기 조회인 `Contains`와 `GetHandle`, 아는 만큼만 답하는 나열(`GetKnownAssetIds`)이다. 타입 체크는 **낙관적**이다. `true`는 "시도해 볼 수 있다"는 뜻일 뿐이다. 반면 `Contains`가 `true`이거나 `GetHandle`이 핸들을 돌려주면 실제로 있다는 뜻이다. 비용은 구현 자유이며, scope는 발급하지 않는다.
- Unity Resources 서비스는 core에 포함한다. 에디터 테마 변형은 범위 밖이다.

## 핵심 설계

```
IService
└─ IResourceService                      조회, 자동 탐색, 나열은 모두 이 계약으로
   ├─ IResourceService<THandle>          구체 핸들 타입을 아는 계약                  ← UnityResourcesService
   └─ IAssetRegistry                     리소스 서비스 + 리소스팩에서 색인을 채우는 Reload
      └─ IAssetRegistry<THandle>         IResourceService<THandle>도 함께 상속
         └─ AssetRegistry<THandle>                                                 ← Texture, Sprite, Sound ...
```

```csharp
public interface IResourceService : IService
{
    int priority => 0;

    bool CanProvide(Type assetType);

    UniTask<bool> Contains(Type assetType, Identifier assetId);
    UniTask<IAssetHandle?> GetHandle(Type assetType, Identifier assetId);

    IEnumerable<Identifier> GetKnownAssetIds(Type assetType) => [];
}

public interface IResourceService<THandle> : IResourceService where THandle : IAssetHandle
{
    UniTask<(bool found, THandle? handle)> TryGetHandle(Type assetType, Identifier assetId);

    // 비제네릭 GetHandle은 위 메서드로 넘기는 기본 구현을 제공
}
```

- **이름:** 기존 서비스는 계약 이름과 id 앞부분이 짝이다(`IFileOpenService` ↔ `file-open/linux`). id가 `resources/...`이므로 계약은 `IResourceService`이고, `ResourceManager`·`ResourceKey`와도 맞는다. 처음 이름의 resolver라는 말은 쓰지 않는다.
- **비제네릭과 `THandle` 제네릭을 짝으로 둔다.** `IAssetRegistry`/`IAssetRegistry<THandle>`와 같은 모양이다. 서비스를 직접 쓰는 코드는 구체 핸들을 캐스팅 없이 받고, `InstanceAssetHandle<T>` 같은 struct 핸들도 박싱되지 않는다. 매개변수가 에셋 타입이 아니라 핸들 타입이므로 여러 타입을 제공하는 서비스도 구현할 수 있고, `AssetRegistry<THandle>`의 매개변수도 늘지 않는다.
- `ResourceManager`를 거치는 조회는 비제네릭 계약을 쓴다. 이때 struct 핸들이 박싱되는 것은 지금과 같다.
- **`Contains`와 `GetHandle`도 `Type`을 받는 이유:** 같은 경로가 타입에 따라 다른 에셋이 된다. 예를 들어 스프라이트로 임포트한 이미지를 타입 없이 `Resources.Load`하면 `Texture2D`가 나와 `AssetRef<Sprite>`가 실패한다.
- **조회는 비동기다.** id마다 서버에 물어야 하는 출처처럼, 미리 색인을 만들 수 없고 조회 자체가 비동기인 경우가 있다. 로드 흐름은 이미 대부분 비동기 `ReloadCore` 안에 있어 번지는 범위가 작다.
  - 레지스트리처럼 바로 답할 수 있는 서비스는 완료된 `UniTask`를 돌려준다. 기다리는 프레임이나 추가 할당이 없어 지금과 같은 시점에 끝난다. `IAssetRegistry`의 동기 `ContainsKey`와 `TryGetHandle(Identifier, out)`은 그대로 남는다.
  - 제네릭 쪽이 `(found, handle)`을 돌려주는 이유: 비동기라 `out`을 쓸 수 없고, struct 핸들은 `null`로 "없음"을 나타낼 수 없다.
  - `isAvailable`은 초기화가 끝나지 않은 서비스를 건너뛰는 데 쓴다. 준비가 끝난 서비스는 `ResourceManager.Reload()`를 불러 이미 화면에 있는 참조를 다시 찾게 한다.
- **`GetKnownAssetIds`는 힌트다.** 지금 아는 id만 돌려주며, 빠진 것이 있어도 된다. 목록에 없다고 에셋이 없다는 뜻이 아니므로 존재 확인에는 `Contains`를 쓴다. 나열할 수 없는 출처는 기본 구현(빈 목록)을 그대로 쓴다. 나열을 위해 로드하거나 색인을 새로 만들지 않는다.
- **레지스트리와 리소스 서비스는 나란한 두 구현이 아니다.** 레지스트리는 리소스 서비스의 한 종류이고, 추가되는 책임은 "리소스팩이 바뀌면 색인을 다시 채운다"(`Reload(packs)`) 하나다. 조회, 자동 탐색, 나열은 모두 리소스 서비스 계약으로만 한다.
- **서비스는 `IAssetHandle`만 돌려주면 된다.** `IAssetHandle<T>`일 필요는 없고, 로드된 에셋이 요청한 타입이기만 하면 된다. `T`로 맞추는 일은 `T`를 아는 `ResourceManager.GetHandleAsync<T>`가 한다.

**`AssetRegistryManager`는 삭제한다.** 등록과 id 조회는 `ServiceRegistry`가 맡고, 탐색은 정렬된 목록 하나로 모은다.

```csharp
// ResourceManager
public static IReadOnlyList<IResourceService> services { get; }   // 등록된 모든 리소스 서비스, priority 내림차순
```

| 지금 | 변경 후 |
| --- | --- |
| `Register<T>()` / `Unregister<T>()` | `ServiceRegistry.Register(instance)` / `Unregister(instance)` |
| `Get(id)` | `ServiceRegistry.Get(id)` |
| `GetHandle(type, id)` (자동 탐색) | `services`를 앞에서부터 돌며 `isAvailable && CanProvide(type)`인 것에 묻기 |
| `GetAllForAsset(type)` | `services.Where(x => x.CanProvide(type))` |
| `GetAll()` (다시 로드) | `ServiceRegistry.GetAll<IAssetRegistry>()` |
| `GetAll()` (에디터 드롭다운) | `services` |
| `GetAllForAsset(type)`의 `keys` (에셋 id 나열) | 위 결과의 `GetKnownAssetIds(type)` |

- `services`는 정렬 결과를 캐시한다. `ServiceRegistry.GetAll(Type)`은 등록이 바뀔 때만 새 배열을 주므로, 받은 배열의 참조가 달라졌을 때만 다시 정렬한다. 런타임 조회와 에디터 드롭다운이 같은 목록과 순서를 쓴다.
- 타입별 사전은 두지 않는다. 리소스 서비스는 열 개 안팎이고 `CanProvide`는 타입 비교라서, 순서대로 확인해도 비용이 작다.

`automatic` 모드는 레지스트리만이 아니라 **등록된 모든 리소스 서비스**를 priority 내림차순으로 찾는다. Resources도 가장 낮은 priority로 들어가므로, 다른 곳에 없을 때만 로드를 시도한다.

특정 리소스 서비스를 끄거나 priority를 바꾸는 프로젝트 설정은 이번 범위가 아니다. 조회가 `isAvailable`과 `priority`만 보고 특정 구현을 따로 취급하지 않으므로, 나중에 설정을 붙일 때 계약을 바꿀 필요가 없다. TODO에 항목으로 남긴다.

## 변경 내용

경로 기준: `Packages/io.github.rumi727.runios.core/Runtime/Resource/`

### 1. 핸들 기반 클래스 분리
- `AssetHandle<TAsset>(int unloadDelayFrame = 600)`: 참조 카운트, 지연 언로드, 봉인, 중복 로드 방지만 남긴다. 로그용 `protected internal abstract string displayName`을 추가하고 `IsSameTarget`은 abstract로 바꾼다. `AssetScope` 소멸자 로그도 `displayName`을 쓴다.
- 새 `FileAssetHandle<TAsset>(IONode, FileMetaData, int)`: `node`, `fileMetaData`, 지금의 `IsSameTarget`을 옮긴다. `Physical`은 이 프로젝트에서 실제 디스크 경로를 뜻하는데(`PhysicalPath`, `PhysicalIOProvider`), `IONode`는 Android StreamingAssets처럼 디스크가 아닌 파일도 가리키므로 `File`을 쓴다. `Load()`를 sealed로 재정의해 `GetEntry()` 확인 뒤 `protected abstract LoadFile()`을 부른다.
- 파일 핸들 5개(Texture, Sprite, WaveAudio, NBS, VectorImage)는 상속 대상과 메서드 이름만 바꾼다.
- **동작 변경:** `GetEntry()`가 중복 로드 보호 구간 안으로 들어가, `GetScope`를 동시에 부를 때 두 번 로드할 수 있던 문제가 사라진다. `GetEntry()`의 예외는 던져지는 대신 로드 실패로 기록된다.
- `IAssetHandle.isLoading` 제거는 작업 트리에 이미 되어 있으므로 그대로 둔다.

### 2. 리소스 서비스 계약
- 작업 트리의 `IAssetResolverService`를 `IResourceService`로 이름을 바꾸고(`.meta` 유지) 위 계약으로 고친다. 초안의 식별자 프로퍼티는 `IService.id`와 같은 값이라 뺀다. `#nullable enable`과 XML 문서를 추가한다.
- 새 파일 ``IResourceService`1.cs``: `IResourceService<THandle>`.

### 3. 레지스트리를 하위로
- `IAssetRegistry : IResourceService`. `registryId`는 그대로 두고, 서비스 id는 거기서 만든다.
  ```csharp
  Identifier IService.id => GetServiceId(registryId);
  static Identifier GetServiceId(Identifier registryId) => new(registryId.nameSpace, "resources/" + registryId.path);
  ```
  - `registryId`(`runios:textures`): 리소스팩의 기본 폴더 이름과 사이드카 JSON의 키. 값과 의미가 바뀌지 않는다.
  - 서비스 id(`runios:resources/textures`): `ServiceRegistry` 등록과 `ResourceKey` 지정에 쓴다.
  - 구현체마다 정적 `serviceId = IAssetRegistry.GetServiceId(id)`를 추가한다. 코드에서 정확히 지정할 때와 매번 문자열을 만들지 않아야 하는 `LocalizationUtility`에서 쓴다.
- `AssetRegistry<THandle>`과 `SimpleAssetRegistry<THandle>`의 타입 매개변수는 그대로다. `IAssetRegistry`가 지금 있는 `providedAssetType`, `ContainsKey`, `TryGetHandle`, `keys`로 계약의 기본 구현을 제공한다.
  ```csharp
  bool IResourceService.CanProvide(Type assetType) => assetType == providedAssetType;
  // Contains, GetHandle, GetKnownAssetIds도 타입이 맞을 때만 기존 동기 멤버로 넘기고 결과를 UniTask로 감싼다
  ```
- `IAssetRegistry<THandle> : IAssetRegistry, IResourceService<THandle>`. 타입이 맞으면 기존 `TryGetHandle(Identifier, out THandle)`로 넘긴다. 비제네릭 `GetHandle`의 기본 구현이 두 부모에서 겹치므로 여기서 한 번 명시해 하나로 정한다.
- `priority`는 `IResourceService`로 옮긴다. `providedAssetType`은 그대로 둔다.
- 구현체 7개(Language, Sound, WaveAudio, NBS, Texture, Sprite, VectorImage)는 등록 부분만 바꾼다. 다른 서비스처럼 정적 `instance`를 두어 `ServiceRegistry`에 등록한다. 등록 시점은 지금의 `[OnCodeLoaded]`/`[OnCodeUnloading]`을 유지한다.
- `AssetRegistryManager`를 삭제한다(`.meta` 포함).

### 4. 조회 경로 (`ResourceManager`)
- `GetHandle<T>`는 모두 `UniTask`를 돌려주는 `GetHandleAsync<T>`가 된다.
- `GetHandleAsync<T>(ResourceKey)`: `ServiceRegistry.Get(id)`가 사용 가능한(`isAvailable`) `IResourceService`이면 `GetHandle(typeof(T), ...)`를 기다린다.
- 받은 핸들이 이미 `IAssetHandle<T>`이면 그대로 쓰고(레지스트리는 모두 여기에 해당), 아니면 `CastAssetHandle<T>`로 감싼다.
  - 새 `CastAssetHandle<T>`/`CastAssetScope<T>`(internal, `InstanceAssetHandle`처럼 `record struct`): 안쪽 핸들과 scope에 그대로 넘기고 에셋만 `T`로 변환한다. 에셋이 `T`가 아니면 안쪽 scope를 반납하고 오류를 기록한 뒤 `null`을 돌려준다.
  - `IsSameTarget`은 상대도 `CastAssetHandle<T>`이면 안쪽 핸들끼리 비교한다. 그래서 다시 로드해도 같은 에셋은 유지된다.
- `GetHandleAsync<T>(Identifier)`: 시작할 때의 `services`를 순서대로 하나씩 기다리며 처음 찾은 핸들을 쓴다. 높은 priority에서 찾으면 Resources에는 묻지 않는다. 같은 priority의 순서는 지금처럼 지정하지 않는다.
- 비제네릭 `GetHandle(ResourceKey)`는 타입을 모르면 새 계약을 부를 수 없어 제거한다. 유일한 외부 사용처 `NBSInstrumentBank.IsSameTarget`은 `GetHandleAsync<WaveAudioClip>(key)`로 바꾼다.
- 비동기로 바뀌는 호출자:
  - `AssetRef.GetHandle`/`IsSameTarget` → `GetHandleAsync`/`IsSameTargetAsync`. `IAssetHandle.IsSameTarget`은 이미 얻은 핸들끼리의 비교라 동기로 남는다.
  - 이미 비동기인 곳은 `await`만 추가: `AssetScopeBinder`, `AssetScopeManipulator`, `WaveAudioSource`, `NoteBlockSource`.
  - `NBSInstrumentBank.IsSameTarget`과 이를 쓰는 `NBSPreview.Reload`도 비동기로 바꾼다. `NBSPreview`는 기다리는 동안 사전이 바뀔 수 있으므로 배열로 고정해 돌고, 기다린 뒤 아직 유효한 항목인지 확인한다.
  - `IONodeMultiColumnTreeView.GetIcon`은 확장자 아이콘이 있는지 동기로 확인한다. `UniTask`를 돌려주게 바꾸고, 기다린 뒤 셀이 다른 항목에 재사용됐으면 결과를 버린다. `protected virtual`이므로 재정의한 코드에 영향이 있다.
- `ReloadCore`는 `IAssetRegistry` 서비스를 배열로 고정한 뒤 다시 로드한다.
- `LocalizationUtility`는 `ServiceRegistry.Get(LanguageAssetRegistry.serviceId) as LanguageAssetRegistry`를 쓴다. 자주 불리므로 LINQ를 거치는 `Get<T>()` 대신 id 조회를 쓴다.

### 5. 이름을 의미에 맞추기
- `ResourceKey.registryId` → `serviceId`. `[FormerlySerializedAs("registryId")]`로 필드를 잇는다.
- **저장된 값도 바뀐다.** 이제 서비스 id를 담으므로 `runios:waves`는 `runios:resources/waves`가 되어야 한다. 저장소에서 값이 들어 있는 곳은 `SampleScene.unity` 한 군데(`waves`)뿐이라 직접 고친다. 옛 값을 자동으로 변환하는 코드는 넣지 않는다.
- `NBSInstrumentBank`의 `WaveAudioAssetRegistry.id` 두 곳은 `serviceId`로 바꾼다. 사이드카를 읽는 `TextureAssetRegistry.id` 등은 레지스트리 id이므로 그대로 둔다.
- `AssetRefMode.registry` → `service`. 값(1)은 그대로다.
- 사용처: `AssetRef`, `AudioPlayerManager.Create`, `NoteBlockSource.Lifecycle`, `AssetScopeManipulator`, 에디터 필드.
- `ResourceKey`를 JSON으로 저장한 UXML은 옛 이름을 읽지 못하지만, 저장소의 UXML에서는 쓰는 곳을 찾지 못했다.

### 6. Unity Resources 서비스 (`UnityResources/`)
- `UnityResourcesService : IResourceService<UnityResourcesAssetHandle>`, id는 `runios:resources/unity-resources`, priority는 `int.MinValue`. 정적 `instance`를 다른 서비스처럼 `[OnAssemblyLoaded]`에서 등록한다.
- 변환 규칙: `네임스페이스:경로` → `Resources.LoadAsync("네임스페이스/경로", typeof(T))`. Unity 문서상 대소문자를 구분하지 않으므로 `runios:effects/mergeoutline`은 `Resources/RuniOS/Effects/MergeOutline`을 찾는다.
  - 공백이 든 이름과 Resources 바로 아래의 에셋은 가리킬 수 없다. 필요하면 다른 규칙의 리소스 서비스를 등록한다.
- `GetKnownAssetIds`는 기본 구현(빈 목록)을 쓴다. Resources는 런타임에 목록을 얻을 수 없다.
- `CanProvide`는 `UnityEngine.Object` 계열이면 항상 `true`다. `LocalizationData` 같은 일반 C# 타입은 Resources에 있을 수 없으므로 로드하지 않고 거른다.
- 존재는 매번 `Resources.LoadAsync`로 확인한다. 조회가 비동기라 메인 스레드를 멈추지 않는다. 핸들은 `(Type, Identifier)`별로 캐시해 참조 카운트를 공유하며, 동시에 조회해도 핸들이 하나만 남도록 기다린 뒤 캐시를 다시 확인한다.
- `UnityResourcesAssetHandle(Type, Identifier) : AssetHandle<Object>`: `Resources.LoadAsync`를 쓰고, `IsDefaultAsset`은 파괴된 Unity 객체도 걸러낸다. 서비스가 `IAssetHandle`만 돌려주면 되므로 타입별 핸들을 리플렉션으로 만들 필요가 없다.
- **동작 변경:** 자동 탐색이 다른 곳에서 못 찾은 id를 Resources에서도 찾는다. 그래서 어디에도 없는 id는 "없음"으로 확정되기까지 한두 프레임 늦어질 수 있다.
- **TODO와 달라지는 점:** `Unload`는 `Resources.UnloadAsset`을 부르지 않고 참조만 놓는다. Unity 문서에 따르면 언로드된 객체는 무효가 되어 되살릴 수 없는데, Resources는 모두에게 같은 인스턴스를 주므로 다른 사용처까지 깨진다. 해제는 `Resources.UnloadUnusedAssets`에 맡긴다.

### 7. 에디터 (`runios.core.editor/Editor/IMGUI/`)
- `RuniFields.RegistryId.cs`, `RuniLayoutFields.RegistryId.cs` → `ResourceServiceId`. 목록은 `ResourceManager.services`, predicate는 `Func<IResourceService, bool>`.
- `AssetRefField`의 service 모드는 `CanProvide(targetAssetType)`인 리소스 서비스만 보여준다.
- 에셋 id 드롭다운은 `GetKnownAssetIds`로 채운다. `IAssetRegistry`를 따로 취급하지 않는다. 목록이 비면 직접 입력한다. 서비스 id로 여는 `AssetIdField`에는 타입 인자를 추가하고, 타입을 모르는 단독 `ResourceKey` 필드는 목록 없이 직접 입력한다.
- 라벨 `gui.registry` 대신 새 `gui.resource_service`를 쓰고 언어 파일에 추가한다.

### 8. 문서
- `Runtime/Resource/README.md`, `README-EN.md`, `Documentation~/Resource` 04, 05, 06, 07, 08, 10, 11, README, `Boot` 01과 05, `IO/11`, fmod·nbs·sound 문서의 `AssetRegistryManager`와 코드 인용을 갱신한다. 새 리소스 서비스 작성 예시를 넣는다.
- 공개 API에는 한/영 XML 문서를 쓴다(`csharp-xml-doc-style` 스킬). `TODO.md` 항목을 완료로 표시하고, 리소스 서비스 켜고 끄기와 priority를 정하는 프로젝트 설정을 새 항목으로 추가한다(CRLF 유지).

## 커밋 순서

0. 작업 트리에 있는 사용자의 변경(`isLoading` 제거, `IAssetResolverService` 초안)을 에이전트 변경과 분리해 `Co-Authored-By` 없이 커밋
1. 핸들 기반 클래스 분리
2. 리소스 서비스 계약 정리
3. 레지스트리를 리소스 서비스로 전환하고 `AssetRegistryManager` 삭제
4. `registry` → `service` 이름 변경
5. Unity Resources 서비스 추가
6. 에디터 필드
7. 문서와 TODO

## 검증

`dotnet build`는 쓰지 않는다. 코드 검토 후 Unity 에디터에서 확인한다.

1. 컴파일 오류가 없고, `AssetRegistryManager`와 `ResourceKey.registryId`의 남은 사용처가 없다. `SampleScene`의 `AssetRef`는 같은 모드를 유지하고, `waves`를 지정한 것은 `runios:resources/waves`로 전과 같은 소리를 찾는다.
2. 코드 리로드와 플레이 모드 진입을 반복해도 서비스 id 충돌이나 해제 예외가 없다.
3. 기존 에셋 7종과 번역 문자열이 자동 모드와 정확한 지정 모드에서 전처럼 나온다. 리소스를 다시 로드하면 바뀐 파일만 교체된다.
4. `Texture2D`를 제공하는 시험용 `IResourceService`를 `ServiceRegistry`에 등록하면 core 수정 없이 자동 탐색에 들어가고 priority를 따른다. 높은 priority에서 찾으면 Resources는 로드를 시도하지 않는다. 시험용 리소스 서비스가 `GetKnownAssetIds`로 준 id는 에디터 드롭다운에 나온다.
5. `AssetRef<Shader>`를 `runios:resources/unity-resources`, `runios:effects/mergeoutline`으로 지정해 로드한다. 자동 모드에서도 같은 id로 찾는다. 에디터와 Linux 플레이어 빌드(IL2CPP 포함) 모두에서 확인한다.
6. 없는 id, 맞지 않는 타입, 리소스 서비스가 아닌 서비스의 id를 지정하면 예외 없이 `null`이 나온다.
7. Unity Resources로 받은 에셋은 다시 로드한 뒤에도 같은 대상으로 판정되어 불필요하게 교체되지 않는다. 요청한 타입과 다른 에셋을 주는 시험용 서비스는 오류를 기록하고 `null`이 되며, scope가 새지 않는다.
8. 조회가 몇 프레임 걸리는 시험용 서비스에서, 기다리는 동안 컴포넌트를 끄거나 참조를 바꿔도 옛 결과가 적용되거나 scope가 새지 않는다.
9. 파일 브라우저를 빠르게 스크롤해도 아이콘이 잘못 나오거나 깜빡이지 않는다. 깜빡이면 확장자별 확인 결과를 트리 뷰에 캐시한다.
10. Resources scope를 모두 반납한 뒤에도 같은 에셋을 직접 `Resources.Load`한 쪽이 멀쩡하다.
