using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace RuniOS.CodeAnalysis.Tests;

public sealed class TypeRegistryAnalyzerTests
{
    const string attribute = "public sealed class OwnAttribute : TypeRegistrationAttribute { public OwnAttribute(Type targetType) : base(targetType) { } }\n";

    static Diagnostic AssertSingle(string id, string source, LanguageVersion languageVersion = LanguageVersion.CSharp14)
    {
        TypeRegistryTestHost.Result result = TypeRegistryTestHost.Run(attribute + source, languageVersion);
        Assert.Empty(result.generatedErrors);

        Diagnostic[] diagnostics = result.Analyze();
        Assert.True(diagnostics.Length == 1, TestCompilation.FormatDiagnostics(diagnostics));
        Assert.Equal(id, diagnostics[0].Id);
        return diagnostics[0];
    }

    static string Property(string declaration, string marker = "GenerateAttributedTypeRegistry", string owner = "public partial class Owner") => $$"""
        {{owner}}
        {
            [{{marker}}]
            {{declaration}}
        }
        """;

    const string type = "AttributedTypeRegistry<OwnAttribute>";

    [Theory]
    [InlineData("public static AttributedTypeRegistry<OwnAttribute> registry { get; } = null!;")]
    [InlineData("internal static partial AttributedTypeRegistry<OwnAttribute> registry { get; }")]
    [InlineData("public partial AttributedTypeRegistry<OwnAttribute> registry { get; }")]
    [InlineData("public static partial AttributedTypeRegistry<OwnAttribute> registry { get; set; }")]
    [InlineData("public partial AttributedTypeRegistry<OwnAttribute> this[int index] { get; }")]
    [InlineData("public static partial ref AttributedTypeRegistry<OwnAttribute> registry { get; }")]
    public void InvalidPropertyShape(string declaration) => AssertSingle("ROS0003", Property(declaration));

    [Theory]
    [InlineData("partial class Owner")]
    [InlineData("public class Owner")]
    [InlineData("public partial interface Owner")]
    public void InvalidContainingType(string owner) => AssertSingle("ROS0004", Property($"public static partial {type} registry {{ get; }}", owner: owner));

    [Theory]
    [InlineData("GenerateAttributedTypeRegistry", "AssignableTypeRegistry", "AttributedTypeRegistry<TAttribute>")]
    [InlineData("GenerateAssignableTypeRegistry", type, "AssignableTypeRegistry")]
    [InlineData("GenerateAttributedTypeRegistry", "string", "AttributedTypeRegistry<TAttribute>")]
    public void RegistryTypeDoesNotMatchMarker(string marker, string actual, string expected)
    {
        string message = AssertSingle("ROS0005", Property($"public static partial {actual} registry {{ get; }}", marker)).GetMessage(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains($"'{expected}'", message);
        Assert.Contains($"'{actual}'", message);
    }

    [Fact]
    public void HandWrittenImplementation() => AssertSingle("ROS0008", $$"""
        public partial class Owner
        {
            [GenerateAttributedTypeRegistry]
            public static partial {{type}} registry { get; }
            public static partial {{type}} registry => null!;
        }
        """);

    [Fact]
    public void GeneratedFieldNameAvoidsExistingMembers()
    {
        TypeRegistryTestHost.Result result = TypeRegistryTestHost.Run(attribute + $$"""
            public partial class Owner
            {
                static int __registry_TypeRegistry = 0;
                [GenerateAttributedTypeRegistry]
                public static partial {{type}} registry { get; }
            }
            """);
        Assert.Empty(result.generatedErrors);
        Assert.Empty(result.AnalyzeIds());
        result.Load();
    }

    [Theory]
    [InlineData("public partial class Owner<T>")]
    public void GenericOwner(string owner) => AssertSingle("ROS0012", Property($"public static partial {type} registry {{ get; }}", owner: owner));

    [Fact]
    public void LanguageVersionBelow13() => AssertSingle("ROS0017", Property($"public static partial {type} registry {{ get; }}"), LanguageVersion.CSharp9);

    [Fact]
    public void FileLocalBaseType() => AssertSingle("ROS0015", "file class Local { }\n" + Property($"public static partial {type} registry {{ get; }}", "GenerateAttributedTypeRegistry(typeof(Local))"));

    [Theory]
    [InlineData("GenerateAssignableTypeRegistry(typeof(string), null!)")]
    [InlineData("GenerateAssignableTypeRegistry((Type[])null!)")]
    [InlineData("GenerateAssignableTypeRegistry(true, null!)")]
    public void NullBaseType(string marker) => AssertSingle("ROS0042", Property("public static partial AssignableTypeRegistry registry { get; }", marker));

    [Fact]
    public void ManualManifest()
    {
        TypeRegistryTestHost.Result result = TypeRegistryTestHost.Run("[assembly: TypeRegistryManifest(typeof(int), \"registry\")]");
        Assert.Empty(result.generatedErrors);
        Assert.Equal(["ROS0018"], result.AnalyzeIds());
    }

    [Fact]
    public void InaccessibleSymbolsAreNamed()
    {
        TypeRegistryTestHost.Result result = TypeRegistryTestHost.Run
        ("""
        public class Outer
        {
            private class Target { }
            [Core.Handler(typeof(List<Target>))] internal class Argument : Core.Handler { }
            [Core.Handler(typeof(int)), Core.Handler(typeof(byte))] private class Implementation : Core.Handler { }
            private class Panel : Core.IPanel { }
        }
        [Core.Handler(typeof(int))] file class Local : Core.Handler { }
        """);
        Assert.Empty(result.generatedErrors);

        Diagnostic[] diagnostics = result.Analyze();
        Assert.Equal(["ROS0015", "ROS0015", "ROS0015", "ROS0015"], diagnostics.Select(static x => x.Id));
        foreach (string name in new[] { "Target", "Implementation", "Panel", "Local" })
            Assert.Single(diagnostics, x => x.GetMessage().Contains($"{name}'"));
    }

    [Fact]
    public void AbstractCandidateIsReportedOnce() => AssertSingle("ROS0016", "[Core.Handler(typeof(int)), Core.Handler(typeof(byte))] abstract class A : Core.Handler { }");

    [Fact]
    public void RegistrationWithoutRegistry() => AssertSingle("ROS0019", "[Core.Handler(typeof(int))] class A { }");

    [Fact]
    public void RegistrationRulesStillApply()
    {
        AssertSingle("ROS0020", "[Core.Handler(typeof(IDisposable))] class A : Core.Handler { }");
        AssertSingle("ROS0021", "[Core.Handler(typeof(Dictionary<,>), useForChildren = true)] class A<T> : Core.Handler { }");
        AssertSingle("ROS0022", "class Target<T> where T : struct { }\n[Core.Handler(typeof(Target<>), useForChildren = true)] class A<T> : Core.Handler { }");
        AssertSingle("ROS0023", "[Core.Handler(typeof(List<>), useForChildren = true)] class A : Core.Handler { }");
    }

    [Fact]
    public void MissingDefaultConstructor() => AssertSingle("ROS0024", """
        public interface IA { }
        public static partial class Owner
        {
            [GenerateAssignableTypeRegistry(true, typeof(IA))]
            public static partial AssignableTypeRegistry registry { get; }
        }
        class A : IA { public A(int value) { } }
        abstract class B : IA { protected B(int value) { } }
        """);

    [Theory]
    [InlineData("[GenerateAttributedTypeRegistry] public class A { }", "CS0592")]
    [InlineData("public partial class Owner { [GenerateAttributedTypeRegistry] public static partial AttributedTypeRegistry<Attribute> registry { get; } }", "CS0311")]
    public void CompilerExplainsRemovedDiagnostics(string source, string id)
    {
        TypeRegistryTestHost.Result result = TypeRegistryTestHost.Run(source);
        Assert.Contains(result.compilation.GetDiagnostics(), x => x.Id == id && x.Location.SourceTree!.FilePath == "Fixture.cs");
    }
}
