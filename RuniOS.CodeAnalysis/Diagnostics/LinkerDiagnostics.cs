using Microsoft.CodeAnalysis;
using System.Resources;

namespace RuniOS.CodeAnalysis.Diagnostics;

static class LinkerDiagnostics
{
    const string category = "RuniOS.Linker";
    static readonly ResourceManager resourceManager = new
    (
        "RuniOS.CodeAnalysis.Diagnostics.LinkerDiagnostics",
        typeof(LinkerDiagnostics).Assembly
    );

    internal static readonly DiagnosticDescriptor lifecycleMethodRequiresPreserve = new
    (
        "ROS0040",
        Text("ROS0040_Title"),
        Text("ROS0040_Message"),
        category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    static LocalizableResourceString Text(string resourceName) => new
    (
        resourceName,
        resourceManager,
        typeof(LinkerDiagnostics)
    );
}
