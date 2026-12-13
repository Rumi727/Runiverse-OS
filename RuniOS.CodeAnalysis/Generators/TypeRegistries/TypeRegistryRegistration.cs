using RuniOS.CodeAnalysis.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

/// <summary>
/// Stores the registrations generated for one registry.<br/>
/// 레지스트리 하나에 생성할 등록을 저장합니다.
/// </summary>
/// <param name="registrySyntax">
/// The expression that accesses the registry property.<br/>
/// 레지스트리 속성에 접근하는 식입니다.
/// </param>
/// <param name="entryTypeSyntax">
/// The type of the entries passed to the registration method.<br/>
/// 등록 메서드에 넘길 항목의 타입입니다.
/// </param>
/// <param name="entries">
/// The expressions that create the entries.<br/>
/// 항목을 만드는 식입니다.
/// </param>
/// <param name="implementationTypes">
/// The <c>typeof</c> expressions of the implementation types, without duplicates.<br/>
/// 중복을 제거한 구현 타입의 <c>typeof</c> 식입니다.
/// </param>
readonly record struct TypeRegistryRegistration(string registrySyntax, string entryTypeSyntax, ImmutableEquatableArray<string> entries, ImmutableEquatableArray<string> implementationTypes);
