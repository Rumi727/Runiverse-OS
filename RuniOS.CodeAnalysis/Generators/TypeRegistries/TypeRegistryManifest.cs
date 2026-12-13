using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

delegate TRegistry? TypeRegistryFactory<TRegistry>(IPropertySymbol property, AttributeData marker, Compilation compilation, Action<Diagnostic>? report) where TRegistry : struct;

/// <summary>
/// Finds registry properties through the manifest attributes that the generators emit.<br/>
/// 생성기가 만든 매니페스트 특성으로 레지스트리 속성을 찾습니다.
/// </summary>
static class TypeRegistryManifest
{
    public const string attributeName = "TypeRegistryManifestAttribute";

    /// <summary>
    /// Finds the registries of a kind in the directly referenced assemblies.<br/>
    /// 직접 참조하는 어셈블리에서 지정된 종류의 레지스트리를 찾습니다.
    /// </summary>
    public static ImmutableArray<TRegistry> FindReferencedRegistries<TRegistry>(Compilation compilation, string markerName, TypeRegistryFactory<TRegistry> factory) where TRegistry : struct
    {
        ImmutableArray<TRegistry>.Builder registries = ImmutableArray.CreateBuilder<TRegistry>();
        foreach (IAssemblySymbol assembly in compilation.SourceModule.ReferencedAssemblySymbols)
            AddRegistries(registries, assembly, compilation, markerName, factory);

        return registries.ToImmutable();
    }

    /// <summary>
    /// Finds the registries of a kind in this compilation and its directly referenced assemblies. The compilation must contain the generated sources.<br/>
    /// 현재 컴파일과 직접 참조하는 어셈블리에서 지정된 종류의 레지스트리를 찾습니다. 컴파일에 생성된 소스가 들어 있어야 합니다.
    /// </summary>
    public static ImmutableArray<TRegistry> FindRegistries<TRegistry>(Compilation compilation, string markerName, TypeRegistryFactory<TRegistry> factory) where TRegistry : struct
    {
        ImmutableArray<TRegistry>.Builder registries = ImmutableArray.CreateBuilder<TRegistry>();
        AddRegistries(registries, compilation.Assembly, compilation, markerName, factory);

        registries.AddRange(FindReferencedRegistries(compilation, markerName, factory));
        return registries.ToImmutable();
    }

    static void AddRegistries<TRegistry>(ImmutableArray<TRegistry>.Builder registries, IAssemblySymbol assembly, Compilation compilation, string markerName, TypeRegistryFactory<TRegistry> factory) where TRegistry : struct
    {
        // 참조 어셈블리 대부분은 생성기를 쓰지 않으므로 특성을 모두 해석하기 전에 거릅니다.
        if (assembly.GetTypeByMetadataName($"{TypeRegistrySymbols.nameSpace}.{attributeName}") == null)
            return;

        foreach (IPropertySymbol property in FindProperties(assembly))
        {
            AttributeData? marker = property.GetAttributes().FirstOrDefault(x => x.AttributeClass.IsReflectionType(markerName));
            if (marker != null && factory.Invoke(property, marker, compilation, null) is { } registry)
                registries.Add(registry);
        }
    }

    static IEnumerable<IPropertySymbol> FindProperties(IAssemblySymbol assembly)
    {
        foreach (AttributeData attribute in assembly.GetAttributes())
        {
            if (!attribute.AttributeClass.IsReflectionType(attributeName) || attribute.ConstructorArguments.Length < 2)
                continue;
            if (attribute.ConstructorArguments[0].Value is not INamedTypeSymbol ownerType || attribute.ConstructorArguments[1].Value is not string propertyName)
                continue;

            if (ownerType.GetMembers(propertyName).OfType<IPropertySymbol>().FirstOrDefault() is { } property)
                yield return property;
        }
    }
}
