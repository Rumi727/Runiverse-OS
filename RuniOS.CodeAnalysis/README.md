# RuniOS.CodeAnalysis

RuniOS.CodeAnalysis는 RuniOS의 TypeRegistry 등록 코드를 생성하고 Unity 관련 진단을 조정하는 Roslyn 기반 source generator 및 analyzer 프로젝트입니다.

> 주의: 이 프로젝트는 100% AI가 작성했으며, 정상적인 빌드·테스트 및 Unity 통합 검증을 거치지 않았습니다.

이 문서는 RuniOS.CodeAnalysis의 현재 소스 기준으로, Roslyn을 처음 접하는 사람도 RuniOS.CodeAnalysis가 어떤 입력을 받아 어떤 심볼을 만들고 어떤 C# 코드를 생성하는지 따라갈 수 있도록 정리한 문서입니다.

기준일: 2026-12-13

문서에서 말하는 “현재 코드”는 이 저장소의 현재 워킹 트리와 연결된 Runiverse OS 런타임 소스를 뜻합니다. 설계 문서의 의도와 실제 구현이 다른 부분은 별도로 표시합니다.

## 0. 먼저 결론

RuniOS.CodeAnalysis는 런타임 라이브러리가 아닙니다. Unity가 C#을 컴파일할 때 Roslyn이 로드하는 analyzer 어셈블리이며, 그 안에 세 가지 종류의 컴파일 확장이 들어 있습니다.

1. IIncrementalGenerator 기반 source generator
   - 마커 특성이 붙은 레지스트리 property를 찾아 본문과 assembly manifest를 만듭니다.
   - 레지스트리에 들어갈 구현 타입을 찾아 등록·해제 코드를 만듭니다.
   - [OnResourcesReady] 메서드를 마일스톤으로 등록하는 코드를 만듭니다.

2. DiagnosticAnalyzer 기반 analyzer
   - 생성기가 건너뛴 property와 구현 타입에 대해 그 이유를 보고합니다(5절).
   - TypeRegistrationAttribute 계열 특성이 generated registry에 연결되는지 검사합니다.
   - 연결할 registry가 없으면 ROS0019 warning을 보고합니다.
   - open generic, interface, abstract target 등록이 AttributedTypeRegistry.TryResolve에서 파생·구성 대상까지 매칭되지 않거나 target과 implementation의 제약 조건이 일치하지 않는 경우 ROS0020~ROS0022 warning을 보고하고, non-generic 구현에는 ROS0023 suggestion을 보고합니다.

3. DiagnosticSuppressor 기반 analyzer suppressor
   - Unity analyzer가 AssetRef<TAsset> 필드에 보고하는 UAC1001을 의도적으로 억제합니다.

핵심 흐름은 다음과 같습니다.

~~~text
사용자 C# 소스
    |
    |  Roslyn parse
    v
SyntaxTree + SyntaxNode
    |
    |  semantic binding
    v
Compilation + Symbol + SemanticModel
    |
    |  RuniOS.CodeAnalysis generator pipeline
    v
레지스트리 모델 + 후보 모델
    |
    |  matching
    v
TypeRegistryRegistration
    |
    |  source emission
    v
추가된 .g.cs 소스
    |
    |  일반 C# 컴파일에 다시 포함
    v
최종 어셈블리
    |
    |  TypeRegistry의 [OnCodeLoaded]가 생성된 Initialize 호출
    v
레지스트리에 구현 타입 등록
~~~

가장 중요한 경계는 이것입니다.

- generator는 실행 파일을 직접 고치는 것이 아니라 현재 컴파일에 소스 트리를 추가합니다.
- generated source는 원본 .cs 파일로 저장되지 않아도 최종 어셈블리의 일부가 됩니다.
- generator가 만드는 typeof(SomeImplementation)와 new SomeAttribute(...)는 런타임 리플렉션 전체 검색을 대체합니다.
- 다만 이 저장소의 현재 코드는 후보 타입을 “현재 컴파일”에서만 찾고, 참조 어셈블리에서는 generator가 만든 manifest만 읽습니다.

---

## 1. Roslyn부터 이해하기

### 1.1 C# 컴파일러가 하는 일

C# 컴파일러는 대략 다음 순서로 움직입니다.

~~~text
.cs 파일들
  -> 구문 분석(parse)
  -> SyntaxTree 생성
  -> 심볼 바인딩(binding)
  -> Compilation / SemanticModel 생성
  -> analyzer 실행
  -> source generator 실행
  -> generator가 추가한 소스까지 포함해 진단
  -> IL/metadata가 들어 있는 어셈블리 출력
~~~

실제 Roslyn 내부 실행 순서는 세부적으로 더 복잡하지만, 이 프로젝트를 읽을 때는 위 모델로 충분합니다.

### 1.2 SyntaxTree와 SyntaxNode

SyntaxTree는 소스 파일 하나를 C# 문법 구조로 표현한 트리입니다.

예를 들어 다음 코드가 있다고 합시다.

~~~csharp
[GenerateAttributedTypeRegistry]
public static partial MyRegistry registry { get; }
~~~

트리 안에는 대략 다음 노드가 있습니다.

~~~text
AttributeListSyntax
  AttributeSyntax("GenerateAttributedTypeRegistry")
PropertyDeclarationSyntax
  AttributeListSyntax
  PublicKeyword
  StaticKeyword
  PartialKeyword
  TypeSyntax("MyRegistry")
  Identifier("registry")
  AccessorListSyntax
~~~

SyntaxNode는 “소스가 문법상 어떤 모양인가?”를 알려줍니다. 하지만 MyRegistry가 어떤 타입인지, registry가 실제로 어떤 property symbol인지, GenerateAttributedTypeRegistry가 어느 attribute 타입인지까지는 구문 노드만으로 확정할 수 없습니다.

그래서 generator는 syntax와 semantic 정보를 함께 사용합니다.

### 1.3 Symbol

ISymbol 계열은 컴파일러가 바인딩한 선언의 의미적 정체성입니다.

주요 symbol 타입은 다음과 같습니다.

| Roslyn 타입 | 뜻 | 이 프로젝트에서 쓰이는 예 |
|---|---|---|
| IAssemblySymbol | 어셈블리 | 참조 어셈블리의 assembly-level manifest 읽기 |
| INamedTypeSymbol | class, struct, interface, enum 등 명명된 타입 | AttributedTypeRegistry<>, 후보 구현 클래스 |
| IPropertySymbol | property 선언 | 레지스트리 property |
| IFieldSymbol | field 선언 | suppressor의 AssetRef field 검사 |
| IMethodSymbol | method 또는 constructor | attribute constructor, 마일스톤 메서드 |
| ITypeParameterSymbol | generic type parameter | 제네릭 등록의 제약 조건 검사 |
| AttributeData | 적용된 attribute와 인자 값 | 등록 attribute를 generated new Attribute(...)로 재생성 |

같은 compilation 안에서 타입을 비교할 때는 문자열 대신 symbol equality를 사용합니다.

~~~csharp
SymbolEqualityComparer.Default.Equals(left, right)
~~~

List<int>라는 문자열이 같은지가 아니라, 두 symbol이 같은 선언을 가리키는지 판단합니다. 다만 다음 두 경우는 symbol 대신 문자열을 씁니다.

- incremental pipeline에 남기는 모델은 symbol을 들고 있으면 캐시되지 않으므로 타입을 ID 문자열로 저장합니다(3.3절).
- 마커 특성은 어셈블리마다 따로 주입되어 symbol이 서로 다르므로 이름으로 비교합니다.

### 1.4 Compilation

Compilation은 현재 컴파일 전체를 나타냅니다.

여기에는 다음 정보가 포함됩니다.

- 현재 소스 파일의 syntax tree
- 현재 어셈블리의 declared symbol
- 참조된 어셈블리 symbol
- GetTypeByMetadataName(...)으로 찾을 수 있는 타입
- SourceProductionContext가 진단과 generated source를 연결할 기반

이 프로젝트는 런타임 RuniOS DLL을 직접 참조하지 않습니다. 대신 다음과 같은 metadata name 문자열로 계약을 찾습니다.

~~~csharp
"RuniOS.Reflection.AttributedTypeRegistry`1"
"RuniOS.Reflection.TypeRegistrationAttribute"
~~~

여기서 metadata 이름 끝의 backtick-1 표기는 CLR metadata에서 generic parameter가 1개라는 뜻입니다.

~~~text
AttributedTypeRegistry<TAttribute>
                     \____ arity 1
~~~

이 방식의 효과는 다음과 같습니다.

- analyzer 어셈블리가 Unity 런타임 어셈블리를 실행 시점 의존성으로 끌고 오지 않습니다.
- 현재 compilation에 실제로 런타임 타입이 있는지 Roslyn symbol로 확인합니다.
- 같은 generator DLL을 여러 런타임 어셈블리에 적용할 수 있습니다.

### 1.5 SemanticModel

SemanticModel은 특정 syntax tree의 노드를 symbol과 연결해 줍니다.

예를 들어 suppressor는 다음과 같이 field 선언 syntax에서 field symbol을 얻습니다.

~~~csharp
semanticModel.GetDeclaredSymbol(variable, cancellationToken)
~~~

이 결과가 IFieldSymbol이므로 실제 field 타입을 검사할 수 있습니다.

~~~csharp
if (field.Type is not INamedTypeSymbol fieldType)
    continue;
~~~

### 1.6 Diagnostic

Diagnostic은 compiler/analyzer가 사용자에게 보고하는 문제 또는 경고입니다.

DiagnosticDescriptor가 진단의 설명서라면 Diagnostic은 특정 소스 위치와 인자를 채운 실제 보고 항목입니다.

~~~csharp
public static readonly DiagnosticDescriptor invalidRegistryType = new
(
    "ROS0005",
    "Registry property type does not match the marker",
    "The type of registry property '{0}' must be '{1}', but it is '{2}'",
    category,
    DiagnosticSeverity.Error,
    isEnabledByDefault: true
);
~~~

위 descriptor 자체는 템플릿입니다. 실제 사용은 다음과 같습니다.

~~~csharp
diagnostic = TypeRegistryDiagnostics.Create
(
    TypeRegistryDiagnostics.invalidRegistryType,
    location,
    compilation,
    property.Name,
    expectedType,
    property.Type
);
~~~

보고된 진단은 일반 C# 오류/경고처럼 IDE와 Unity Console에 표시됩니다.

### 1.7 Analyzer와 source generator의 차이

#### Analyzer

analyzer는 컴파일 중 코드를 읽고 진단을 보고합니다.

~~~text
입력 코드 읽기
  -> 규칙 검사
  -> Diagnostic 보고
~~~

analyzer가 보통 하는 일:

- 특정 API 사용 금지
- nullable 또는 naming 규칙 검사
- 코드 구조에 대한 경고
- 특정 외부 analyzer 진단 억제

#### Source generator

source generator는 컴파일 중 코드를 읽고 추가 C# 소스를 제공합니다.

~~~text
입력 코드 읽기
  -> 필요한 선언/심볼 수집
  -> C# 텍스트 생성
  -> Compilation에 AddSource
~~~

source generator는 기존 .cs 파일의 내용을 수정하지 않습니다. 다음 두 문장은 다릅니다.

~~~text
원본 파일 편집: 하지 않음
컴파일 입력에 새 소스 추가: 함
~~~

생성기가 SourceWriter로 만든 문자열은 파일 편집 결과가 아니라 Roslyn이 현재 compilation에 추가할 소스입니다.

#### Diagnostic suppressor

suppressor는 이미 다른 analyzer가 보고한 진단을 조건부로 숨깁니다.

~~~text
Unity analyzer가 UAC1001 보고
  -> AssetRefSerializationSuppressor가 진단 위치/field 타입 검사
  -> 조건이 맞으면 ROS0001 suppression 보고
  -> 사용자에게 UAC1001이 보이지 않음
~~~

suppressor는 오류를 고치거나 코드를 생성하지 않습니다. “이 특정 상황에서 기존 진단을 표시하지 않는다”는 역할만 합니다.

### 1.8 IIncrementalGenerator

이 프로젝트의 generator들은 전부 IIncrementalGenerator를 사용합니다.

전통적인 generator가 매번 전체 compilation을 다시 순회하는 방식이라면, incremental generator는 입력과 변환 단계를 그래프로 등록합니다.

~~~text
입력 provider
  -> 변환 provider
  -> 필터 provider
  -> 결합 provider
  -> output callback
~~~

Roslyn은 provider 단계의 결과를 캐시하고 입력이 바뀐 부분을 중심으로 다시 계산할 수 있습니다. 따라서 Initialize에서 실제 검사를 수행하지 않고 “어떤 검사를 어떤 순서로 연결할지”만 등록합니다.

단계의 결과가 이전과 같으면 그 뒤 단계는 다시 실행되지 않습니다. 그러려면 단계 사이에 흐르는 값이 값으로 비교되어야 합니다(6절).

### 1.9 Incremental provider 용어

| 이름 | 뜻 |
|---|---|
| IncrementalValuesProvider<T> | 0개 이상의 값이 흐르는 provider. 후보 클래스가 10개면 값도 10개 |
| IncrementalValueProvider<T> | 값 하나가 흐르는 provider |
| Collect() | 여러 값을 ImmutableArray<T> 하나로 모음 |
| Combine() | 두 provider의 결과를 tuple로 묶음 |
| Select() | 값을 다른 값으로 변환. 결과가 이전과 같으면 다음 단계는 캐시됨 |

---

## 2. 프로젝트 구성

### 2.1 프로젝트 파일

RuniOS.CodeAnalysis.csproj의 핵심은 다음과 같습니다.

~~~xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.CSharp"
                      Version="5.6.0"
                      PrivateAssets="all" />
  </ItemGroup>
</Project>
~~~

각 설정의 의미:

- netstandard2.0: Unity/IDE가 analyzer DLL을 로드할 수 있는 호환성을 넓히기 위한 대상 프레임워크입니다.
- LangVersion latest: generator 구현 자체는 최신 C# 문법을 사용할 수 있습니다.
- Nullable enable: analyzer 프로젝트 소스의 nullable 분석을 켭니다.
- Microsoft.CodeAnalysis.CSharp 5.6.0: C# syntax API와 incremental generator API를 제공합니다.
- PrivateAssets=all: 이 Roslyn package 참조가 analyzer DLL을 소비하는 프로젝트의 일반 의존성으로 전파되지 않게 합니다.

SDK-style .csproj의 기본 규칙 때문에 별도 Compile Include를 쓰지 않아도 프로젝트 아래의 .cs 파일이 컴파일 대상이 됩니다.

### 2.2 빌드 후 Unity 패키지로 복사

csproj 아래의 CopyAnalyzerToUnityPackage target은 build 뒤 DLL, PDB, 한국어 리소스(ko/)를 다음 디렉터리로 복사합니다. Unity가 실제로 쓰는 것은 이 복사본이므로, 생성기나 분석기를 고치면 다시 빌드해야 합니다.

~~~text
Packages/io.github.rumi727.runios.core/Plugins/RuniOS.CodeAnalysis/
~~~

### 2.3 테스트

RuniOS.CodeAnalysis.Tests에서 dotnet test로 실행합니다. 타입 레지스트리 테스트는 생성된 코드를 실제로 컴파일하고 실행해 등록 결과를 확인합니다.

### 2.4 파일 지도

| 경로 | 역할 |
|---|---|
| Generators/TypeRegistries/ | 타입 레지스트리 생성기(3절) |
| Generators/Milestones/MilestoneGenerator.cs | [OnResourcesReady] 메서드 등록 코드 생성 |
| Generators/SourceWriter*.cs | 들여쓰기를 관리하는 소스 writer |
| Generators/PartialTypeDeclaration*.cs | partial 타입 선언을 모델로 만들고 다시 쓰기 |
| Generators/TypeSyntaxSerializer*.cs | 타입 symbol을 C# 타입 구문으로 변환 |
| Generators/AttributeSyntaxSerializer.cs | AttributeData를 new Attribute(...) { ... } 식으로 변환 |
| Generators/GeneratedCodeAccessibility.cs | 생성 코드에서 타입에 접근할 수 있는지 검사 |
| Generators/GeneratorUtils.cs | 네임스페이스 이름, hint name, 식별자 escape |
| Analyzers/ | 분석기와 suppressor(4절, 5절) |
| Diagnostics/ | 진단 descriptor와 영어·한국어 메시지 |

---

## 3. 타입 레지스트리 생성기

무엇을 쓰고 무엇이 생성되는지는 코어 패키지 문서의 [레지스트리 소스 생성기·분석기](../Packages/io.github.rumi727.runios.core/Documentation~/Utility/02-registry-generators.md)에 있습니다. 여기서는 생성기 코드의 구조만 설명합니다.

### 3.1 구성

| 파일 | 역할 |
|---|---|
| TypeRegistryGenerator.cs | 추상 공통 생성기. 마커·manifest 탐색, 매칭 순회, 중복 제거 |
| TypeRegistryGenerator.Property.cs | property 본문과 manifest 출력 |
| TypeRegistryGenerator.Registration.cs | Initialize / Uninitialize 출력 |
| AttributedTypeRegistryGenerator.cs | 특성 기반 레지스트리 |
| AssignableTypeRegistryGenerator.cs | 할당 기반 레지스트리 |
| TypeRegistryManifestAttributeGenerator.cs | 모든 종류가 함께 쓰는 manifest 특성 주입 |
| TypeRegistryManifest.cs | manifest로 레지스트리 property 찾기 |
| *Info.cs, *Candidate.cs, TypeRegistryRegistration.cs | 값으로 비교되는 모델. Info와 Candidate는 검증도 담당 |
| TypeRegistryBaseType.cs, TypeRegistryImplementationType.cs, TypeRegistrySymbols.cs | 공통 symbol 검사 |

공통 생성기는 어떤 종류가 있는지 모릅니다. 파생 생성기가 마커, 생성자 인수, 후보 검색, 매칭 조건, 등록 식을 정합니다.

### 3.2 흐름

~~~text
마커 property            -> CreateRegistry -> property 본문 + manifest
참조 어셈블리 manifest   -> CreateRegistry ┐
마커 property            -> CreateRegistry ┼> IsMatch -> TypeRegistryRegistration -> 초기화 클래스
타입 선언                -> CreateCandidates ┘
~~~

참조 어셈블리는 직접 참조한 것만 봅니다. 생성 코드가 그 property를 불러야 하기 때문입니다.

### 3.3 타입 비교

모델은 symbol 대신 `어셈블리 이름|DocumentationCommentId` 문자열을 가집니다. 후보는 자기 자신, 기본 타입, 인터페이스의 ID를 모두 가지고, 레지스트리의 기본 타입 ID가 그 안에 있으면 맞습니다. 제네릭은 정의 ID와 구성된 타입의 ID를 둘 다 넣어 typeof(Base<>)와 typeof(Base<int>)를 모두 비교합니다.

### 3.4 검증을 분석기와 공유하기

생성기는 진단을 보고하지 않고, 조건에 맞지 않으면 건너뜁니다. 이유는 분석기가 설명합니다. 두 쪽의 조건이 어긋나지 않도록 TypeRegistryPropertyInfo.Create, AttributedTypeCandidate.Create처럼 `Action<Diagnostic>? report`를 받는 메서드를 함께 씁니다. 생성기는 null을, 분석기는 ReportDiagnostic을 넘깁니다.

### 3.5 새 종류 추가하기

1. 런타임에 TypeRegistry 파생 레지스트리를 만듭니다.
2. TypeRegistryGenerator<TRegistry, TCandidate>를 상속한 생성기와, TypeRegistryPropertyAnalyzer를 상속한 분석기를 만듭니다.
3. 런타임의 TypeRegistry.initializationTypeNames에 생성되는 클래스 이름을 추가합니다.
4. TypeRegistryLanguageVersionAnalyzer에 레지스트리 이름을 추가합니다.

## 4. Analyzer와 suppressor: AssetRef 경고를 선택적으로 숨기는 코드

이 repository에는 source generator뿐 아니라 diagnostic suppressor도 있습니다. 파일은 Analyzers/AssetRefSerializationSuppressor.cs입니다.

### 4.1 analyzer가 필요한 이유

Unity analyzer가 다음과 같은 경고를 낸다고 가정합니다.

~~~text
UAC1001: 특정 field type은 Unity serialization을 지원하지 않는다
~~~

RuniOS의 AssetRef<TAsset>는 의도적으로 일반 Unity serialization 규칙과 다른 저장/해석 방식을 사용할 수 있습니다. 모든 UAC1001을 끄면 실제 문제까지 숨겨집니다. 따라서 AssetRef<TAsset> field에 해당하는 경우만 suppression합니다.

### 4.2 클래스 선언

~~~csharp
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AssetRefSerializationSuppressor
    : DiagnosticSuppressor
{
}
~~~

일반 DiagnosticAnalyzer와 이름이 비슷하지만 base type이 DiagnosticSuppressor입니다. compiler 또는 다른 analyzer가 보고한 diagnostic을 보고, 특정 diagnostic에 suppression을 추가하는 역할입니다.

### 4.3 SupportedSuppressions

SuppressorDiagnostics 파일에서 suppression descriptor를 정의합니다.

~~~csharp
public override ImmutableArray<SuppressionDescriptor>
    SupportedSuppressions =>
    ImmutableArray.Create
    (
        SuppressorDiagnostics.descriptor
    );
~~~

descriptor에는 suppression ID와 suppress할 diagnostic ID가 들어갑니다. 현재 suppressor는 ROS0001 descriptor를 통해 UAC1001을 대상으로 합니다.

### 4.4 ReportSuppressions

핵심 흐름은 다음과 같습니다.

~~~csharp
INamedTypeSymbol? assetRefType =
    context.Compilation.GetTypeByMetadataName
    (
        "RuniOS.Resource.AssetRef`1"
    );

if (assetRefType == null)
    return;

foreach (Diagnostic diagnostic in context.ReportedDiagnostics)
{
    if (diagnostic.Id != "UAC1001")
        continue;

    if (!diagnostic.Location.IsInSource)
        continue;

    // source tree와 diagnostic span으로 syntax node를 찾는다.
    // 가장 가까운 FieldDeclarationSyntax를 찾는다.
    // semantic model에서 field symbol을 얻는다.
    // field.Type.OriginalDefinition과 assetRefType을 비교한다.
    // 같으면 context.ReportSuppression(...)을 호출한다.
}
~~~

실제 소스의 metadata lookup은 AssetRef의 generic metadata identity, 즉 arity 1인 definition을 사용합니다. 핵심은 AssetRef의 constructed type이 아니라 generic original definition을 찾는다는 점입니다.

### 4.5 왜 OriginalDefinition을 비교하는가

AssetRef<TAsset>는 generic type이므로 field마다 실제 type argument가 다를 수 있습니다.

~~~csharp
AssetRef<Texture2D> texture;
AssetRef<AudioClip> audio;
~~~

두 field의 constructed type은 다르지만 OriginalDefinition은 같습니다.

~~~text
AssetRef<Texture2D>.OriginalDefinition == AssetRef<>
AssetRef<AudioClip>.OriginalDefinition == AssetRef<>
~~~

따라서 suppressor는 특정 TAsset 종류가 아니라 AssetRef generic family 전체를 대상으로 삼을 수 있습니다.

### 4.6 declaration-level 검사

diagnostic location은 field type 이름이나 variable declarator에 잡힐 수 있습니다. 그래서 suppressor는 location span을 곧바로 “이게 field symbol이다”라고 가정하지 않습니다.

1. SourceTree를 얻습니다.
2. root에서 diagnostic span의 가장 안쪽 node를 찾습니다.
3. FirstAncestorOrSelf<FieldDeclarationSyntax>()로 field declaration을 찾습니다.
4. 그 declaration 안의 모든 variable declarator를 순회합니다.
5. SemanticModel.GetDeclaredSymbol로 실제 IFieldSymbol을 얻습니다.

한 declaration에 여러 field가 있더라도 diagnostic에 해당하는 field type을 semantic symbol로 확인한 뒤 suppression합니다.

### 4.7 generator와 suppressor의 차이

~~~text
source generator
  입력: compilation/source/metadata
  출력: 새 source tree

diagnostic analyzer
  입력: syntax/semantic/operation/compilation
  출력: 진단

diagnostic suppressor
  입력: 다른 diagnostic
  출력: 해당 diagnostic을 숨길 suppression
~~~

AssetRefSerializationSuppressor는 source를 추가하지 않습니다. 또한 모든 AssetRef 관련 compiler warning을 무조건 무시하지 않고, diagnostic ID가 UAC1001인지와 field의 OriginalDefinition이 정확히 AssetRef generic definition인지 모두 확인합니다.

## 5. Diagnostics: 실패를 표현하는 방식

생성기는 컴파일되지 않는 코드를 만들지 않습니다. 조건이 맞지 않으면 그 부분을 건너뛰고, 분석기가 무엇 때문인지와 어떻게 고칠지를 보고합니다. 컴파일러 오류가 함께 나더라도 그것만으로 원인을 알기 어려우면 진단을 둡니다.

| 파일 | 진단 |
| --- | --- |
| SuppressorDiagnostics | ROS0001 |
| TypeRegistryDiagnostics | ROS0003~0005, ROS0008, ROS0012, ROS0014~0024, ROS0041, ROS0042 |
| SerializerDiagnostics | ROS0025~0028 |
| MilestoneDiagnostics | ROS0029~0035 |

전체 목록은 AnalyzerReleases.Unshipped.md에 있습니다. 타입 레지스트리 진단의 뜻은 [코어 문서 2.6절](../Packages/io.github.rumi727.runios.core/Documentation~/Utility/02-registry-generators.md#26-진단-목록)에, 마일스톤 진단의 뜻은 [부팅 문서 3.6절](../Packages/io.github.rumi727.runios.core/Documentation~/Boot/03-milestones.md#36-분석기-규칙)에 있습니다. 삭제한 번호(ROS0002, 0006, 0007, 0009~0011, 0013)는 다시 쓰지 않습니다.

## 6. incremental 캐시를 지키는 규칙

- pipeline에 흐르는 모델은 값으로 비교되어야 합니다. ISymbol, SyntaxNode, Compilation을 넣지 않고, 배열은 ImmutableArray 대신 ImmutableEquatableArray를 씁니다.
- 타입 레지스트리 모델에는 소스 위치를 넣지 않습니다. 위에 줄을 추가하기만 해도 값이 달라지기 때문입니다. 위치가 필요한 진단은 분석기가 보고합니다.
- 이름이 고정된 특성은 ForAttributeWithMetadataName으로 찾습니다. 등록 특성은 다른 패키지도 만들 수 있어 이름을 알 수 없으므로, 특성이 있는 선언을 모두 훑습니다.

TypeRegistryGeneratorTests.UnrelatedEditsReuseEveryOutput이 관련 없는 편집 뒤에 모든 출력이 재사용되는지 확인합니다.

## 7. 문제를 추적할 때의 권장 순서

### 7.1 “property가 generated되지 않는다”

진단을 먼저 봅니다. 건너뛴 이유는 모두 ROS 진단으로 나옵니다. 진단도 없으면 마커 특성이 property에 붙었는지, 분석기 DLL이 패키지에 복사되었는지 확인합니다.

### 7.2 “구현 타입이 registry에 안 들어간다”

1. ROS0014~0016, ROS0019, ROS0024 진단이 있는가
2. 특성 기반이면 등록 특성이 registry의 TAttribute 또는 그 파생인가
3. 구현 타입이 registry의 기본 타입을 상속하는가
4. 조회하는 시점이 TypeRegistry의 [OnCodeLoaded] 이후인가

### 7.3 “다른 assembly의 registry에 등록되지 않는다”

1. 구현 어셈블리가 registry를 선언한 어셈블리를 직접 참조하는가
2. registry 어셈블리에 TypeRegistryManifestAttribute가 들어 있는가
3. 구현 어셈블리에도 이 생성기가 적용되는가

### 7.4 “UAC1001이 왜 어떤 field만 사라지는가”

AssetRef suppressor는 다음 조건을 모두 만족해야 합니다.

~~~text
diagnostic ID == UAC1001
diagnostic location이 source 안에 있음
location에서 field declaration을 찾음
field symbol을 얻음
field type의 OriginalDefinition == RuniOS.Resource.AssetRef<>
~~~

하나라도 다르면 suppression하지 않습니다. 특히 AssetRef가 아닌 Unity field의 UAC1001까지 숨기지 않는 것이 의도입니다.

## 8. Roslyn 용어를 이 project의 코드에 대응시키기

| Roslyn 용어 | 이 project에서의 의미 |
| --- | --- |
| syntax node | ClassDeclarationSyntax, PropertyDeclarationSyntax 같은 source 모양 |
| syntax tree | 한 .cs 파일의 parsing 결과 |
| symbol | class/property/type/attribute의 semantic identity |
| compilation | 현재 project 전체의 source + references + options |
| semantic model | syntax node를 symbol/type으로 해석하는 API |
| AttributeData | attribute 적용 결과의 compile-time metadata view |
| incremental provider | 입력을 단계별 값으로 만들고 변경분을 재사용하는 pipeline node |
| source generator | compilation에 새 source tree를 추가하는 compile-time component |
| analyzer | compilation을 검사하고 diagnostic을 보고하는 component |
| suppressor | 기존 diagnostic에 조건부 suppression을 붙이는 component |
| generated source | AddSource로 compilation에 추가된 가상 .cs 파일 |
| hint name | generated source를 식별하는 논리적 이름 |
| manifest | 다른 assembly의 generated registry를 찾기 위한 metadata index |

가장 중요한 구분은 syntax와 symbol입니다.

~~~text
syntax:  “이 파일에 public class Foo라고 적혀 있다”
symbol:  “Foo는 어떤 namespace/assembly의 어떤 type이며, Base를 상속하고 있다”
~~~

registry 매칭과 accessibility 검사는 syntax만으로는 신뢰할 수 없으므로 symbol이 필요합니다.
