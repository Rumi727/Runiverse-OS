using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using RuniOS.CodeAnalysis.Collections.Immutable;
using RuniOS.CodeAnalysis.Diagnostics;
using RuniOS.CodeAnalysis.Generators.TypeRegistries;
using System.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Analyzers;

/// <summary>
/// Explains why a type assignable to the base types of a registry is not registered.<br/>
/// 레지스트리의 기본 타입에 할당할 수 있는 타입이 등록되지 않는 이유를 설명합니다.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AssignableTypeRegistryAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create
        (
            TypeRegistryDiagnostics.assignableRegistrationRequiresDefaultConstructor,
            TypeRegistryDiagnostics.inaccessibleSymbol
        )
        .AddRange(SerializerDiagnostics.descriptors);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static context =>
        {
            ImmutableArray<AssignableTypeRegistryInfo> registries = TypeRegistryManifest.FindRegistries<AssignableTypeRegistryInfo>(context.Compilation, AssignableTypeRegistryInfo.markerName, AssignableTypeRegistryInfo.Create);
            if (!registries.IsEmpty)
                context.RegisterSymbolAction(context => AnalyzeType(context, registries), SymbolKind.NamedType);
        });
    }

    static void AnalyzeType(SymbolAnalysisContext context, ImmutableArray<AssignableTypeRegistryInfo> registries)
    {
        INamedTypeSymbol type = (INamedTypeSymbol)context.Symbol;
        ImmutableEquatableArray<string> typeIds = type.GetAssignableTypeIds();
        bool hasDefaultConstructor = type.HasPublicParameterlessConstructor();

        bool isCandidate = false;
        bool lacksDefaultConstructor = false;
        foreach (AssignableTypeRegistryInfo registry in registries)
        {
            if (!registry.IsAssignable(typeIds))
                continue;

            if (registry.requireDefaultConstructor && !hasDefaultConstructor)
                lacksDefaultConstructor = true;
            else
                isCandidate = true;
        }

        // 추상 타입과 인터페이스는 인스턴스를 만들 대상이 아니므로 생성자가 없어도 알리지 않습니다.
        if (lacksDefaultConstructor && type is { TypeKind: TypeKind.Class, IsAbstract: false })
            context.ReportDiagnostic(TypeRegistryDiagnostics.Create(TypeRegistryDiagnostics.assignableRegistrationRequiresDefaultConstructor, type.GetSourceLocation(), context.Compilation, type));

        if (isCandidate)
            TypeRegistryImplementationType.TryGetSyntax(type, context.Compilation, context.ReportDiagnostic, out _);
    }
}
