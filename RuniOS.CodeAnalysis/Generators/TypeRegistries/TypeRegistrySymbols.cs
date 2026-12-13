using Microsoft.CodeAnalysis;
using RuniOS.CodeAnalysis.Collections.Immutable;
using System.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

/// <summary>
/// Provides the symbol checks shared by the type registry generators and analyzers.<br/>
/// 타입 레지스트리 생성기와 분석기가 함께 쓰는 심볼 검사를 제공합니다.
/// </summary>
static class TypeRegistrySymbols
{
    public const string nameSpace = "RuniOS.Reflection";
    public const string registrationAttributeName = "TypeRegistrationAttribute";

    /// <summary>
    /// Determines whether the type is the named type of the <c>RuniOS.Reflection</c> namespace.<br/>
    /// 타입이 <c>RuniOS.Reflection</c> 네임스페이스의 지정된 타입인지 확인합니다.
    /// </summary>
    /// <remarks>
    /// Markers are injected into every assembly, so they are compared by name rather than by symbol.<br/>
    /// 마커는 어셈블리마다 따로 주입되므로 심볼이 아니라 이름으로 비교합니다.
    /// </remarks>
    public static bool IsReflectionType(this ITypeSymbol? type, string metadataName) =>
        type is INamedTypeSymbol { ContainingType: null } namedType && namedType.MetadataName == metadataName && namedType.ContainingNamespace.ToDeclarationName() == nameSpace;

    public static bool IsRegistrationAttribute(this INamedTypeSymbol? attributeType)
    {
        for (INamedTypeSymbol? current = attributeType; current != null; current = current.BaseType)
        {
            if (current.IsReflectionType(registrationAttributeName))
                return true;
        }

        return false;
    }

    public static bool HasPublicParameterlessConstructor(this INamedTypeSymbol type)
    {
        foreach (IMethodSymbol constructor in type.InstanceConstructors)
        {
            if (constructor.Parameters.Length == 0 && constructor.DeclaredAccessibility == Accessibility.Public)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Gets an identifier that can be compared instead of the symbol; an unbound generic type is identified by its definition.<br/>
    /// 심볼 대신 비교할 수 있는 식별자를 가져옵니다. 바인딩되지 않은 제네릭 타입은 정의로 식별합니다.
    /// </summary>
    public static string GetTypeId(this ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { IsUnboundGenericType: true })
            type = type.OriginalDefinition;

        // 이름만 같은 다른 어셈블리의 타입과 섞이지 않게 합니다.
        string? id = SymbolEqualityComparer.Default.Equals(type, type.OriginalDefinition)
            ? DocumentationCommentId.CreateDeclarationId(type)
            : DocumentationCommentId.CreateReferenceId(type);
        return $"{type.ContainingAssembly?.Identity.Name}|{id ?? type.ToDisplayString()}";
    }

    /// <summary>
    /// Gets the identifiers of the type, its base types, and its interfaces.<br/>
    /// 타입 자신과 기본 타입, 인터페이스의 식별자를 가져옵니다.
    /// </summary>
    public static ImmutableEquatableArray<string> GetAssignableTypeIds(this INamedTypeSymbol type)
    {
        ImmutableArray<string>.Builder ids = ImmutableArray.CreateBuilder<string>();
        for (INamedTypeSymbol? current = type; current != null; current = current.BaseType)
            Add(current);
        foreach (INamedTypeSymbol interfaceType in type.AllInterfaces)
            Add(interfaceType);

        return ids.ToImmutable();

        void Add(INamedTypeSymbol assignableType)
        {
            ids.Add(assignableType.GetTypeId());

            // typeof(Base<>)로 지정한 기본 타입과도 비교할 수 있게 합니다.
            if (assignableType.IsGenericType && !SymbolEqualityComparer.Default.Equals(assignableType, assignableType.OriginalDefinition))
                ids.Add(assignableType.OriginalDefinition.GetTypeId());
        }
    }

    public static bool ContainsId(this ImmutableEquatableArray<string> ids, string id) => ids.array.Contains(id);

    /// <summary>
    /// Gets the syntax used in <c>typeof</c> for an implementation type; a generic type is written in its open form.<br/>
    /// 구현 타입을 <c>typeof</c>에 쓸 구문을 가져옵니다. 제네릭 타입은 열린 형태로 씁니다.
    /// </summary>
    public static SerializeErrorResults GetImplementationTypeSyntax(this INamedTypeSymbol type, out string syntax) =>
        (type.IsGenericType ? type.ConstructUnboundGenericType() : type).TrySyntaxSerialize(out syntax);

    public static Location GetSourceLocation(this ISymbol symbol)
    {
        foreach (Location location in symbol.Locations)
        {
            if (location.IsInSource)
                return location;
        }

        return Location.None;
    }

    public static Location GetSourceLocation(this AttributeData attribute) => attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? Location.None;
}
