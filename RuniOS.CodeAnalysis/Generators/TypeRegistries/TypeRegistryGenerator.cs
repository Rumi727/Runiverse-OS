using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RuniOS.CodeAnalysis.Collections.Immutable;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

/// <summary>
/// Implements the pipeline shared by the type registry generators; a derived generator defines one registry kind.<br/>
/// 타입 레지스트리 생성기의 공통 파이프라인을 구현합니다. 파생 생성기는 레지스트리 종류 하나를 정의합니다.
/// </summary>
/// <remarks>
/// Values that fail a check are skipped silently here; the analyzers use the same checks to explain the reason.<br/>
/// 여기서는 검사에 실패한 값을 조용히 건너뜁니다. 이유는 같은 검사를 쓰는 분석기가 설명합니다.
/// </remarks>
/// <typeparam name="TRegistry">
/// The model of a registry property.<br/>
/// 레지스트리 속성의 모델입니다.
/// </typeparam>
/// <typeparam name="TCandidate">
/// The model of one possible registration.<br/>
/// 등록 하나가 될 수 있는 후보의 모델입니다.
/// </typeparam>
// 런타임의 TypeRegistry.initializationTypeNames가 생성된 초기화 클래스의 이름을 하드코딩하므로, 파생 생성기를 추가하면 그 배열에도 추가해야 합니다.
public abstract partial class TypeRegistryGenerator<TRegistry, TCandidate> : IIncrementalGenerator
    where TRegistry : struct, ITypeRegistryInfo, IEquatable<TRegistry>
    where TCandidate : struct, ITypeRegistryCandidate, IEquatable<TCandidate>
{
    /// <summary>
    /// Gets the registry kind name used in the generated initialization class name.<br/>
    /// 생성되는 초기화 클래스 이름에 쓸 레지스트리 종류의 이름을 가져옵니다.
    /// </summary>
    protected abstract string name { get; }

    /// <summary>
    /// Gets the name of the marker attribute in the <c>RuniOS.Reflection</c> namespace.<br/>
    /// <c>RuniOS.Reflection</c> 네임스페이스에 있는 마커 특성의 이름을 가져옵니다.
    /// </summary>
    protected abstract string markerName { get; }

    /// <summary>
    /// Gets the source of the marker attribute to inject.<br/>
    /// 주입할 마커 특성의 소스를 가져옵니다.
    /// </summary>
    protected abstract string markerSource { get; }

    /// <summary>
    /// Gets the name of the registry method that accepts the generated entries.<br/>
    /// 생성된 항목을 받는 레지스트리 메서드의 이름을 가져옵니다.
    /// </summary>
    protected abstract string registerMethodName { get; }

    /// <summary>
    /// Reads a registry from its marked property, or returns <see langword="null"/> when the property is invalid.<br/>
    /// 마커가 붙은 속성에서 레지스트리를 읽으며, 속성이 잘못되었으면 <see langword="null"/>을 반환합니다.
    /// </summary>
    protected abstract TRegistry? CreateRegistry(IPropertySymbol property, AttributeData marker, Compilation compilation);

    /// <summary>
    /// Gets the arguments passed to the registry constructor.<br/>
    /// 레지스트리 생성자에 넘길 인수를 가져옵니다.
    /// </summary>
    protected abstract string GetConstructorArguments(TRegistry registry);

    protected abstract IncrementalValuesProvider<TCandidate> CreateCandidates(IncrementalGeneratorInitializationContext context);

    /// <summary>
    /// Determines whether the candidate belongs to the registry.<br/>
    /// 후보가 레지스트리에 속하는지 확인합니다.
    /// </summary>
    protected abstract bool IsMatch(TRegistry registry, TCandidate candidate);

    protected abstract string GetEntryType(TRegistry registry);

    /// <summary>
    /// Gets the expression that creates the entry of the candidate.<br/>
    /// 후보의 항목을 만드는 식을 가져옵니다.
    /// </summary>
    protected abstract string GetEntry(TRegistry registry, TCandidate candidate);

    void IIncrementalGenerator.Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(context =>
        {
            context.AddEmbeddedAttributeDefinition();
            context.AddSource($"{TypeRegistrySymbols.nameSpace}.{markerName}.g.cs", markerSource);
        });

        IncrementalValuesProvider<TRegistry> currentRegistries = context.SyntaxProvider
            .ForAttributeWithMetadataName
            (
                $"{TypeRegistrySymbols.nameSpace}.{markerName}",
                static (node, _) => node is PropertyDeclarationSyntax,
                (context, _) => CreateRegistry((IPropertySymbol)context.TargetSymbol, context.Attributes[0], context.SemanticModel.Compilation)
            )
            .WhereNotNull();

        context.RegisterSourceOutput(currentRegistries, GenerateProperty);

        IncrementalValueProvider<ImmutableEquatableArray<TRegistry>> referencedRegistries = context.CompilationProvider
            .Select((compilation, _) => new ImmutableEquatableArray<TRegistry>
            (
                TypeRegistryManifest.FindReferencedRegistries<TRegistry>(compilation, markerName, (property, marker, compilation, _) => CreateRegistry(property, marker, compilation))
            ));

        IncrementalValueProvider<ImmutableEquatableArray<TypeRegistryRegistration>> registrations = currentRegistries.Collect()
            .Combine(referencedRegistries)
            .Combine(CreateCandidates(context).Collect())
            .Select((x, cancellationToken) => CreateRegistrations(x.Left.Left, x.Left.Right, x.Right, cancellationToken));

        IncrementalValueProvider<bool> canExpandSpan = context.ParseOptionsProvider
            .Select(static (options, _) => options is CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp13 });

        context.RegisterSourceOutput(registrations.Combine(canExpandSpan), (context, x) => GenerateInitialization(context, x.Left, x.Right));
    }

    ImmutableEquatableArray<TypeRegistryRegistration> CreateRegistrations(ImmutableArray<TRegistry> currentRegistries, ImmutableEquatableArray<TRegistry> referencedRegistries, ImmutableArray<TCandidate> candidates, CancellationToken cancellationToken)
    {
        // partial 선언마다 같은 후보가 나오므로 중복을 제거합니다.
        ImmutableArray<TCandidate> distinctCandidates = candidates.Distinct().ToImmutableArray();

        ImmutableArray<TypeRegistryRegistration>.Builder registrations = ImmutableArray.CreateBuilder<TypeRegistryRegistration>();
        foreach (TRegistry registry in currentRegistries.AddRange(referencedRegistries.array))
        {
            cancellationToken.ThrowIfCancellationRequested();

            ImmutableArray<string>.Builder entries = ImmutableArray.CreateBuilder<string>();
            ImmutableArray<string>.Builder implementationTypes = ImmutableArray.CreateBuilder<string>();
            HashSet<string> seenImplementationTypes = [];
            foreach (TCandidate candidate in distinctCandidates)
            {
                if (!IsMatch(registry, candidate))
                    continue;

                entries.Add(GetEntry(registry, candidate));
                if (seenImplementationTypes.Add(candidate.implementationTypeSyntax))
                    implementationTypes.Add($"typeof({candidate.implementationTypeSyntax})");
            }

            if (entries.Count == 0)
                continue;

            registrations.Add(new TypeRegistryRegistration
            (
                $"{registry.property.ownerTypeSyntax}.{registry.property.propertySyntax}",
                GetEntryType(registry),
                entries.ToImmutable(),
                implementationTypes.ToImmutable()
            ));
        }

        return registrations.ToImmutable();
    }
}
