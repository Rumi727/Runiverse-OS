using Microsoft.CodeAnalysis;
using RuniOS.CodeAnalysis.Collections.Immutable;
using RuniOS.CodeAnalysis.Diagnostics;
using System;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

public readonly record struct AttributedTypeRegistryInfo(TypeRegistryPropertyInfo property, string baseTypeSyntax, string baseTypeId, string attributeTypeSyntax, string attributeTypeId) : ITypeRegistryInfo
{
    public const string registryName = "AttributedTypeRegistry";
    public const string markerName = "GenerateAttributedTypeRegistryAttribute";

    public static AttributedTypeRegistryInfo? Create(IPropertySymbol property, AttributeData marker, Compilation compilation, Action<Diagnostic>? report)
    {
        if (TypeRegistryPropertyInfo.Create(property, $"{registryName}`1", $"{registryName}<TAttribute>", compilation, report) is not { } info)
            return null;

        // 기본 타입을 생략하면 속성을 선언한 타입이 기본 타입입니다.
        ITypeSymbol baseType = marker.ConstructorArguments.Length != 0 && marker.ConstructorArguments[0].Value is ITypeSymbol markerType ? markerType : property.ContainingType;
        ITypeSymbol attributeType = ((INamedTypeSymbol)property.Type).TypeArguments[0];

        if (!TypeRegistryBaseType.TryGetSyntax(property, baseType, compilation, report, out string baseTypeSyntax))
            return null;

        // 속성 타입을 쓸 수 있었으므로 그 타입 인수도 쓸 수 있습니다.
        attributeType.TrySyntaxSerialize(out string attributeTypeSyntax);
        return new AttributedTypeRegistryInfo(info, baseTypeSyntax, baseType.GetTypeId(), attributeTypeSyntax, attributeType.GetTypeId());
    }

    public bool IsMatch(ImmutableEquatableArray<string> typeIds, ImmutableEquatableArray<string> attributeTypeIds) => attributeTypeIds.ContainsId(attributeTypeId) && typeIds.ContainsId(baseTypeId);
}
