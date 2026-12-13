using Microsoft.CodeAnalysis;
using RuniOS.CodeAnalysis.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

public readonly record struct AssignableTypeCandidate(string implementationTypeSyntax, ImmutableEquatableArray<string> typeIds, bool hasDefaultConstructor) : ITypeRegistryCandidate
{
    public static AssignableTypeCandidate? Create(INamedTypeSymbol type, Compilation compilation) => TypeRegistryImplementationType.TryGetSyntax(type, compilation, null, out string implementationTypeSyntax)
        ? new AssignableTypeCandidate(implementationTypeSyntax, type.GetAssignableTypeIds(), type.HasPublicParameterlessConstructor())
        : null;
}
