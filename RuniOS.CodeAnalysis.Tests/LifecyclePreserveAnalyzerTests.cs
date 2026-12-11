using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using RuniOS.CodeAnalysis.Analyzers;
using RuniOS.CodeAnalysis.CodeFixes;
using System.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Tests;

public sealed class LifecyclePreserveAnalyzerTests
{
    const string unityStubs = """
    namespace UnityEngine.Scripting
    {
        [System.AttributeUsage(System.AttributeTargets.Assembly)] public class AlwaysLinkAssemblyAttribute : System.Attribute { }
        public class PreserveAttribute : System.Attribute { }
    }

    namespace Unity.Scripting.LifecycleManagement
    {
        public abstract class LifecycleAttributeBase : System.Attribute { }
        public sealed class OnAssemblyLoadedAttribute : LifecycleAttributeBase { }
        public sealed class OnCodeLoadedAttribute : LifecycleAttributeBase { }
    }
    """;

    [Fact]
    public void UnpreservedLifecycleMethodInAlwaysLinkedAssemblyIsReported()
    {
        ImmutableArray<Diagnostic> diagnostics = Analyze(Source(alwaysLink: true, "[OnAssemblyLoaded] static void Loaded() { }"));

        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal("ROS0040", diagnostic.Id);
        Assert.Equal("OnAssemblyLoaded", diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan));
    }

    [Fact]
    public void PreservedLifecycleMethodHasNoDiagnostics()
    {
        Assert.Empty(Analyze(Source(alwaysLink: true, "[OnCodeLoaded, UnityEngine.Scripting.Preserve] static void Loaded() { }")));
    }

    [Fact]
    public void AnyAttributeNamedPreserveIsAccepted()
    {
        Assert.Empty(Analyze(Source(alwaysLink: true, "[OnAssemblyLoaded, Custom.Preserve] static void Loaded() { }") + """

        namespace Custom
        {
            public sealed class PreserveAttribute : System.Attribute { }
        }
        """));
    }

    [Fact]
    public void AssemblyWithoutAlwaysLinkHasNoDiagnostics()
    {
        Assert.Empty(Analyze(Source(alwaysLink: false, "[OnAssemblyLoaded] static void Loaded() { }")));
    }

    [Fact]
    public void CodeFixAddsPreserveAndImport()
    {
        Assert.Equal
        (
            Source(alwaysLink: true, "[Preserve]\n    [OnAssemblyLoaded] static void Loaded() { }", "using UnityEngine.Scripting;\n"),
            Fix(Source(alwaysLink: true, "[OnAssemblyLoaded] static void Loaded() { }"))
        );
    }

    [Fact]
    public void CodeFixKeepsFullyQualifiedStyle()
    {
        Assert.Equal
        (
            Source(alwaysLink: true, "[UnityEngine.Scripting.Preserve]\n    [Unity.Scripting.LifecycleManagement.OnCodeLoaded] static void Loaded() { }"),
            Fix(Source(alwaysLink: true, "[Unity.Scripting.LifecycleManagement.OnCodeLoaded] static void Loaded() { }"))
        );
    }

    [Fact]
    public void CodeFixKeepsCommentsAndDirectivesAbovePreserve()
    {
        Assert.Equal
        (
            Source(alwaysLink: true, "// note\n#if true\n    [UnityEngine.Scripting.Preserve]\n    [Unity.Scripting.LifecycleManagement.OnCodeLoaded] static void Loaded() { }\n#endif"),
            Fix(Source(alwaysLink: true, "// note\n#if true\n    [Unity.Scripting.LifecycleManagement.OnCodeLoaded] static void Loaded() { }\n#endif"))
        );
    }

    static string Source(bool alwaysLink, string member, string extraUsings = "") => $$"""
    using Unity.Scripting.LifecycleManagement;
    {{extraUsings}}

    {{(alwaysLink ? "[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]" : "")}}

    static class Host
    {
        {{member}}
    }

    {{unityStubs}}
    """;

    static ImmutableArray<Diagnostic> Analyze(string source) => TestCompilation.CreateCompilation(source)
        .WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new LifecyclePreserveAnalyzer()))
        .GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();

    static string Fix(string source)
    {
        AdhocWorkspace workspace = new();
        CSharpCompilation compilation = TestCompilation.CreateCompilation(source);
        ProjectInfo projectInfo = ProjectInfo.Create(ProjectId.CreateNewId(), VersionStamp.Default, "Test", "Test", LanguageNames.CSharp)
            .WithCompilationOptions(compilation.Options)
            .WithParseOptions(TestCompilation.ParseOptions)
            .WithMetadataReferences(compilation.References);
        Document document = workspace.AddProject(projectInfo).AddDocument("Test.cs", SourceText.From(source));

        compilation = (CSharpCompilation)document.Project.GetCompilationAsync().GetAwaiter().GetResult()!;
        Diagnostic diagnostic = Assert.Single(compilation
            .WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new LifecyclePreserveAnalyzer()))
            .GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult());

        List<CodeAction> actions = new();
        CodeFixContext context = new(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);
        new LifecyclePreserveCodeFixProvider().RegisterCodeFixesAsync(context).GetAwaiter().GetResult();

        Solution solution = Assert.Single(actions).GetOperationsAsync(CancellationToken.None).GetAwaiter().GetResult()
            .OfType<ApplyChangesOperation>().Single().ChangedSolution;
        return solution.GetDocument(document.Id)!.GetTextAsync().GetAwaiter().GetResult().ToString();
    }
}
