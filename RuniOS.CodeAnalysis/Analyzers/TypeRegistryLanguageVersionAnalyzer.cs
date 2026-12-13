using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using RuniOS.CodeAnalysis.Diagnostics;
using RuniOS.CodeAnalysis.Generators.TypeRegistries;
using System.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Analyzers;

/// <summary>
/// Warns once per assembly when the generated registrations allocate arrays because the language version is too low.<br/>
/// 언어 버전이 낮아 생성된 등록 코드가 배열을 할당하면 어셈블리마다 한 번 경고합니다.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypeRegistryLanguageVersionAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(TypeRegistryDiagnostics.arrayAllocatingRegistration);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationAction(static context =>
        {
            if (context.Compilation is not CSharpCompilation { LanguageVersion: < LanguageVersion.CSharp13 } compilation)
                return;

            if (HasInitialization(compilation, AttributedTypeRegistryInfo.registryName) || HasInitialization(compilation, AssignableTypeRegistryInfo.registryName))
                context.ReportDiagnostic(TypeRegistryDiagnostics.Create(TypeRegistryDiagnostics.arrayAllocatingRegistration, Location.None, compilation, compilation.AssemblyName ?? string.Empty, compilation.LanguageVersion.ToDisplayString()));
        });
    }

    static bool HasInitialization(CSharpCompilation compilation, string registryName) =>
        compilation.Assembly.GetTypeByMetadataName($"{TypeRegistryInitialization.nameSpace}.{TypeRegistryInitialization.GetTypeName(registryName)}") != null;
}
