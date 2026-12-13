using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using RuniOS.CodeAnalysis.Diagnostics;
using RuniOS.CodeAnalysis.Generators.TypeRegistries;
using System;
using System.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Analyzers;

/// <summary>
/// Explains why the generator of a registry kind cannot implement a marked property.<br/>
/// 레지스트리 종류의 생성기가 마커가 붙은 속성을 구현할 수 없는 이유를 설명합니다.
/// </summary>
public abstract class TypeRegistryPropertyAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create
        (
            TypeRegistryDiagnostics.invalidPropertyContract,
            TypeRegistryDiagnostics.invalidContainingType,
            TypeRegistryDiagnostics.invalidRegistryType,
            TypeRegistryDiagnostics.generatedMemberConflict,
            TypeRegistryDiagnostics.genericOwnerRegistration,
            TypeRegistryDiagnostics.inaccessibleSymbol,
            TypeRegistryDiagnostics.unsupportedLanguageVersion,
            TypeRegistryDiagnostics.nullBaseType
        )
        .AddRange(SerializerDiagnostics.descriptors);

    protected abstract string markerName { get; }

    /// <summary>
    /// Runs the check of the generator and reports every reason it rejects the property.<br/>
    /// 생성기와 같은 검사를 실행하고 속성을 거부하는 이유를 보고합니다.
    /// </summary>
    protected abstract void Validate(IPropertySymbol property, AttributeData marker, Compilation compilation, Action<Diagnostic> report);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeProperty, SymbolKind.Property);
    }

    void AnalyzeProperty(SymbolAnalysisContext context)
    {
        IPropertySymbol property = (IPropertySymbol)context.Symbol;

        // partial 속성은 선언부와 구현부가 각각 분석될 수 있으므로 선언부에서만 보고합니다.
        if (property.PartialDefinitionPart != null)
            return;

        foreach (AttributeData attribute in property.GetAttributes())
        {
            if (attribute.AttributeClass.IsReflectionType(markerName))
                Validate(property, attribute, context.Compilation, context.ReportDiagnostic);
        }
    }
}
