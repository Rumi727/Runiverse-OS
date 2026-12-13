using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RuniOS.CodeAnalysis.Diagnostics;
using System;
using System.Linq;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

/// <summary>
/// Stores what every registry kind needs to implement and access a registry property.<br/>
/// 레지스트리 종류와 관계없이 레지스트리 속성을 구현하고 접근하는 데 필요한 정보를 저장합니다.
/// </summary>
public readonly record struct TypeRegistryPropertyInfo
(
    string hintName,
    PartialTypeDeclarations ownerDeclarations,
    string ownerTypeSyntax,
    string modifiers,
    string registryTypeSyntax,
    string propertyName,
    string backingFieldName
)
{
    public string propertySyntax => GeneratorUtils.EscapeIdentifier(propertyName);

    /// <summary>
    /// Validates a marked property and reads its information. The generators and analyzers share this check.<br/>
    /// 마커가 붙은 속성을 검증하고 정보를 읽습니다. 생성기와 분석기가 같은 검사를 사용합니다.
    /// </summary>
    /// <param name="property">
    /// The marked property of this compilation or of a referenced assembly.<br/>
    /// 현재 컴파일 또는 참조 어셈블리에 있는, 마커가 붙은 속성입니다.
    /// </param>
    /// <param name="registryMetadataName">
    /// The metadata name of the registry type that the marker supports.<br/>
    /// 마커가 지원하는 레지스트리 타입의 메타데이터 이름입니다.
    /// </param>
    /// <param name="registryDisplayName">
    /// The registry type name shown to the user.<br/>
    /// 사용자에게 보여 줄 레지스트리 타입 이름입니다.
    /// </param>
    /// <param name="report">
    /// Receives the reason when the property is rejected.<br/>
    /// 속성을 거부하면 이유를 받습니다.
    /// </param>
    public static TypeRegistryPropertyInfo? Create(IPropertySymbol property, string registryMetadataName, string registryDisplayName, Compilation compilation, Action<Diagnostic>? report)
    {
        property = property.PartialDefinitionPart ?? property;
        INamedTypeSymbol ownerType = property.ContainingType;

        string modifiers = string.Empty;
        if (!property.DeclaringSyntaxReferences.IsEmpty)
        {
            if (!ValidateSource(property, compilation, report, out PropertyDeclarationSyntax? declaration))
                return null;

            // partial 선언끼리는 한정자가 같아야 하므로 사용자가 쓴 그대로 옮깁니다.
            modifiers = string.Join(" ", declaration!.Modifiers.Select(static x => x.Text));
        }

        if (!property.Type.OriginalDefinition.IsReflectionType(registryMetadataName))
        {
            Report(TypeRegistryDiagnostics.invalidRegistryType, property.Name, registryDisplayName, property.Type);
            return null;
        }

        SerializeErrorResults errors = property.Type.TrySyntaxSerialize(out string registryTypeSyntax);
        errors |= ownerType.TrySyntaxSerialize(out string ownerTypeSyntax);
        if (!errors.isSuccess)
        {
            if (report != null)
            {
                for (int i = 0; i < errors.count; i++)
                    report.Invoke(SerializerDiagnostics.Create(errors[i], property.GetSourceLocation()));
            }

            return null;
        }

        string backingFieldName = $"__{property.Name}_TypeRegistry";
        while (!ownerType.GetMembers(backingFieldName).IsEmpty)
            backingFieldName += "_";

        return new TypeRegistryPropertyInfo
        (
            ownerType.GetHintName($"{property.Name}.TypeRegistry"),
            ownerType.ToPartialTypeDeclarations(),
            ownerTypeSyntax,
            modifiers,
            registryTypeSyntax,
            property.Name,
            backingFieldName
        );

        void Report(DiagnosticDescriptor descriptor, params object[] arguments) => report?.Invoke(TypeRegistryDiagnostics.Create(descriptor, property.GetSourceLocation(), compilation, arguments));
    }

    static bool ValidateSource(IPropertySymbol property, Compilation compilation, Action<Diagnostic>? report, out PropertyDeclarationSyntax? declaration)
    {
        INamedTypeSymbol ownerType = property.ContainingType;
        declaration = property.DeclaringSyntaxReferences[0].GetSyntax() as PropertyDeclarationSyntax;

        if (((CSharpCompilation)compilation).LanguageVersion < LanguageVersion.CSharp13)
            return Fail(TypeRegistryDiagnostics.unsupportedLanguageVersion);

        // 분석기가 보는 컴파일에는 생성된 구현도 들어 있으므로 사용자가 쓴 구현만 걸러 냅니다.
        if (property.PartialImplementationPart is { } implementation && !IsCompilerGenerated(implementation))
            return Fail(TypeRegistryDiagnostics.generatedMemberConflict, ownerType);

        if
        (
            declaration == null ||
            !property.IsPartialDefinition ||
            !property.IsStatic ||
            property.DeclaredAccessibility != Accessibility.Public ||
            property.RefKind != RefKind.None ||
            property.GetMethod is not { DeclaredAccessibility: Accessibility.Public } ||
            property.SetMethod != null
        )
            return Fail(TypeRegistryDiagnostics.invalidPropertyContract);

        if (ownerType.TypeKind is not (TypeKind.Class or TypeKind.Struct))
            return Fail(TypeRegistryDiagnostics.invalidContainingType);

        for (INamedTypeSymbol? current = ownerType; current != null; current = current.ContainingType)
        {
            // 다른 어셈블리의 생성 코드도 이 속성에 등록하므로 모두 public이어야 합니다.
            if (current.DeclaredAccessibility != Accessibility.Public || !IsPartial(current))
                return Fail(TypeRegistryDiagnostics.invalidContainingType);
        }

        if (ownerType.IsGenericType)
            return Fail(TypeRegistryDiagnostics.genericOwnerRegistration);

        return true;

        bool Fail(DiagnosticDescriptor descriptor, params object[] arguments)
        {
            report?.Invoke(TypeRegistryDiagnostics.Create(descriptor, property.GetSourceLocation(), compilation, [property.Name, ..arguments]));
            return false;
        }
    }

    static bool IsCompilerGenerated(IPropertySymbol property)
    {
        foreach (AttributeData attribute in property.GetAttributes())
        {
            if (attribute.AttributeClass is { Name: "CompilerGeneratedAttribute" } attributeType && attributeType.ContainingNamespace.ToDeclarationName() == "System.Runtime.CompilerServices")
                return true;
        }

        return false;
    }

    static bool IsPartial(INamedTypeSymbol type)
    {
        foreach (SyntaxReference reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not TypeDeclarationSyntax declaration || !declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
                return false;
        }

        return true;
    }
}
