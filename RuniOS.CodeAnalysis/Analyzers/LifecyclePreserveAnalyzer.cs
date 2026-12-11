using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using RuniOS.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Analyzers;

/// <summary>
/// Reports lifecycle methods that are not preserved in an assembly marked with <c>[AlwaysLinkAssembly]</c>.<br/>
/// <c>[AlwaysLinkAssembly]</c>가 붙은 어셈블리에서 보존되지 않은 생명주기 메서드를 보고합니다.
/// </summary>
/// <remarks>
/// <c>[AlwaysLinkAssembly]</c> only makes UnityLinker process the assembly.
/// The generated lifecycle registration is kept only while something else keeps the assembly, so an assembly whose only entry points are lifecycle methods is stripped unless they are preserved.<br/>
/// <c>[AlwaysLinkAssembly]</c>는 UnityLinker가 어셈블리를 처리하게만 합니다.
/// 생성된 생명주기 등록 코드는 다른 무언가가 어셈블리를 남길 때만 함께 남으므로, 진입점이 생명주기 메서드뿐인 어셈블리는 그 메서드를 보존하지 않으면 제거됩니다.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LifecyclePreserveAnalyzer : DiagnosticAnalyzer
{
    const string alwaysLinkAssemblyAttributeMetadataName = "UnityEngine.Scripting.AlwaysLinkAssemblyAttribute";
    const string lifecycleAttributeBaseMetadataName = "Unity.Scripting.LifecycleManagement.LifecycleAttributeBase";
    // UnityLinker는 네임스페이스와 상관없이 이 이름의 특성을 보존 표시로 인식함
    const string preserveAttributeName = "PreserveAttribute";

    /// <summary>
    /// Gets the diagnostics that this analyzer can report.<br/>
    /// 이 분석기가 보고할 수 있는 진단을 가져옵니다.
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(LinkerDiagnostics.lifecycleMethodRequiresPreserve);

    /// <summary>
    /// Registers the analysis actions.<br/>
    /// 분석 동작을 등록합니다.
    /// </summary>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static context =>
        {
            Compilation compilation = context.Compilation;
            if (compilation.GetTypeByMetadataName(alwaysLinkAssemblyAttributeMetadataName) is not { } alwaysLinkAssemblyAttribute
                || compilation.GetTypeByMetadataName(lifecycleAttributeBaseMetadataName) is not { } lifecycleAttributeBase
                || !HasAttribute(compilation.Assembly, alwaysLinkAssemblyAttribute))
                return;

            context.RegisterSymbolAction(symbolContext => AnalyzeMethod(symbolContext, lifecycleAttributeBase), SymbolKind.Method);
        });
    }

    static void AnalyzeMethod(SymbolAnalysisContext context, INamedTypeSymbol lifecycleAttributeBase)
    {
        AttributeData? lifecycleAttribute = null;
        foreach (AttributeData attribute in context.Symbol.GetAttributes())
        {
            if (attribute.AttributeClass is not { } attributeClass)
                continue;

            if (attributeClass.Name == preserveAttributeName)
                return;

            if (lifecycleAttribute == null && InheritsFrom(attributeClass, lifecycleAttributeBase))
                lifecycleAttribute = attribute;
        }

        if (lifecycleAttribute == null)
            return;

        Location location = lifecycleAttribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? context.Symbol.Locations[0];
        context.ReportDiagnostic(Diagnostic.Create(LinkerDiagnostics.lifecycleMethodRequiresPreserve, location, context.Symbol.Name));
    }

    static bool HasAttribute(ISymbol symbol, INamedTypeSymbol attributeType)
    {
        foreach (AttributeData attribute in symbol.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeType))
                return true;
        }

        return false;
    }

    static bool InheritsFrom(INamedTypeSymbol type, INamedTypeSymbol baseType)
    {
        for (INamedTypeSymbol? current = type.BaseType; current != null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType))
                return true;
        }

        return false;
    }
}
