using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using RuniOS.CodeAnalysis.Analyzers;
using RuniOS.CodeAnalysis.Generators.TypeRegistries;
using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;

namespace RuniOS.CodeAnalysis.Tests;

/// <summary>
/// Runs the type registry generators and analyzers against a small copy of the runtime contract.
/// </summary>
internal static class TypeRegistryTestHost
{
    const string coreSource =
        """
        using System;
        using System.Collections.Generic;
        using System.Collections.Immutable;

        [assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Friend")]

        namespace Unity.Scripting
        {
            public class RequiredByAssemblyAttribute : Attribute { }
        }

        namespace RuniOS.Reflection
        {
            public abstract class TypeRegistry
            {
                public readonly List<string> log = new List<string>();

                public abstract void UnregisterRange(IEnumerable<Type> types);
                public abstract void UnregisterRange(params ReadOnlySpan<Type> types);
            }

            [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
            public abstract class TypeRegistrationAttribute : Attribute
            {
                protected TypeRegistrationAttribute(Type targetType) => this.targetType = targetType;
                public Type targetType { get; }
                public int priority { get; init; }
                public bool useForChildren { get; init; }
            }

            public readonly record struct RegistrationEntry<TAttribute>(Type implementationType, TAttribute attribute) where TAttribute : TypeRegistrationAttribute;

            public sealed class AttributedTypeRegistry<TAttribute> : TypeRegistry where TAttribute : TypeRegistrationAttribute
            {
                public AttributedTypeRegistry(Type baseType) => this.baseType = baseType;
                public Type baseType { get; }
                public readonly List<(Type type, Attribute attribute)> entries = new();

                [Obsolete("generator only")]
                public void DirectRegisterRange(params ReadOnlySpan<RegistrationEntry<TAttribute>> values)
                {
                    foreach (var value in values)
                        entries.Add((value.implementationType, value.attribute));
                    log.Add("register " + values.Length);
                }

                public override void UnregisterRange(IEnumerable<Type> types) => throw new NotSupportedException();
                public override void UnregisterRange(params ReadOnlySpan<Type> types)
                {
                    foreach (var type in types)
                        entries.RemoveAll(x => x.type == type);
                    log.Add("unregister " + types.Length);
                }
            }

            public sealed class AssignableTypeRegistry : TypeRegistry
            {
                public AssignableTypeRegistry(bool requireDefaultConstructor, params ImmutableArray<Type> baseTypes)
                {
                    this.requireDefaultConstructor = requireDefaultConstructor;
                    this.baseTypes = baseTypes;
                }

                public AssignableTypeRegistry(params ImmutableArray<Type> baseTypes) : this(false, baseTypes) { }

                public bool requireDefaultConstructor { get; }
                public ImmutableArray<Type> baseTypes { get; }
                public readonly List<Type> entries = new();

                [Obsolete("generator only")]
                public void RegisterRangeUnchecked(params ReadOnlySpan<Type> types)
                {
                    foreach (var type in types)
                        entries.Add(type);
                    log.Add("register " + types.Length);
                }

                public override void UnregisterRange(IEnumerable<Type> types) => throw new NotSupportedException();
                public override void UnregisterRange(params ReadOnlySpan<Type> types)
                {
                    foreach (var type in types)
                        entries.Remove(type);
                    log.Add("unregister " + types.Length);
                }
            }
        }

        namespace Core
        {
            public sealed class HandlerAttribute : RuniOS.Reflection.TypeRegistrationAttribute
            {
                public HandlerAttribute(Type targetType) : base(targetType) { }
            }

            internal sealed class InternalTarget { }

            public abstract partial class Handler
            {
                [RuniOS.Reflection.GenerateAttributedTypeRegistry]
                public static partial RuniOS.Reflection.AttributedTypeRegistry<HandlerAttribute> registry { get; }
            }

            public interface IPanel { }

            public static partial class Panels
            {
                [RuniOS.Reflection.GenerateAssignableTypeRegistry(typeof(IPanel))]
                public static partial RuniOS.Reflection.AssignableTypeRegistry registry { get; }
            }
        }
        """;

    const string usings =
        """
        using System;
        using System.Collections.Generic;
        using RuniOS.Reflection;

        """;

    public static Result core { get; } = Run(coreSource, "Core", LanguageVersion.CSharp14, []);

    public static Result Run(string source, LanguageVersion languageVersion = LanguageVersion.CSharp14, string assemblyName = "Target", params Result[] references) =>
        Run(usings + source, assemblyName, languageVersion, [core, ..references]);

    static Result Run(string source, string assemblyName, LanguageVersion languageVersion, Result[] references)
    {
        CSharpCompilation compilation = TestCompilation.CreateCompilation(source, languageVersion: languageVersion, assemblyName: assemblyName, additionalReferences: references.Select(static x => x.reference).ToArray());
        GeneratorDriver driver = CreateDriver(compilation);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation output, out ImmutableArray<Diagnostic> diagnostics);

        Assert.Empty(diagnostics);
        Assert.All(driver.GetRunResult().Results, static x => Assert.Null(x.Exception));
        return new Result(source, (CSharpCompilation)output, driver, references);
    }

    public static GeneratorDriver CreateDriver(CSharpCompilation compilation) => CSharpGeneratorDriver.Create
    (
        [
            new TypeRegistryManifestAttributeGenerator().AsSourceGenerator(),
            new AttributedTypeRegistryGenerator().AsSourceGenerator(),
            new AssignableTypeRegistryGenerator().AsSourceGenerator()
        ],
        parseOptions: (CSharpParseOptions)compilation.SyntaxTrees.First().Options,
        driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true)
    );

    internal sealed class Result(string source, CSharpCompilation compilation, GeneratorDriver driver, Result[] references)
    {
        readonly Lazy<byte[]> image = new(() =>
        {
            using MemoryStream stream = new();
            var result = compilation.Emit(stream);
            Assert.True(result.Success, $"{TestCompilation.FormatDiagnostics(result.Diagnostics)}\n{FormatGenerated(compilation)}");
            return stream.ToArray();
        });

        public string source { get; } = source;
        public CSharpCompilation compilation { get; } = compilation;
        public GeneratorDriver driver { get; } = driver;
        public MetadataReference reference => MetadataReference.CreateFromImage(image.Value);

        public string GetGenerated(string fileName) => compilation.SyntaxTrees.Single(x => Path.GetFileName(x.FilePath) == fileName).ToString();
        public bool HasGenerated(string fileName) => compilation.SyntaxTrees.Any(x => Path.GetFileName(x.FilePath) == fileName);

        /// <summary>
        /// Gets the errors located in generated files; the generators must never cause any.
        /// </summary>
        public Diagnostic[] generatedErrors => compilation.GetDiagnostics()
            .Where(static x => x.Severity >= DiagnosticSeverity.Warning && x.Location.SourceTree is { } tree && tree.FilePath != "Fixture.cs")
            .ToArray();

        public Diagnostic[] Analyze() => compilation.WithAnalyzers
            (
                [
                    new AttributedTypeRegistryPropertyAnalyzer(),
                    new AssignableTypeRegistryPropertyAnalyzer(),
                    new TypeRegistrationAttributeAnalyzer(),
                    new AssignableTypeRegistryAnalyzer(),
                    new TypeRegistryManifestAttributeAnalyzer(),
                    new TypeRegistryLanguageVersionAnalyzer()
                ]
            )
            .GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult().ToArray();

        public string[] AnalyzeIds() => Analyze().Select(static x => x.Id).Order().ToArray();

        /// <summary>
        /// Loads the assembly with its references and returns it with every assembly that may hold a registry.
        /// </summary>
        public LoadedAssemblies Load()
        {
            AssemblyLoadContext context = new(null, isCollectible: true);
            List<Assembly> loaded = [];
            foreach (Result reference in references)
                loaded.Add(context.LoadFromStream(new MemoryStream(reference.image.Value)));

            loaded.Add(context.LoadFromStream(new MemoryStream(image.Value)));
            return new LoadedAssemblies(loaded);
        }

        static string FormatGenerated(CSharpCompilation compilation) => string.Join("\n", compilation.SyntaxTrees.Skip(1).Select(static x => $"// {x.FilePath}\n{x}"));
    }

    internal sealed class LoadedAssemblies(List<Assembly> assemblies)
    {
        public void Invoke(string methodName)
        {
            foreach (Assembly assembly in assemblies)
            {
                foreach (string kind in new[] { "Attributed", "Assignable" })
                {
                    // Must match TypeRegistry.initializationTypeNames in the runtime.
                    Type? type = assembly.GetType($"RuniOS.Reflection.Generated.__Runi{kind}TypeRegistryInitialization");
                    type?.GetMethod(methodName, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);
                }
            }
        }

        public dynamic GetRegistry(string typeName, string propertyName = "registry") =>
            assemblies.Select(x => x.GetType(typeName)).First(static x => x != null)!.GetProperty(propertyName)!.GetValue(null)!;

        public string[] GetTypes(string typeName, string propertyName = "registry")
        {
            List<string> result = [];
            foreach (object entry in GetRegistry(typeName, propertyName).entries)
                result.Add((entry is ValueTuple<Type, Attribute> attributed ? attributed.Item1 : (Type)entry).ToString());

            return result.ToArray();
        }

        public Attribute[] GetAttributes(string typeName, string propertyName = "registry")
        {
            List<Attribute> result = [];
            foreach (ValueTuple<Type, Attribute> entry in GetRegistry(typeName, propertyName).entries)
                result.Add(entry.Item2);

            return result.ToArray();
        }
    }
}
