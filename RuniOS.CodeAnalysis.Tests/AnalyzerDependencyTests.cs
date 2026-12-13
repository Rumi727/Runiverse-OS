using RuniOS.CodeAnalysis.Generators.Milestones;

namespace RuniOS.CodeAnalysis.Tests;

public sealed class AnalyzerDependencyTests
{
    /// <summary>
    /// Only the analyzer DLL is copied into the Unity package, so it may reference nothing but the assemblies that the compiler itself provides.
    /// </summary>
    [Fact]
    public void AnalyzerReferencesOnlyAssembliesProvidedByTheCompiler()
    {
        string[] provided = ["netstandard", "Microsoft.CodeAnalysis", "Microsoft.CodeAnalysis.CSharp", "System.Collections.Immutable", "System.Reflection.Metadata", "System.Memory"];
        Assert.Empty(typeof(MilestoneGenerator).Assembly.GetReferencedAssemblies().Select(static x => x.Name!).Except(provided));
    }
}
