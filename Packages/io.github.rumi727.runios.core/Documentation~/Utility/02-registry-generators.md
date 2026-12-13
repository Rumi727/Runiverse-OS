# 2. 레지스트리 소스 생성기·분석기

> [← 목차](README.md) · 이전: [1. 타입 레지스트리](01-type-registry.md) · 다음: [3. 리플렉션 도우미](03-reflection-helpers.md)
>
> 함께 보기: [부팅 3장 마일스톤](../Boot/03-milestones.md)(같은 생성기 프로젝트, 같은 등록 방식)

[1장](01-type-registry.md)의 레지스트리 속성은 `partial` 선언만 있고 본문이 없습니다. 본문과 등록 코드는 [`RuniOS.CodeAnalysis`](../../../../RuniOS.CodeAnalysis/README.md)의 증분 생성기가 만듭니다. 그 결과 **구현 클래스는 특성 하나만 붙이거나 기본 타입을 상속하기만 하면 되고, 어느 어셈블리에 있든 코드가 로드될 때 등록됩니다.** 이 장은 생성기가 무엇을 요구하고 무엇을 만드는지, 어셈블리 경계를 어떻게 넘는지, 어떤 진단을 내는지를 다룹니다.

- [2.1 사용자가 쓰는 것](#21-사용자가-쓰는-것)
- [2.2 레지스트리 속성의 조건](#22-레지스트리-속성의-조건)
- [2.3 생성되는 속성](#23-생성되는-속성)
- [2.4 생성되는 등록 코드](#24-생성되는-등록-코드)
- [2.5 후보 찾기와 어셈블리 경계](#25-후보-찾기와-어셈블리-경계)
- [2.6 진단 목록](#26-진단-목록)

생성기 파일은 [`Generators/TypeRegistries/`](../../../../RuniOS.CodeAnalysis/Generators/TypeRegistries)에 있습니다. 공통 과정은 추상 클래스 [`TypeRegistryGenerator`](../../../../RuniOS.CodeAnalysis/Generators/TypeRegistries/TypeRegistryGenerator.cs)에 있고, [`AttributedTypeRegistryGenerator`](../../../../RuniOS.CodeAnalysis/Generators/TypeRegistries/AttributedTypeRegistryGenerator.cs)와 [`AssignableTypeRegistryGenerator`](../../../../RuniOS.CodeAnalysis/Generators/TypeRegistries/AssignableTypeRegistryGenerator.cs)가 레지스트리 종류별 부분을 채웁니다.

## 2.1 사용자가 쓰는 것

레지스트리를 선언하는 쪽은 표식 특성을 붙인 속성 하나를 씁니다.

```csharp
// 특성 기반: 기본 타입을 생략하면 속성을 선언한 타입이 기본 타입
[GenerateAttributedTypeRegistry]
public static partial AttributedTypeRegistry<TextRendererAttribute> registry { get; }

// 할당 기반: 기본 타입 여러 개, 앞의 bool은 requireDefaultConstructor
[GenerateAssignableTypeRegistry(true, typeof(IControlPanel), typeof(ScriptableObject))]
public static partial AssignableTypeRegistry panelTypes { get; }
```

구현하는 쪽은 특성 기반이면 등록 특성을 붙이고, 할당 기반이면 기본 타입을 상속하기만 합니다.

표식 특성은 런타임 어셈블리에 있지 않습니다. 생성기가 `RegisterPostInitializationOutput`으로 **컴파일마다 `internal` 특성을 직접 넣습니다**(`[Microsoft.CodeAnalysis.Embedded]`).

| 특성 | 생성자 |
| --- | --- |
| `GenerateAttributedTypeRegistryAttribute` | `(Type? baseType = null)` |
| `GenerateAssignableTypeRegistryAttribute` | `(params Type[] baseTypes)`, `(bool requireDefaultConstructor, params Type[] baseTypes)` |
| `TypeRegistryManifestAttribute` | `(Type ownerType, string propertyName)`. 어셈블리 특성이고 생성 코드만 씀([2.5절](#25-후보-찾기와-어셈블리-경계)) |

어셈블리마다 자기 사본을 가지므로, 생성기와 분석기는 이 특성들을 타입 심볼이 아니라 **이름**으로 비교합니다.

## 2.2 레지스트리 속성의 조건

어기면 그 레지스트리는 생성되지 않고 진단이 납니다. 다른 레지스트리는 영향을 받지 않습니다.

| 조건 | 진단 |
| --- | --- |
| C# 13 이상(`partial` 속성) | ROS0017 |
| 직접 쓴 본문이 없음 | ROS0008 |
| `public static partial`, `get` 하나뿐, 인덱서나 `ref` 반환 아님 | ROS0003 |
| 소유 타입이 클래스나 구조체이고, 감싸는 모든 타입까지 `public partial` | ROS0004 |
| 소유 타입과 감싸는 타입이 제네릭이 아님 | ROS0012 |
| 속성 타입이 표식과 맞음 (`AttributedTypeRegistry<T>` 또는 `AssignableTypeRegistry`) | ROS0005 |
| 표식의 기본 타입이 `null`이 아님(할당 기반) | ROS0042 |
| 표식의 기본 타입이 `file` 타입이 아님 | ROS0015 |

검사는 [`TypeRegistryPropertyInfo.Create`](../../../../RuniOS.CodeAnalysis/Generators/TypeRegistries/TypeRegistryPropertyInfo.cs)와 종류별 `Create`에 있고, 생성기와 분석기가 같은 메서드를 부릅니다.

**소유 타입과 속성이 끝까지 `public`이어야 하는 이유**는 등록 코드가 다른 어셈블리에서 이 속성을 부르기 때문입니다([2.5절](#25-후보-찾기와-어셈블리-경계)). **제네릭 소유 타입**이 안 되는 이유는 어느 닫힌 타입의 정적 속성에 넣을지 정할 수 없기 때문입니다.

## 2.3 생성되는 속성

속성 본문은 정적 읽기 전용 필드 하나를 돌려줍니다. 매니페스트 특성([2.5절](#25-후보-찾기와-어셈블리-경계))도 같은 파일에 들어갑니다.

```csharp
// RuniOS.Texts.Builders.RichTexts.RichTextRenderer.registry.TypeRegistry.g.cs (특성과 global:: 일부 생략)
[assembly: TypeRegistryManifest(typeof(RichTextRenderer), "registry")]

partial class RichTextRenderer
{
    static readonly AttributedTypeRegistry<TextRendererAttribute> __registry_TypeRegistry = new(typeof(RichTextRenderer));

    public static partial AttributedTypeRegistry<TextRendererAttribute> registry => __registry_TypeRegistry;
}
```

필드 이름이 기존 멤버와 겹치면 뒤에 `_`를 더 붙입니다. 생성자 인수는 종류마다 다릅니다.

| 종류 | 생성자 인수 |
| --- | --- |
| 특성 기반 | `typeof(기본 타입)` |
| 할당 기반 | `true/false, ImmutableArray.Create<Type>(typeof(…), …)` |

특성 기반에서 기본 타입을 생략하면 속성을 선언한 타입이 기본 타입입니다. 그래서 `RichTextRenderer.registry`에는 `RichTextRenderer`를 상속한 타입만 들어갑니다.

## 2.4 생성되는 등록 코드

등록 코드는 종류마다, 어셈블리마다 파일 하나입니다. 그 어셈블리에서 찾은 모든 구현의 등록을 한 클래스에 모읍니다. 등록할 구현이 없으면 만들지 않습니다.

```csharp
// __RuniAttributedTypeRegistryInitialization.g.cs (global:: 일부 생략)
namespace RuniOS.Reflection.Generated
{
    [CompilerGenerated]
    [RequiredByAssembly]
    [Obsolete]
    internal static class __RuniAttributedTypeRegistryInitialization
    {
        [CompilerGenerated]
        [RequiredByAssembly]
        internal static void Initialize()
        {
            RichTextRenderer.registry.DirectRegisterRange
            (
                new RegistrationEntry<TextRendererAttribute>(typeof(FooRenderer), new TextRendererAttribute(typeof(Foo)) { priority = 1 }),
                new RegistrationEntry<TextRendererAttribute>(typeof(BarRenderer), new TextRendererAttribute(typeof(Bar)))
            );
        }

        [CompilerGenerated]
        [RequiredByAssembly]
        internal static void Uninitialize()
        {
            RichTextRenderer.registry.UnregisterRange
            (
                typeof(FooRenderer),
                typeof(BarRenderer)
            );
        }
    }
}
```

- `[RequiredByAssembly]`는 리플렉션으로만 불리는 이 코드가 빌드에서 제거되지 않게 합니다.
- `[Obsolete]`는 생성기 전용(`[Obsolete]`) 등록 메서드와 `[Obsolete]` 구현 타입을 경고나 오류 없이 쓰기 위한 것입니다.
- 할당 기반은 `RegisterRangeUnchecked(typeof(A), typeof(B), …)`를 부릅니다. 두 등록 메서드 모두 런타임 검사와 리플렉션을 건너뜁니다.
- 제네릭 구현은 `typeof(X<>)`처럼 열린 정의로 넘깁니다. 닫는 일은 런타임 `TryResolve`가 합니다([1.6절](01-type-registry.md#16-tryresolve-대상-타입에서-구현-타입-찾기)).
- 구현 하나에 맞는 특성이 여러 개면 등록 항목도 여러 개이고, 해제는 구현 타입마다 한 번입니다.

**언어 버전.** 레지스트리를 선언하려면 C# 13이 필요하지만, 구현만 있는 어셈블리는 Unity 기본 버전인 C# 9여도 됩니다. C# 13 이상에서는 위 예처럼 인수를 펼쳐 넘기므로 컴파일러가 배열을 할당하지 않습니다. 그보다 낮으면 `new ReadOnlySpan<T>(new T[] { … })`로 넘기고, 어셈블리마다 한 번 ROS0041 경고로 알립니다.

**누가 부르나.** [`TypeRegistry.Lifecycle.cs`](../../Runtime/Reflection/TypeRegistry.Lifecycle.cs)의 `[OnCodeLoaded]` 메서드가 로드된 모든 어셈블리에서 이 클래스를 이름으로 찾아 `Initialize`를 부르고, `[OnCodeUnloading]` 메서드가 `Uninitialize`를 부릅니다. 한 어셈블리에서 예외가 나면 로그를 남기고 다음 어셈블리로 넘어갑니다. 해제가 필요한 이유는 일부 어셈블리만 다시 로드되어도 `OnCodeLoaded`가 전체를 다시 등록하기 때문입니다.

**왜 이름을 하드코딩했나.** 찾을 클래스 이름은 `TypeRegistry.initializationTypeNames` 배열에 고정되어 있습니다. 확장할 수 있게 만든다는 프로젝트 방향과 어긋나는 예외입니다.

- 자동 등록의 종류는 코어와 함께 배포되는 생성기가 정합니다. 외부에서 종류를 추가하려면 생성기 DLL까지 확장해야 하는데, 이는 지원하지 않습니다.
- 그래서 런타임만 열어 두어도 얻는 것이 없습니다. 종류를 추가할 때는 생성기와 이 배열을 함께 고칩니다.
- 외부에서도 `TypeRegistry`를 상속해 새 레지스트리를 만들고 직접 또는 자기 생성기로 등록할 수 있습니다.

**특성 인스턴스 재구성.** 특성 기반 생성기는 구현 타입에 붙은 특성을 `new 특성(생성자 인수) { 이름 = 값, … }` 식으로 다시 씁니다([`AttributeSyntaxSerializer`](../../../../RuniOS.CodeAnalysis/Generators/AttributeSyntaxSerializer.cs)). `null`은 `default(T)!`, 열거형은 `(E)(1)`처럼 숫자 캐스트로 나옵니다. 타입을 C# 구문으로 쓸 수 없는 값이 있으면 ROS0014, 접근할 수 없는 타입이나 생성자가 있으면 ROS0015를 내고 **그 특성의 등록을 뺍니다.** 같은 구현의 다른 특성은 그대로 등록됩니다.

## 2.5 후보 찾기와 어셈블리 경계

```mermaid
flowchart LR
    subgraph A["어셈블리 A (레지스트리 선언)"]
        prop["public static partial<br/>registry 속성"]
        man["[assembly: TypeRegistryManifest(<br/>typeof(Owner), registry)]"]
    end
    subgraph B["어셈블리 B (구현, A를 직접 참조)"]
        impl["[TextRenderer(typeof(Foo))]<br/>class FooRenderer"]
        gen["생성된 초기화 클래스"]
    end
    rt["TypeRegistry의 OnCodeLoaded"]
    prop -->|"A의 생성기가 만듦"| man
    man -->|"B의 생성기가 참조에서 읽음"| gen
    impl -->|"B의 생성기가 매칭"| gen
    rt -->|"Initialize 호출"| gen
    gen -->|"DirectRegisterRange"| prop
```

1. **선언 어셈블리 A**의 생성기는 속성 본문과 함께 매니페스트 특성을 만듭니다. 매니페스트는 어느 속성인지만 가리킵니다.
2. **구현 어셈블리 B**의 생성기는 **직접 참조한** 어셈블리의 매니페스트로 속성을 찾고, 그 속성에 붙은 표식 특성에서 기본 타입 같은 설정을 읽습니다([`TypeRegistryManifest`](../../../../RuniOS.CodeAnalysis/Generators/TypeRegistries/TypeRegistryManifest.cs)). 참조한 어셈블리의 타입을 모두 뒤지지 않아도 됩니다.
3. B의 생성기는 **B의 소스에 있는** 타입만 후보로 봅니다. 특성 기반은 특성이 있는 클래스·레코드, 할당 기반은 모든 타입 선언입니다.
4. 등록 코드는 B에 생기고, A의 공개 속성을 부릅니다. 그래서 각 어셈블리는 **자기 타입만** 등록합니다. 생성기가 실행되지 않는 어셈블리의 타입은 등록되지 않습니다.

**매칭 조건**

| | 특성 기반 | 할당 기반 |
| --- | --- | --- |
| 맞는 후보 | 특성이 `TAttribute`이거나 그 파생이고, 구현 타입이 기본 타입이거나 그 파생 | 기본 타입 **전부**와 같거나 파생 |
| 추상 타입 | 건너뛰고 ROS0016 경고 | 등록 |
| 접근할 수 없는 타입 | ROS0015 | ROS0015 |
| 기본 생성자 | 보지 않음 | `requireDefaultConstructor`면 공개 매개변수 없는 생성자 필요, 없으면 ROS0024 |

한 후보가 여러 레지스트리에 맞으면 모두 등록합니다. 할당 기반이 추상 타입·인터페이스·기본 타입 자신을 거르지 않는 것은 의도입니다([1.7절](01-type-registry.md#17-assignabletyperegistry)). 등록 특성은 부모 클래스에서 물려받지 않습니다. 구현 타입에 직접 붙은 특성만 셉니다.

**접근성**은 "이 어셈블리의 코드에서 쓸 수 있는가"입니다. 등록 코드가 구현 타입과 같은 어셈블리에 생기므로 `internal`과 `protected internal`은 괜찮고, `InternalsVisibleTo`로 열린 다른 어셈블리의 `internal` 타입도 특성 인수에 쓸 수 있습니다. `private`·`protected` 중첩 타입과 `file` 타입은 안 됩니다. `typeof(List<PrivateType>)`처럼 타입 인수에 있어도 마찬가지입니다.

## 2.6 진단 목록

진단은 모두 분석기가 냅니다. 설명자는 [`TypeRegistryDiagnostics`](../../../../RuniOS.CodeAnalysis/Diagnostics/TypeRegistryDiagnostics.cs)에, 한국어 메시지는 `TypeRegistryDiagnostics.ko.resx`에 있습니다.

| ID | 심각도 | 제목 | 언제 |
| --- | --- | --- | --- |
| ROS0003 | Error | 생성된 레지스트리 속성이 잘못됨 | 속성 형태 위반 |
| ROS0004 | Error | 레지스트리 포함 타입이 잘못됨 | 소유·감싸는 타입이 `public partial`이 아님, 또는 소유 타입이 클래스·구조체가 아님 |
| ROS0005 | Error | 레지스트리 속성의 타입이 마커와 맞지 않음 | 표식이 지원하는 레지스트리 타입이 아님 |
| ROS0008 | Error | 레지스트리 속성이 이미 구현되어 있음 | 직접 쓴 본문이 있음 |
| ROS0012 | Error | 제네릭 레지스트리 소유자는 자동 등록을 받을 수 없음 | 소유 타입이 제네릭 |
| ROS0014 | Error | 특성 인수를 생성할 수 없음 | 특성 값을 C#으로 다시 쓸 수 없음 |
| ROS0015 | Error | 생성 코드에서 접근할 수 없음 | 구현 타입, 특성, 생성자, 인수의 타입, 표식의 기본 타입에 접근 불가 |
| ROS0016 | Warning | 추상 등록 후보를 건너뜀 | 특성 기반 후보가 추상 |
| ROS0017 | Error | 타입 레지스트리에는 C# 13 이상이 필요함 | 레지스트리를 선언한 어셈블리의 언어 버전이 13 미만 |
| ROS0018 | Warning | TypeRegistryManifestAttribute는 소스 생성기 전용임 | 매니페스트를 손으로 씀 |
| ROS0019 | Warning | 타입 등록에 일치하는 레지스트리가 없음 | 등록 특성을 붙였지만 맞는 레지스트리가 없음 |
| ROS0020 | Warning | 등록 대상에 하위 타입 매칭이 필요함 | 열린 제네릭·인터페이스·봉인되지 않은 추상 대상에 `useForChildren = false` |
| ROS0021 | Warning | 제네릭 등록 매개 변수 개수가 일치하지 않음 | 대상 제네릭 인수 수 ≠ 구현 제네릭 매개변수 수 |
| ROS0022 | Warning | 제네릭 등록 제약 조건이 호환되지 않음 | 대상 인수가 구현의 제약을 만족하지 못함 |
| ROS0023 | Info | 제네릭 구현 타입 고려 가능 | 열린 제네릭 대상에 제네릭이 아닌 구현 |
| ROS0024 | Warning | 할당 가능한 레지스트리 후보에 기본 생성자가 필요함 | `requireDefaultConstructor` 레지스트리 후보에 공개 기본 생성자가 없음 |
| ROS0041 | Warning | 타입 등록이 배열을 할당함 | 등록 코드가 생긴 어셈블리의 언어 버전이 13 미만 |
| ROS0042 | Error | 레지스트리 기본 타입이 null임 | 할당 기반 표식의 기본 타입에 `null`이 있음 |

표식을 속성이 아닌 곳에 붙이거나 `TAttribute`가 `TypeRegistrationAttribute` 파생이 아닌 경우는 컴파일러 오류가 원인을 그대로 설명하므로 따로 진단이 없습니다.

ROS0021·ROS0022는 런타임 `TryResolve`가 던질 `InvalidOperationException`([1.6절](01-type-registry.md#16-tryresolve-대상-타입에서-구현-타입-찾기))을 컴파일 때 미리 알려 주는 경고입니다.
