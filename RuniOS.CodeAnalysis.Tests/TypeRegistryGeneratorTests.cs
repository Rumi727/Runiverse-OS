using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace RuniOS.CodeAnalysis.Tests;

public sealed class TypeRegistryGeneratorTests
{
    static TypeRegistryTestHost.LoadedAssemblies Initialize(string source, LanguageVersion languageVersion = LanguageVersion.CSharp14, string assemblyName = "Target")
    {
        TypeRegistryTestHost.Result result = TypeRegistryTestHost.Run(source, languageVersion, assemblyName);
        Assert.Empty(result.generatedErrors);

        TypeRegistryTestHost.LoadedAssemblies loaded = result.Load();
        loaded.Invoke("Initialize");
        return loaded;
    }

    [Fact]
    public void RegistersIntoCurrentAndReferencedAssembliesAndUnregisters()
    {
        var loaded = Initialize
        ("""
        public sealed class OwnAttribute : TypeRegistrationAttribute
        {
            public OwnAttribute(Type targetType) : base(targetType) { }
        }

        public abstract partial class Own
        {
            [GenerateAttributedTypeRegistry]
            public static partial AttributedTypeRegistry<OwnAttribute> registry { get; }
        }

        [Own(typeof(int), priority = 3, useForChildren = true)] class OwnImplementation : Own { }
        [Core.Handler(typeof(string))] class CoreImplementation : Core.Handler { }
        struct Panel : Core.IPanel { }
        """);

        Assert.Equal(["OwnImplementation"], loaded.GetTypes("Own"));
        dynamic attribute = loaded.GetAttributes("Own").Single();
        Assert.Equal(typeof(int), attribute.targetType);
        Assert.Equal(3, attribute.priority);
        Assert.True(attribute.useForChildren);

        Assert.Equal(["CoreImplementation"], loaded.GetTypes("Core.Handler"));
        Assert.Equal(["Core.IPanel", "Panel"], loaded.GetTypes("Core.Panels"));

        loaded.Invoke("Uninitialize");
        Assert.Empty(loaded.GetTypes("Own"));
        Assert.Empty(loaded.GetTypes("Core.Handler"));
        Assert.Empty(loaded.GetTypes("Core.Panels"));

        loaded.Invoke("Initialize");
        Assert.Equal(["CoreImplementation"], loaded.GetTypes("Core.Handler"));
    }

    [Fact]
    public void InitializationHasNoDependencyOnUnityLifecycleMethods()
    {
        var result = TypeRegistryTestHost.Run("[Core.Handler(typeof(string))] class A : Core.Handler { }");
        string source = result.GetGenerated("__RuniAttributedTypeRegistryInitialization.g.cs");

        Assert.Contains("[global::Unity.Scripting.RequiredByAssembly]", source);
        Assert.DoesNotContain("ModuleInitializer", source);
        Assert.DoesNotContain("Lifecycle", source);
        Assert.False(result.HasGenerated("__RuniAssignableTypeRegistryInitialization.g.cs"));
    }

    [Fact]
    public void DerivedAttributesMatchAndRegistriesSharingAnAttributeAreSplitByBaseType()
    {
        var loaded = Initialize
        ("""
        public class OwnAttribute : TypeRegistrationAttribute
        {
            public OwnAttribute(Type targetType) : base(targetType) { }
        }

        public sealed class DerivedAttribute : OwnAttribute
        {
            public DerivedAttribute() : base(typeof(byte)) { }
        }

        public interface ILeft { }
        public class Right<T> { }

        public static partial class Owner
        {
            [GenerateAttributedTypeRegistry(typeof(ILeft))]
            public static partial AttributedTypeRegistry<OwnAttribute> left { get; }

            [GenerateAttributedTypeRegistry(typeof(Right<>))]
            public static partial AttributedTypeRegistry<OwnAttribute> right { get; }

            [GenerateAttributedTypeRegistry(typeof(Right<int>))]
            public static partial AttributedTypeRegistry<OwnAttribute> closed { get; }

            [GenerateAttributedTypeRegistry(typeof(object))]
            public static partial AttributedTypeRegistry<DerivedAttribute> derived { get; }
        }

        [Own(typeof(int))] class A : ILeft { }
        [Derived] class B : Right<int>, ILeft { }
        [Own(typeof(int))] class C<T> : Right<T> { }
        """);

        Assert.Equal(["A", "B"], loaded.GetTypes("Owner", "left"));
        Assert.Equal(["B", "C`1[T]"], loaded.GetTypes("Owner", "right"));
        Assert.Equal(["B"], loaded.GetTypes("Owner", "closed"));
        Assert.Equal(["B"], loaded.GetTypes("Owner", "derived"));
    }

    [Fact]
    public void RepeatedAttributesAreKeptButPartialDuplicatesAreNot()
    {
        var loaded = Initialize
        ("""
        [Core.Handler(typeof(int))]
        [Core.Handler(typeof(int))]
        partial class A : Core.Handler { }

        [Serializable]
        partial class A { }

        partial class Panel : Core.IPanel { }
        partial class Panel { }
        """);

        Assert.Equal(["A", "A"], loaded.GetTypes("Core.Handler"));
        Assert.Equal(["Core.IPanel", "Panel"], loaded.GetTypes("Core.Panels"));

        loaded.Invoke("Uninitialize");
        Assert.Equal("unregister 1", ((List<string>)loaded.GetRegistry("Core.Handler").log).Last());
    }

    [Fact]
    public void AssignableRegistryRequiresEveryBaseTypeAndOptionallyAConstructor()
    {
        var loaded = Initialize
        ("""
        public interface IA { }
        public interface IB { }

        public static partial class Owner
        {
            [GenerateAssignableTypeRegistry(typeof(IA), typeof(IB))]
            public static partial AssignableTypeRegistry both { get; }

            [GenerateAssignableTypeRegistry(true, typeof(IA))]
            public static partial AssignableTypeRegistry constructible { get; }

            [GenerateAssignableTypeRegistry]
            public static partial AssignableTypeRegistry all { get; }
        }

        class OnlyA : IA { }
        class Both : IA, IB { }
        abstract class AbstractBoth : IA, IB { }
        interface IBoth : IA, IB { }
        struct StructBoth : IA, IB { }
        class NoConstructor : IA { public NoConstructor(int value) { } }
        enum Enum { }
        delegate void Delegate();
        """);

        Assert.Equal(["Both", "AbstractBoth", "IBoth", "StructBoth"], loaded.GetTypes("Owner", "both"));
        Assert.Equal(["OnlyA", "Both", "StructBoth"], loaded.GetTypes("Owner", "constructible"));
        string[] all = loaded.GetTypes("Owner", "all");
        Assert.All(["Owner", "IA", "OnlyA", "StructBoth", "NoConstructor", "Enum", "Delegate"], x => Assert.Contains(x, all));
        Assert.True(loaded.GetRegistry("Owner", "constructible").requireDefaultConstructor);
        Assert.False(loaded.GetRegistry("Owner", "both").requireDefaultConstructor);
        Assert.Equal(2, loaded.GetRegistry("Owner", "both").baseTypes.Length);
    }

    [Fact]
    public void NestedGenericAndKeywordNamesAreRegistered()
    {
        var loaded = Initialize
        ("""
        namespace @event.Names
        {
            public static partial class @class
            {
                [GenerateAssignableTypeRegistry(typeof(@interface))]
                public static partial AssignableTypeRegistry @static { get; }
            }

            public interface @interface { }
            class Outer<T>
            {
                internal class Inner : @interface { }
                protected internal class Inner<U, V> : @interface { }
            }
        }

        public partial record RecordOwner
        {
            [GenerateAssignableTypeRegistry(typeof(RecordOwner))]
            public static partial AssignableTypeRegistry registry { get; }
        }
        """);

        Assert.Equal(["event.Names.interface", "event.Names.Outer`1+Inner[T]", "event.Names.Outer`1+Inner`2[T,U,V]"], loaded.GetTypes("event.Names.class", "static"));
        Assert.Equal(["RecordOwner"], loaded.GetTypes("RecordOwner"));
    }

    [Fact]
    public void AttributeArgumentsAreRecreatedExactly()
    {
        var loaded = Initialize
        (""""
        [Flags] public enum Flags : long { None = 0, A = 1, B = 2 }
        public enum Small : sbyte { Min = -128 }

        public sealed class ValueAttribute : TypeRegistrationAttribute
        {
            public ValueAttribute(object value) : base(null!) => this.value = value;
            public ValueAttribute(string value) : base(null!) => this.value = "overload:" + value;
            public ValueAttribute(params Type?[] value) : base(null!) => this.value = value;
            public ValueAttribute(Type value, string? text) : base(value) => this.value = text;
            public object? value;
            public object? named;
            public int @class { get; set; }
        }

        public abstract partial class Own
        {
            [GenerateAttributedTypeRegistry]
            public static partial AttributedTypeRegistry<ValueAttribute> registry { get; }
        }

        [Value((object)"boxed")]
        [Value("a\"\\\n\0\u2028한😀")]
        [Value(typeof(Dictionary<,>), null, typeof(int?[][,]), typeof((int a, string b)))]
        [Value(typeof(int), (string?)null)]
        [Value((object)(Flags.A | Flags.B))]
        [Value((object)(Flags)99, named = Small.Min)]
        [Value((object)1.1f, named = float.NaN)]
        [Value((object)double.Epsilon, named = -0.0)]
        [Value((object)double.NegativeInfinity, named = float.MaxValue)]
        [Value((object)long.MinValue, named = ulong.MaxValue)]
        [Value((object)int.MinValue, named = (byte)200)]
        [Value((object)(short)-5, named = (ushort)7)]
        [Value((object)(sbyte)-5, named = uint.MaxValue)]
        [Value((object)'\'', named = '\uD800', @class = 4)]
        [Value((object)true, named = new object?[] { 1, "x", typeof(string), null, Small.Min, new[] { 1, 2 } })]
        class A : Own { }
        """");

        Attribute[] actual = loaded.GetAttributes("Own");
        Type implementationType = ((List<(Type, Attribute)>)loaded.GetRegistry("Own").entries)[0].Item1;
        object[] expected = implementationType.GetCustomAttributes(false);

        Assert.Equal(15, actual.Length);
        Assert.Equal(expected.Select(Describe), actual.Select(Describe));

        static string Describe(object value)
        {
            dynamic attribute = value;
            return $"{Format(attribute.value)} | {Format(attribute.named)} | {attribute.@class} | {attribute.targetType}";
        }

        static string Format(object? value) => value switch
        {
            null => "null",
            string text => $"string {string.Join(",", text.Select(static x => (int)x))}",
            char character => $"char {(int)character}",
            double number => $"double {BitConverter.DoubleToInt64Bits(number)}",
            float number => $"float {BitConverter.SingleToInt32Bits(number)}",
            Array array => $"{array.GetType()} [{string.Join(", ", array.Cast<object?>().Select(Format))}]",
            _ => $"{value.GetType()} {value}"
        };
    }

    [Theory]
    [InlineData("void*", LanguageVersion.CSharp9)]
    [InlineData("void*", LanguageVersion.CSharp14)]
    [InlineData("List<int*[]>", LanguageVersion.CSharp14)]
    public void PointerTypesAreRegisteredWithoutAnUnsafeContext(string target, LanguageVersion languageVersion)
    {
        var loaded = Initialize($"[Core.Handler(typeof({target}))] class A : Core.Handler {{ }}", languageVersion);

        Type type = ((List<(Type, Attribute)>)loaded.GetRegistry("Core.Handler").entries)[0].Item1;
        Assert.Equal(((dynamic)type.GetCustomAttributes(false).Single()).targetType, ((dynamic)loaded.GetAttributes("Core.Handler").Single()).targetType);
    }

    [Fact]
    public void InaccessibleFileLocalAndAbstractTypesAreSkipped()
    {
        var loaded = Initialize
        ("""
        public sealed class PrivateConstructorHolder
        {
            private sealed class PrivateTarget { }

            [Core.Handler(typeof(int))] private class Private : Core.Handler { }
            [Core.Handler(typeof(int))] protected class Protected : Core.Handler { }
            [Core.Handler(typeof(int))] protected internal class ProtectedInternal : Core.Handler { }
            [Core.Handler(typeof(List<PrivateTarget>))] internal class PrivateArgument : Core.Handler { }
            private struct PrivatePanel : Core.IPanel { }
        }

        [Core.Handler(typeof(int))] file class FileLocal : Core.Handler { }
        file struct FileLocalPanel : Core.IPanel { }
        [Core.Handler(typeof(int))] abstract class Abstract : Core.Handler { }
        """);

        Assert.Equal(["PrivateConstructorHolder+ProtectedInternal"], loaded.GetTypes("Core.Handler"));
        Assert.Equal(["Core.IPanel"], loaded.GetTypes("Core.Panels"));
    }

    [Fact]
    public void FriendAssemblyUsesInternalTypesWithoutMarkerConflicts()
    {
        var result = TypeRegistryTestHost.Run
        (
            """
            public abstract partial class Own
            {
                [GenerateAttributedTypeRegistry]
                public static partial AttributedTypeRegistry<Core.HandlerAttribute> registry { get; }
            }

            [Core.Handler(typeof(Core.InternalTarget))] class A : Own { }
            [Core.Handler(typeof(Core.InternalTarget))] class B : Core.Handler { }
            """,
            assemblyName: "Friend"
        );
        Assert.Empty(result.generatedErrors);
        Assert.Empty(result.AnalyzeIds());

        var loaded = result.Load();
        loaded.Invoke("Initialize");
        Assert.Equal(["A"], loaded.GetTypes("Own"));
        Assert.Equal(["B"], loaded.GetTypes("Core.Handler"));
    }

    [Fact]
    public void ObsoleteTypesDoNotBreakGeneratedCode()
    {
        var loaded = Initialize
        ("""
        [Obsolete("gone", true)]
        [Core.Handler(typeof(int))]
        class A : Core.Handler { }
        """);

        Assert.Equal(["A"], loaded.GetTypes("Core.Handler"));
    }

    [Fact]
    public void SameNamedBaseTypeOfAnotherAssemblyDoesNotMatch()
    {
        var loaded = Initialize
        ("""
        namespace Core
        {
            internal interface IPanel { }
        }
        class A : Core.IPanel { }
        """);

        Assert.Equal(["Core.IPanel"], loaded.GetTypes("Core.Panels"));
    }

    [Theory]
    [InlineData(LanguageVersion.CSharp9, false)]
    [InlineData(LanguageVersion.CSharp12, false)]
    [InlineData(LanguageVersion.CSharp13, true)]
    public void SpanIsExpandedOnlyWhenTheLanguageVersionAllowsIt(LanguageVersion languageVersion, bool isExpanded)
    {
        const string source =
            """
            [Core.Handler(typeof(int))] class A : Core.Handler { }
            [Core.Handler(typeof(int))] class B : Core.Handler { }
            class Panel : Core.IPanel { }
            """;
        var result = TypeRegistryTestHost.Run(source, languageVersion);
        Assert.Equal(isExpanded ? [] : ["ROS0041"], result.AnalyzeIds());
        Assert.Equal(!isExpanded, result.GetGenerated("__RuniAttributedTypeRegistryInitialization.g.cs").Contains("[]"));

        var loaded = Initialize(source, languageVersion);
        Assert.Equal(["A", "B"], loaded.GetTypes("Core.Handler"));
        Assert.Equal(["Core.IPanel", "Panel"], loaded.GetTypes("Core.Panels"));

        loaded.Invoke("Uninitialize");
        Assert.Empty(loaded.GetTypes("Core.Handler"));
    }

    [Fact]
    public void UnrelatedEditsReuseEveryOutput()
    {
        var result = TypeRegistryTestHost.Run
        ("""
        public abstract partial class Own
        {
            [GenerateAttributedTypeRegistry]
            public static partial AttributedTypeRegistry<Core.HandlerAttribute> registry { get; }
        }

        [Core.Handler(typeof(int))] class A : Own { }
        class Panel : Core.IPanel { }
        """);

        // The edit also moves every following declaration down.
        CSharpCompilation original = result.compilation.RemoveSyntaxTrees(result.compilation.SyntaxTrees.Skip(1));
        SyntaxTree tree = original.SyntaxTrees[0];
        string edited = result.source.Replace("public abstract partial class Own", "// comment\n\nclass Unrelated { void M() { } }\n\npublic abstract partial class Own");
        CSharpCompilation changed = original.ReplaceSyntaxTree(tree, CSharpSyntaxTree.ParseText(edited, (CSharpParseOptions)tree.Options, tree.FilePath));

        GeneratorDriverRunResult run = result.driver.RunGenerators(changed).GetRunResult();
        var outputs = run.Results.SelectMany(static x => x.TrackedOutputSteps).SelectMany(static x => x.Value).SelectMany(static x => x.Outputs).ToArray();
        Assert.NotEmpty(outputs);
        Assert.All(outputs, static x => Assert.True(x.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged, x.Reason.ToString()));
    }
}
