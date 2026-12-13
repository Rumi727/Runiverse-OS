using Microsoft.CodeAnalysis;
using RuniOS.CodeAnalysis.Collections.Immutable;
using RuniOS.CodeAnalysis.Diagnostics;
using System;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

/// <summary>
/// Stores one registration attribute applied to an implementation type.<br/>
/// 구현 타입에 적용된 등록 특성 하나를 저장합니다.
/// </summary>
/// <param name="attributeIndex">
/// The index of the attribute on the type. It keeps equal attributes applied twice apart from the duplicates that partial declarations produce.<br/>
/// 타입에서 특성이 놓인 순서입니다. 일부러 두 번 붙인 같은 특성을 partial 선언 때문에 생긴 중복과 구분합니다.
/// </param>
public readonly record struct AttributedTypeCandidate(string implementationTypeSyntax, ImmutableEquatableArray<string> typeIds, ImmutableEquatableArray<string> attributeTypeIds, int attributeIndex, string attributeSyntax) : ITypeRegistryCandidate
{
    /// <summary>
    /// Gets the syntax of an implementation type, or reports why the type cannot be registered.<br/>
    /// 구현 타입의 구문을 가져오거나, 타입을 등록할 수 없는 이유를 보고합니다.
    /// </summary>
    public static bool TryGetImplementationTypeSyntax(INamedTypeSymbol type, Compilation compilation, Action<Diagnostic>? report, out string syntax)
    {
        if (type.IsAbstract)
        {
            syntax = string.Empty;
            report?.Invoke(TypeRegistryDiagnostics.Create(TypeRegistryDiagnostics.abstractCandidate, type.GetSourceLocation(), compilation, type));
            return false;
        }

        return TypeRegistryImplementationType.TryGetSyntax(type, compilation, report, out syntax);
    }

    /// <summary>
    /// Creates a candidate, or reports why generated code cannot recreate the attribute.<br/>
    /// 후보를 만들거나, 생성 코드가 특성을 다시 만들 수 없는 이유를 보고합니다.
    /// </summary>
    public static AttributedTypeCandidate? Create(INamedTypeSymbol type, string implementationTypeSyntax, AttributeData attribute, int attributeIndex, Compilation compilation, Action<Diagnostic>? report)
    {
        if (!attribute.TrySyntaxSerialize(compilation, out string attributeSyntax, out AttributeSerializeError error))
        {
            if (report != null && !error.isSourceError)
                report.Invoke(CreateDiagnostic(type, attribute, error, compilation));

            return null;
        }

        return new AttributedTypeCandidate(implementationTypeSyntax, type.GetAssignableTypeIds(), attribute.AttributeClass!.GetAssignableTypeIds(), attributeIndex, attributeSyntax);
    }

    static Diagnostic CreateDiagnostic(INamedTypeSymbol type, AttributeData attribute, AttributeSerializeError error, Compilation compilation)
    {
        Location location = attribute.GetSourceLocation();
        if (error.inaccessibleSymbol != null)
            return TypeRegistryDiagnostics.Create(TypeRegistryDiagnostics.inaccessibleSymbol, location, compilation, error.inaccessibleSymbol, type);

        return TypeRegistryDiagnostics.Create(TypeRegistryDiagnostics.unemittableAttributeArgument, location, compilation, attribute.AttributeClass!, error.argumentName ?? string.Empty, error.unwritableType!);
    }
}
