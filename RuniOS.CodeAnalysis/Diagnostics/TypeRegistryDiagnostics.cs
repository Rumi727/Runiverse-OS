using Microsoft.CodeAnalysis;
using System;
using System.Globalization;
using System.Linq;
using System.Resources;

namespace RuniOS.CodeAnalysis.Diagnostics;

/// <summary>
/// Defines diagnostics reported by the type registry analyzers.<br/>
/// 타입 레지스트리 분석기가 보고하는 진단을 정의합니다.
/// </summary>
static class TypeRegistryDiagnostics
{
    const string category = "RuniOS.TypeRegistry";
    static readonly ResourceManager resourceManager = new
    (
        "RuniOS.CodeAnalysis.Diagnostics.TypeRegistryDiagnostics",
        typeof(TypeRegistryDiagnostics).Assembly
    );
    static readonly SymbolDisplayFormat diagnosticTypeFormat = new
    (
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers | SymbolDisplayMiscellaneousOptions.UseSpecialTypes
    );

    /// <summary>
    /// Describes the diagnostic for a registry property that does not satisfy the required contract.<br/>
    /// 레지스트리 속성이 요구되는 계약을 만족하지 않는 경우의 진단 설명자입니다.
    /// </summary>
    public static readonly DiagnosticDescriptor invalidPropertyContract = new
    (
        "ROS0003",
        Text("ROS0003_Title"),
        Text("ROS0003_Message"),
        category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the diagnostic for an invalid containing type hierarchy.<br/>
    /// 포함 타입 계층이 유효하지 않은 경우의 진단 설명자입니다.
    /// </summary>
    public static readonly DiagnosticDescriptor invalidContainingType = new
    (
        "ROS0004",
        Text("ROS0004_Title"),
        Text("ROS0004_Message"),
        category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the diagnostic for a registry property with an invalid registry type.<br/>
    /// 레지스트리 속성의 레지스트리 타입이 유효하지 않은 경우의 진단 설명자입니다.
    /// </summary>
    public static readonly DiagnosticDescriptor invalidRegistryType = new
    (
        "ROS0005",
        Text("ROS0005_Title"),
        Text("ROS0005_Message"),
        category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the diagnostic for a registry property that already has a hand-written implementation.<br/>
    /// 레지스트리 속성에 직접 쓴 구현이 이미 있는 경우의 진단 설명자입니다.
    /// </summary>
    public static readonly DiagnosticDescriptor generatedMemberConflict = new
    (
        "ROS0008",
        Text("ROS0008_Title"),
        Text("ROS0008_Message"),
        category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the diagnostic for automatic registration owned by a generic containing type.<br/>
    /// 제네릭 포함 타입이 소유한 자동 등록을 설명하는 진단 설명자입니다.
    /// </summary>
    public static readonly DiagnosticDescriptor genericOwnerRegistration = new
    (
        "ROS0012",
        Text("ROS0012_Title"),
        Text("ROS0012_Message"),
        category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the diagnostic for an attribute argument that cannot be emitted as C# source.<br/>
    /// 특성 인수를 C# 소스로 내보낼 수 없는 경우의 진단 설명자입니다.
    /// </summary>
    public static readonly DiagnosticDescriptor unemittableAttributeArgument = new
    (
        "ROS0014",
        Text("ROS0014_Title"),
        Text("ROS0014_Message"),
        category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the diagnostic for a type or member that generated code cannot access.<br/>
    /// 생성된 코드에서 접근할 수 없는 타입 또는 멤버의 진단 설명자입니다.
    /// </summary>
    public static readonly DiagnosticDescriptor inaccessibleSymbol = new
    (
        "ROS0015",
        Text("ROS0015_Title"),
        Text("ROS0015_Message"),
        category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the warning reported when an abstract attributed candidate is skipped.<br/>
    /// 추상 특성 후보를 건너뛸 때 보고하는 경고 설명자입니다.
    /// </summary>
    public static readonly DiagnosticDescriptor abstractCandidate = new
    (
        "ROS0016",
        Text("ROS0016_Title"),
        Text("ROS0016_Message"),
        category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the diagnostic reported when a registry property uses a language version below C# 13.<br/>
    /// C# 13 미만 언어 버전에서 레지스트리 속성을 사용하는 경우의 진단 설명자입니다.
    /// </summary>
    public static readonly DiagnosticDescriptor unsupportedLanguageVersion = new
    (
        "ROS0017",
        Text("ROS0017_Title"),
        Text("ROS0017_Message"),
        category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the warning reported when <c>TypeRegistryManifestAttribute</c> is used directly.<br/>
    /// <c>TypeRegistryManifestAttribute</c>를 직접 사용하는 경우의 경고 설명자입니다.
    /// </summary>
    public static readonly DiagnosticDescriptor manualManifestAttribute = new
    (
        "ROS0018",
        Text("ROS0018_Title"),
        Text("ROS0018_Message"),
        category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the warning reported when a type-registration attribute has no matching generated registry.<br/>
    /// 일치하는 생성 레지스트리가 없는 타입 등록 특성에 대해 보고하는 경고를 설명합니다.
    /// </summary>
    public static readonly DiagnosticDescriptor registrationWithoutRegistry = new
    (
        "ROS0019",
        Text("ROS0019_Title"),
        Text("ROS0019_Message"),
        category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the warning reported when an open generic, interface, or abstract target does not enable child-type matching.<br/>
    /// 열린 제네릭, 인터페이스 또는 추상 대상이 하위 타입 매칭을 활성화하지 않은 경우 보고하는 경고를 설명합니다.
    /// </summary>
    public static readonly DiagnosticDescriptor registrationRequiresChildren = new
    (
        "ROS0020",
        Text("ROS0020_Title"),
        Text("ROS0020_Message"),
        category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the warning reported when generic target and implementation parameter counts differ.<br/>
    /// 제네릭 대상과 구현 타입의 매개 변수 개수가 다른 경우 보고하는 경고를 설명합니다.
    /// </summary>
    public static readonly DiagnosticDescriptor genericRegistrationParameterCountMismatch = new
    (
        "ROS0021",
        Text("ROS0021_Title"),
        Text("ROS0021_Message"),
        category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the warning reported when target and implementation generic constraints differ.<br/>
    /// 대상과 구현 타입의 제네릭 제약 조건이 다른 경우 보고하는 경고를 설명합니다.
    /// </summary>
    public static readonly DiagnosticDescriptor genericRegistrationConstraintMismatch = new
    (
        "ROS0022",
        Text("ROS0022_Title"),
        Text("ROS0022_Message"),
        category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the suggestion reported when a non-generic implementation handles an open generic target.<br/>
    /// 제네릭이 아닌 구현 타입이 열린 제네릭 대상을 처리할 때 보고하는 제안을 설명합니다.
    /// </summary>
    public static readonly DiagnosticDescriptor genericRegistrationSuggestion = new
    (
        "ROS0023",
        Text("ROS0023_Title"),
        Text("ROS0023_Message"),
        category,
        DiagnosticSeverity.Info,
        isEnabledByDefault: true
    );

    public static readonly DiagnosticDescriptor assignableRegistrationRequiresDefaultConstructor = new
    (
        "ROS0024",
        Text("ROS0024_Title"),
        Text("ROS0024_Message"),
        category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the warning reported when the generated registrations allocate arrays because of the language version.<br/>
    /// 언어 버전 때문에 생성된 등록 코드가 배열을 할당하는 경우의 경고 설명자입니다.
    /// </summary>
    public static readonly DiagnosticDescriptor arrayAllocatingRegistration = new
    (
        "ROS0041",
        Text("ROS0041_Title"),
        Text("ROS0041_Message"),
        category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Describes the diagnostic for a <see langword="null"/> base type passed to an assignable registry marker.<br/>
    /// 할당 기반 레지스트리 마커에 <see langword="null"/> 기본 타입을 넘긴 경우의 진단 설명자입니다.
    /// </summary>
    public static readonly DiagnosticDescriptor nullBaseType = new
    (
        "ROS0042",
        Text("ROS0042_Title"),
        Text("ROS0042_Message"),
        category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <summary>
    /// Creates a diagnostic using the specified descriptor, location, and message arguments.<br/>
    /// 지정된 설명자, 위치, 메시지 인수로 진단을 생성합니다.
    /// </summary>
    /// <param name="descriptor">
    /// The descriptor that defines the diagnostic metadata and message format.<br/>
    /// 진단 메타데이터와 메시지 형식을 정의하는 설명자입니다.
    /// </param>
    /// <param name="location">
    /// The source location associated with the diagnostic.<br/>
    /// 진단과 연결할 소스 위치입니다.
    /// </param>
    /// <param name="arguments">
    /// The values used to format the descriptor message.<br/>
    /// 설명자 메시지를 구성하는 데 사용할 값입니다.
    /// </param>
    /// <returns>
    /// A diagnostic created from the supplied values.<br/>
    /// 지정된 값으로 생성한 진단입니다.
    /// </returns>
    public static Diagnostic Create(DiagnosticDescriptor descriptor, Location location, params object[] arguments)
        => CreateCore(descriptor, location, null, arguments);

    internal static Diagnostic Create(DiagnosticDescriptor descriptor, Location location, Compilation compilation, params object[] arguments)
        => CreateCore(descriptor, location, compilation, arguments);

    static Diagnostic CreateCore(DiagnosticDescriptor descriptor, Location location, Compilation? compilation, object[] arguments)
    {
        string[] formatArguments = ConvertArguments(location, compilation, arguments);
        LocalizableResourceString detailedMessage = Text($"{descriptor.Id}_Message", formatArguments);
        DiagnosticDescriptor detailedDescriptor = new
        (
            descriptor.Id,
            detailedMessage,
            detailedMessage,
            descriptor.Category,
            descriptor.DefaultSeverity,
            descriptor.IsEnabledByDefault,
            descriptor.Description,
            descriptor.HelpLinkUri,
            descriptor.CustomTags.ToArray()
        );

        // Rider's error list displays DiagnosticDescriptor.Title, while the editor tooltip displays the formatted message.
        // 보고된 진단의 제목에도 같은 localizable message를 사용하여 오류 목록과 코드 툴팁을 일치시킵니다.
        return Diagnostic.Create(detailedDescriptor, location);
    }

    internal static string FormatTypeName(ITypeSymbol type, Compilation? compilation, Location location)
    {
        if (compilation != null && location.IsInSource && location.SourceTree is { } sourceTree && compilation.ContainsSyntaxTree(sourceTree))
        {
            SemanticModel semanticModel = compilation.GetSemanticModel(sourceTree);
            return type.ToMinimalDisplayString(semanticModel, location.SourceSpan.Start, SymbolDisplayFormat.MinimallyQualifiedFormat);
        }

        return type.ToDisplayString(diagnosticTypeFormat);
    }

    static LocalizableResourceString Text(string resourceName, params string[] formatArguments) => new
    (
        resourceName,
        resourceManager,
        typeof(TypeRegistryDiagnostics),
        formatArguments
    );

    static string[] ConvertArguments(Location location, Compilation? compilation, object[] arguments)
    {
        string[] formatArguments = new string[arguments.Length];
        for (int index = 0; index < arguments.Length; index++)
        {
            formatArguments[index] = arguments[index] is ITypeSymbol type
                ? FormatTypeName(type, compilation, location)
                : Convert.ToString(arguments[index], CultureInfo.InvariantCulture) ?? string.Empty;
        }

        return formatArguments;
    }
}
