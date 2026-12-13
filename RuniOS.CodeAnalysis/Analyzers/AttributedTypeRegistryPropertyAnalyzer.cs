using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using RuniOS.CodeAnalysis.Generators.TypeRegistries;
using System;

namespace RuniOS.CodeAnalysis.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AttributedTypeRegistryPropertyAnalyzer : TypeRegistryPropertyAnalyzer
{
    protected override string markerName => AttributedTypeRegistryInfo.markerName;

    protected override void Validate(IPropertySymbol property, AttributeData marker, Compilation compilation, Action<Diagnostic> report) => AttributedTypeRegistryInfo.Create(property, marker, compilation, report);
}
