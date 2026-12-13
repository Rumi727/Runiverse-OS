using RuniOS.CodeAnalysis.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Generators;

public readonly record struct PartialTypeDeclarations(string? nameSpace, ImmutableEquatableArray<PartialTypeDeclaration> declarations);