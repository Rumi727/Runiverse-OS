using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using RuniOS.CodeAnalysis.Collections.Immutable;
using RuniOS.CodeAnalysis.Diagnostics;
using RuniOS.CodeAnalysis.Generators.TypeRegistries;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace RuniOS.CodeAnalysis.Analyzers;

/// <summary>
/// Warns when a type-registration attribute has no generated attributed registry, cannot resolve a non-exact registration, or has mismatched generic constraints.<br/>
/// 생성된 특성 기반 레지스트리가 없거나 정확히 일치하지 않는 등록을 확인할 수 없거나 제네릭 제약 조건이 일치하지 않는 타입 등록 특성을 경고합니다.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypeRegistrationAttributeAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// Gets the diagnostics reported for registrations without a matching registry, with an unresolvable generic target, or with mismatched generic constraints.<br/>
    /// 일치하는 레지스트리가 없거나 확인할 수 없는 제네릭 대상 또는 일치하지 않는 제네릭 제약 조건을 가진 등록에 대해 보고하는 진단 컬렉션을 가져옵니다.
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create
        (
            TypeRegistryDiagnostics.unemittableAttributeArgument,
            TypeRegistryDiagnostics.inaccessibleSymbol,
            TypeRegistryDiagnostics.abstractCandidate,
            TypeRegistryDiagnostics.registrationWithoutRegistry,
            TypeRegistryDiagnostics.registrationRequiresChildren,
            TypeRegistryDiagnostics.genericRegistrationParameterCountMismatch,
            TypeRegistryDiagnostics.genericRegistrationConstraintMismatch,
            TypeRegistryDiagnostics.genericRegistrationSuggestion
        )
        .AddRange(SerializerDiagnostics.descriptors);

    /// <summary>
    /// Registers analysis for types carrying attributes derived from <c>TypeRegistrationAttribute</c>.<br/>
    /// <c>TypeRegistrationAttribute</c>에서 파생된 특성을 가진 타입 분석을 등록합니다.
    /// </summary>
    /// <param name="context">
    /// The analyzer initialization context.<br/>
    /// 분석기 초기화 컨텍스트입니다.
    /// </param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static context =>
        {
            ImmutableArray<AttributedTypeRegistryInfo> registries = TypeRegistryManifest.FindRegistries<AttributedTypeRegistryInfo>(context.Compilation, AttributedTypeRegistryInfo.markerName, AttributedTypeRegistryInfo.Create);
            context.RegisterSymbolAction(context => AnalyzeType(context, registries), SymbolKind.NamedType);
        });
    }

    static void AnalyzeType(SymbolAnalysisContext context, ImmutableArray<AttributedTypeRegistryInfo> registries)
    {
        if (context.Symbol is not INamedTypeSymbol { TypeKind: TypeKind.Class } implementationType)
            return;

        bool canSuggestGenericImplementation = CanSuggestGenericImplementation(implementationType);
        ImmutableEquatableArray<string> typeIds = default;
        string? implementationTypeSyntax = null;
        bool isImplementationTypeChecked = false;

        ImmutableArray<AttributeData> attributes = implementationType.GetAttributes();
        for (int i = 0; i < attributes.Length; i++)
        {
            AttributeData attribute = attributes[i];
            if (attribute.AttributeClass is not { } attributeType || !attributeType.IsRegistrationAttribute())
                continue;

            if (typeIds.isEmpty)
                typeIds = implementationType.GetAssignableTypeIds();

            if (!HasMatchingRegistry(registries, typeIds, attributeType.GetAssignableTypeIds()))
            {
                context.ReportDiagnostic
                (
                    TypeRegistryDiagnostics.Create
                    (
                        TypeRegistryDiagnostics.registrationWithoutRegistry,
                        attribute.GetSourceLocation(),
                        context.Compilation,
                        attributeType.Name,
                        implementationType.Name
                    )
                );
                continue;
            }

            // 생성기가 건너뛰는 이유를 같은 검사로 보고합니다. 구현 타입의 문제는 특성이 여러 개여도 한 번만 보고합니다.
            if (!isImplementationTypeChecked)
            {
                isImplementationTypeChecked = true;
                if (AttributedTypeCandidate.TryGetImplementationTypeSyntax(implementationType, context.Compilation, context.ReportDiagnostic, out string syntax))
                    implementationTypeSyntax = syntax;
            }

            if (implementationTypeSyntax != null)
                AttributedTypeCandidate.Create(implementationType, implementationTypeSyntax, attribute, i, context.Compilation, context.ReportDiagnostic);

            AnalyzeGenericRegistration(context, attribute, attributeType, implementationType, canSuggestGenericImplementation);
        }
    }

    static bool HasMatchingRegistry(ImmutableArray<AttributedTypeRegistryInfo> registries, ImmutableEquatableArray<string> typeIds, ImmutableEquatableArray<string> attributeTypeIds)
    {
        foreach (AttributedTypeRegistryInfo registry in registries)
        {
            if (registry.IsMatch(typeIds, attributeTypeIds))
                return true;
        }

        return false;
    }

    static bool CanSuggestGenericImplementation(INamedTypeSymbol implementationType)
    {
        ImmutableArray<ITypeParameterSymbol> firstTargetParameters = default;
        bool hasTarget = false;

        foreach (AttributeData attribute in implementationType.GetAttributes())
        {
            if (!attribute.AttributeClass.IsRegistrationAttribute())
                continue;
            if (attribute.ConstructorArguments.Length == 0 || attribute.ConstructorArguments[0].Value is not INamedTypeSymbol targetType || !IsOpenGenericType(targetType))
                return false;

            ImmutableArray<ITypeParameterSymbol> targetParameters = GetRuntimeTypeParameters(targetType.OriginalDefinition);
            if (!hasTarget)
            {
                firstTargetParameters = targetParameters;
                hasTarget = true;
                continue;
            }

            if (!AreGenericParameterContractsEquivalent(firstTargetParameters, targetParameters))
                return false;
        }

        return hasTarget;
    }

    static void AnalyzeGenericRegistration
    (
        SymbolAnalysisContext context,
        AttributeData attribute,
        INamedTypeSymbol attributeType,
        INamedTypeSymbol implementationType,
        bool canSuggestGenericImplementation
    )
    {
        if (attribute.ConstructorArguments.Length == 0 || attribute.ConstructorArguments[0].Value is not INamedTypeSymbol targetType)
            return;

        bool isOpenGenericTarget = IsOpenGenericType(targetType);
        bool requiresChildMatching = isOpenGenericTarget || targetType.TypeKind == TypeKind.Interface || (targetType.IsAbstract && !targetType.IsSealed);
        if (!GetUseForChildren(attribute) && requiresChildMatching)
        {
            context.ReportDiagnostic
            (
                TypeRegistryDiagnostics.Create
                (
                    TypeRegistryDiagnostics.registrationRequiresChildren,
                    attribute.GetSourceLocation(),
                    context.Compilation,
                    attributeType.Name,
                    implementationType.Name,
                    targetType
                )
            );

            if (isOpenGenericTarget)
                return;
        }

        if (!isOpenGenericTarget)
        {
            if (targetType.IsGenericType || !implementationType.IsGenericType)
                return;

            ImmutableArray<ITypeParameterSymbol> implementationParameters = GetRuntimeTypeParameters(implementationType);
            if (implementationParameters.Length == 0)
                return;

            context.ReportDiagnostic
            (
                TypeRegistryDiagnostics.Create
                (
                    TypeRegistryDiagnostics.genericRegistrationParameterCountMismatch,
                    attribute.GetSourceLocation(),
                    context.Compilation,
                    attributeType.Name,
                    implementationType.Name,
                    targetType,
                    0,
                    implementationParameters.Length
                )
            );
            return;
        }

        if (!implementationType.IsGenericType)
        {
            if (!canSuggestGenericImplementation)
                return;

            context.ReportDiagnostic
            (
                TypeRegistryDiagnostics.Create
                (
                    TypeRegistryDiagnostics.genericRegistrationSuggestion,
                    attribute.GetSourceLocation(),
                    context.Compilation,
                    attributeType.Name,
                    implementationType.Name,
                    targetType
                )
            );
            return;
        }

        {
            ImmutableArray<ITypeParameterSymbol> targetParameters = GetRuntimeTypeParameters(targetType.OriginalDefinition);
            ImmutableArray<ITypeParameterSymbol> implementationParameters = GetRuntimeTypeParameters(implementationType);
            if (targetParameters.Length != implementationParameters.Length)
            {
                context.ReportDiagnostic
                (
                    TypeRegistryDiagnostics.Create
                    (
                        TypeRegistryDiagnostics.genericRegistrationParameterCountMismatch,
                        attribute.GetSourceLocation(),
                        context.Compilation,
                        attributeType.Name,
                        implementationType.Name,
                        targetType,
                        targetParameters.Length,
                        implementationParameters.Length
                    )
                );
                return;
            }

            if (!HasGenericConstraintMismatch(targetParameters, implementationParameters))
                return;

            context.ReportDiagnostic
            (
                TypeRegistryDiagnostics.Create
                (
                    TypeRegistryDiagnostics.genericRegistrationConstraintMismatch,
                    attribute.GetSourceLocation(),
                    context.Compilation,
                    attributeType.Name,
                    implementationType.Name,
                    targetType
                )
            );
        }
    }

    static bool IsOpenGenericType(INamedTypeSymbol type)
    {
        return type.IsGenericType &&
            (type.IsUnboundGenericType || type.TypeArguments.Any(ContainsTypeParameter));
    }

    static bool ContainsTypeParameter(ITypeSymbol type)
    {
        return type switch
        {
            ITypeParameterSymbol => true,
            INamedTypeSymbol namedType => namedType.TypeArguments.Any(ContainsTypeParameter),
            IArrayTypeSymbol arrayType => ContainsTypeParameter(arrayType.ElementType),
            IPointerTypeSymbol pointerType => ContainsTypeParameter(pointerType.PointedAtType),
            _ => false
        };
    }

    static bool GetUseForChildren(AttributeData attribute)
    {
        foreach (KeyValuePair<string, TypedConstant> namedArgument in attribute.NamedArguments)
        {
            if (namedArgument.Key == "useForChildren" && namedArgument.Value.Value is bool useForChildren)
                return useForChildren;
        }

        if (attribute.AttributeConstructor is not { } constructor)
            return false;

        for (int index = 0; index < attribute.ConstructorArguments.Length && index < constructor.Parameters.Length; index++)
        {
            IParameterSymbol parameter = constructor.Parameters[index];
            if (parameter.Name == "useForChildren" && parameter.Type.SpecialType == SpecialType.System_Boolean && attribute.ConstructorArguments[index].Value is bool useForChildren)
                return useForChildren;
        }

        return false;
    }

    static ImmutableArray<ITypeParameterSymbol> GetRuntimeTypeParameters(INamedTypeSymbol type)
    {
        Stack<INamedTypeSymbol> containingTypes = new();
        for (INamedTypeSymbol? current = type; current != null; current = current.ContainingType)
            containingTypes.Push(current);

        ImmutableArray<ITypeParameterSymbol>.Builder parameters = ImmutableArray.CreateBuilder<ITypeParameterSymbol>();
        while (containingTypes.Count != 0)
            parameters.AddRange(containingTypes.Pop().TypeParameters);

        return parameters.ToImmutable();
    }

    static bool AreGenericParameterContractsEquivalent
    (
        ImmutableArray<ITypeParameterSymbol> firstParameters,
        ImmutableArray<ITypeParameterSymbol> secondParameters
    )
    {
        if (firstParameters.Length != secondParameters.Length)
            return false;

        for (int index = 0; index < firstParameters.Length; index++)
        {
            ITypeParameterSymbol firstParameter = firstParameters[index];
            ITypeParameterSymbol secondParameter = secondParameters[index];
            if
            (
                firstParameter.HasReferenceTypeConstraint != secondParameter.HasReferenceTypeConstraint ||
                firstParameter.ReferenceTypeConstraintNullableAnnotation != secondParameter.ReferenceTypeConstraintNullableAnnotation ||
                firstParameter.HasValueTypeConstraint != secondParameter.HasValueTypeConstraint ||
                firstParameter.HasUnmanagedTypeConstraint != secondParameter.HasUnmanagedTypeConstraint ||
                firstParameter.HasNotNullConstraint != secondParameter.HasNotNullConstraint ||
                firstParameter.HasConstructorConstraint != secondParameter.HasConstructorConstraint ||
                firstParameter.ConstraintTypes.Length != secondParameter.ConstraintTypes.Length ||
                firstParameter.ConstraintNullableAnnotations.Length != secondParameter.ConstraintNullableAnnotations.Length
            )
                return false;

            bool[] matchedConstraints = new bool[secondParameter.ConstraintTypes.Length];
            for (int firstConstraintIndex = 0; firstConstraintIndex < firstParameter.ConstraintTypes.Length; firstConstraintIndex++)
            {
                int matchingConstraintIndex = -1;
                for (int secondConstraintIndex = 0; secondConstraintIndex < secondParameter.ConstraintTypes.Length; secondConstraintIndex++)
                {
                    if
                    (
                        matchedConstraints[secondConstraintIndex] ||
                        firstParameter.ConstraintNullableAnnotations[firstConstraintIndex] != secondParameter.ConstraintNullableAnnotations[secondConstraintIndex] ||
                        !AreEquivalentTypes
                        (
                            firstParameter.ConstraintTypes[firstConstraintIndex],
                            secondParameter.ConstraintTypes[secondConstraintIndex],
                            firstParameters,
                            secondParameters,
                            includeNullability: true
                        )
                    )
                        continue;

                    matchingConstraintIndex = secondConstraintIndex;
                    break;
                }

                if (matchingConstraintIndex < 0)
                    return false;

                matchedConstraints[matchingConstraintIndex] = true;
            }
        }

        return true;
    }

    static bool HasUnsatisfiedGenericConstraints
    (
        ImmutableArray<ITypeParameterSymbol> targetParameters,
        ImmutableArray<ITypeParameterSymbol> implementationParameters
    )
    {
        for (int index = 0; index < implementationParameters.Length; index++)
        {
            ITypeParameterSymbol targetParameter = targetParameters[index];
            ITypeParameterSymbol implementationParameter = implementationParameters[index];

            if (implementationParameter.HasReferenceTypeConstraint && !HasReferenceTypeGuarantee(targetParameter))
                return true;
            if (implementationParameter.HasValueTypeConstraint && !HasValueTypeGuarantee(targetParameter))
                return true;
            if (implementationParameter.HasUnmanagedTypeConstraint && !targetParameter.HasUnmanagedTypeConstraint)
                return true;
            if (implementationParameter.HasConstructorConstraint && !HasConstructorGuarantee(targetParameter))
                return true;

            foreach (ITypeSymbol requiredConstraint in implementationParameter.ConstraintTypes)
            {
                if (!IsConstraintGuaranteed
                    (
                        targetParameter,
                        requiredConstraint,
                        targetParameters,
                        implementationParameters
                    ))
                    return true;
            }
        }

        return false;
    }

    static bool HasGenericConstraintMismatch
    (
        ImmutableArray<ITypeParameterSymbol> targetParameters,
        ImmutableArray<ITypeParameterSymbol> implementationParameters
    )
    {
        return HasUnsatisfiedGenericConstraints(targetParameters, implementationParameters) ||
            HasUnsatisfiedGenericConstraints(implementationParameters, targetParameters);
    }

    static bool HasReferenceTypeGuarantee(ITypeParameterSymbol parameter) => parameter.HasReferenceTypeConstraint || parameter.ConstraintTypes.Any(x => x.TypeKind == TypeKind.Class);

    static bool HasValueTypeGuarantee(ITypeParameterSymbol parameter) => parameter.HasValueTypeConstraint || parameter.HasUnmanagedTypeConstraint;

    static bool HasConstructorGuarantee(ITypeParameterSymbol parameter) => parameter.HasConstructorConstraint || HasValueTypeGuarantee(parameter);

    static bool IsConstraintGuaranteed
    (
        ITypeParameterSymbol targetParameter,
        ITypeSymbol requiredConstraint,
        ImmutableArray<ITypeParameterSymbol> targetParameters,
        ImmutableArray<ITypeParameterSymbol> implementationParameters
    )
    {
        if (requiredConstraint.SpecialType == SpecialType.System_Object)
            return true;
        if (requiredConstraint.SpecialType == SpecialType.System_ValueType && HasValueTypeGuarantee(targetParameter))
            return true;

        foreach (ITypeSymbol targetConstraint in targetParameter.ConstraintTypes)
        {
            if (AreEquivalentTypes(targetConstraint, requiredConstraint, targetParameters, implementationParameters) ||
                IsAssignableConstraint(targetConstraint, requiredConstraint, targetParameters, implementationParameters))
                return true;
        }

        return false;
    }

    static bool IsAssignableConstraint
    (
        ITypeSymbol candidate,
        ITypeSymbol required,
        ImmutableArray<ITypeParameterSymbol> targetParameters,
        ImmutableArray<ITypeParameterSymbol> implementationParameters
    )
    {
        if (AreEquivalentTypes(candidate, required, targetParameters, implementationParameters))
            return true;
        if (candidate is not INamedTypeSymbol namedCandidate)
            return false;

        foreach (INamedTypeSymbol interfaceType in namedCandidate.AllInterfaces)
        {
            if (AreEquivalentTypes(interfaceType, required, targetParameters, implementationParameters))
                return true;
        }

        return namedCandidate.BaseType != null && IsAssignableConstraint
        (
            namedCandidate.BaseType,
            required,
            targetParameters,
            implementationParameters
        );
    }

    static bool AreEquivalentTypes
    (
        ITypeSymbol first,
        ITypeSymbol second,
        ImmutableArray<ITypeParameterSymbol> targetParameters,
        ImmutableArray<ITypeParameterSymbol> implementationParameters,
        bool includeNullability = false
    )
    {
        if (includeNullability && first.NullableAnnotation != second.NullableAnnotation)
            return false;

        if (first is ITypeParameterSymbol || second is ITypeParameterSymbol)
        {
            if (first is not ITypeParameterSymbol targetParameter || second is not ITypeParameterSymbol implementationParameter)
                return false;

            int targetIndex = GetParameterIndex(targetParameter, targetParameters);
            int implementationIndex = GetParameterIndex(implementationParameter, implementationParameters);
            return targetIndex >= 0 && targetIndex == implementationIndex;
        }

        if (SymbolEqualityComparer.Default.Equals(first, second))
            return true;

        if (first is INamedTypeSymbol firstNamed && second is INamedTypeSymbol secondNamed)
        {
            if (!SymbolEqualityComparer.Default.Equals(firstNamed.OriginalDefinition, secondNamed.OriginalDefinition) || firstNamed.TypeArguments.Length != secondNamed.TypeArguments.Length)
                return false;

            for (int index = 0; index < firstNamed.TypeArguments.Length; index++)
            {
                if (!AreEquivalentTypes(firstNamed.TypeArguments[index], secondNamed.TypeArguments[index], targetParameters, implementationParameters, includeNullability))
                    return false;
            }

            return true;
        }

        if (first is IArrayTypeSymbol firstArray && second is IArrayTypeSymbol secondArray)
            return firstArray.Rank == secondArray.Rank && AreEquivalentTypes(firstArray.ElementType, secondArray.ElementType, targetParameters, implementationParameters, includeNullability);

        if (first is IPointerTypeSymbol firstPointer && second is IPointerTypeSymbol secondPointer)
            return AreEquivalentTypes(firstPointer.PointedAtType, secondPointer.PointedAtType, targetParameters, implementationParameters, includeNullability);

        return false;
    }

    static int GetParameterIndex(ITypeParameterSymbol parameter, ImmutableArray<ITypeParameterSymbol> parameters)
    {
        for (int index = 0; index < parameters.Length; index++)
        {
            if (SymbolEqualityComparer.Default.Equals(parameter, parameters[index]))
                return index;
        }

        return -1;
    }
}
