using Microsoft.CodeAnalysis;
using RuniOS.CodeAnalysis.Collections.Immutable;
using RuniOS.CodeAnalysis.Diagnostics;
using System;
using System.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

public readonly record struct AssignableTypeRegistryInfo(TypeRegistryPropertyInfo property, ImmutableEquatableArray<string> baseTypeSyntaxes, ImmutableEquatableArray<string> baseTypeIds, bool requireDefaultConstructor) : ITypeRegistryInfo
{
    public const string registryName = "AssignableTypeRegistry";
    public const string markerName = "GenerateAssignableTypeRegistryAttribute";

    public static AssignableTypeRegistryInfo? Create(IPropertySymbol property, AttributeData marker, Compilation compilation, Action<Diagnostic>? report)
    {
        if (TypeRegistryPropertyInfo.Create(property, registryName, registryName, compilation, report) is not { } info)
            return null;

        // (params Type[]) 또는 (bool, params Type[])
        ImmutableArray<TypedConstant> arguments = marker.ConstructorArguments;
        if (arguments.IsEmpty || arguments[arguments.Length - 1].Kind != TypedConstantKind.Array)
            return null;

        TypedConstant baseTypes = arguments[arguments.Length - 1];
        if (baseTypes.IsNull)
            return ReportNull();

        ImmutableArray<string>.Builder baseTypeSyntaxes = ImmutableArray.CreateBuilder<string>(baseTypes.Values.Length);
        ImmutableArray<string>.Builder baseTypeIds = ImmutableArray.CreateBuilder<string>(baseTypes.Values.Length);
        foreach (TypedConstant value in baseTypes.Values)
        {
            if (value.IsNull)
                return ReportNull();
            if (value.Value is not ITypeSymbol baseType || !TypeRegistryBaseType.TryGetSyntax(property, baseType, compilation, report, out string baseTypeSyntax))
                return null;

            baseTypeSyntaxes.Add(baseTypeSyntax);
            baseTypeIds.Add(baseType.GetTypeId());
        }

        return new AssignableTypeRegistryInfo(info, baseTypeSyntaxes.ToImmutable(), baseTypeIds.ToImmutable(), arguments.Length > 1 && arguments[0].Value is true);

        AssignableTypeRegistryInfo? ReportNull()
        {
            report?.Invoke(TypeRegistryDiagnostics.Create(TypeRegistryDiagnostics.nullBaseType, marker.GetSourceLocation(), compilation, property.Name));
            return null;
        }
    }

    /// <summary>
    /// Determines whether a type is assignable to every base type, without checking its constructor.<br/>
    /// 타입이 모든 기본 타입에 할당될 수 있는지 확인합니다. 생성자는 검사하지 않습니다.
    /// </summary>
    public bool IsAssignable(ImmutableEquatableArray<string> typeIds)
    {
        foreach (string baseTypeId in baseTypeIds)
        {
            if (!typeIds.ContainsId(baseTypeId))
                return false;
        }

        return true;
    }
}
