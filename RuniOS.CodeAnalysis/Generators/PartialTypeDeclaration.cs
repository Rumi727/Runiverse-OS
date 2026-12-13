using Microsoft.CodeAnalysis;
using RuniOS.CodeAnalysis.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Generators;

public readonly record struct PartialTypeDeclaration(TypeKind typeKind, bool isRecord, string name, ImmutableEquatableArray<string> typeParameters)
{
    public string name { get => field ?? string.Empty; init; } = name;
}