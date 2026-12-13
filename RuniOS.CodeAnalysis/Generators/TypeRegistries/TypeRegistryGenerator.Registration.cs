using Microsoft.CodeAnalysis;
using RuniOS.CodeAnalysis.Collections.Immutable;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

public abstract partial class TypeRegistryGenerator<TRegistry, TCandidate>
{
    void GenerateInitialization(SourceProductionContext context, ImmutableEquatableArray<TypeRegistryRegistration> registrations, bool canExpandSpan)
    {
        if (registrations.isEmpty)
            return;

        string typeName = TypeRegistryInitialization.GetTypeName(name);
        SourceWriter writer = new SourceWriter();
        using (writer.Namespace(TypeRegistryInitialization.nameSpace))
        {
            // TypeRegistry가 리플렉션으로 찾아 호출하므로 링커가 지우지 않게 합니다.
            // Obsolete 안에서는 Obsolete 멤버를 써도 경고나 오류가 나지 않으므로, 생성기 전용 등록 메서드와 Obsolete인 구현 타입을 쓸 수 있습니다.
            writer.AppendLineCompilerGenerated();
            writer.AppendLineRequiredByAssembly();
            writer.AppendLine("[global::System.Obsolete]");
            writer.AppendLine($"internal static class {typeName}");
            using (writer.Block())
            {
                writer.AppendLineCompilerGenerated();
                writer.AppendLineRequiredByAssembly();
                writer.AppendLine("internal static void Initialize()");
                using (writer.Block())
                {
                    foreach (TypeRegistryRegistration registration in registrations)
                        AppendCall(writer, $"{registration.registrySyntax}.{registerMethodName}", registration.entryTypeSyntax, registration.entries, canExpandSpan);
                }

                writer.AppendLine();

                writer.AppendLineCompilerGenerated();
                writer.AppendLineRequiredByAssembly();
                writer.AppendLine("internal static void Uninitialize()");
                using (writer.Block())
                {
                    foreach (TypeRegistryRegistration registration in registrations)
                        AppendCall(writer, $"{registration.registrySyntax}.UnregisterRange", "global::System.Type", registration.implementationTypes, canExpandSpan);
                }
            }
        }

        context.AddSource($"{typeName}.g.cs", writer.ToString());
    }

    static void AppendCall(SourceWriter writer, string methodSyntax, string elementTypeSyntax, ImmutableEquatableArray<string> elements, bool canExpandSpan)
    {
        writer.AppendLine(methodSyntax);
        writer.AppendLine("(");

        using (writer.Indent())
        {
            // params ReadOnlySpan을 펼쳐 부르면 배열을 할당하지 않지만 C# 13부터 쓸 수 있습니다. 배열을 할당하는 경우는 ROS0041이 알립니다.
            if (canExpandSpan)
                AppendElements(writer, elements);
            else
            {
                writer.AppendLine($"new global::System.ReadOnlySpan<{elementTypeSyntax}>");
                writer.AppendLine("(");
                using (writer.Indent())
                {
                    writer.AppendLine($"new {elementTypeSyntax}[]");
                    using (writer.Block())
                        AppendElements(writer, elements);
                }
                writer.AppendLine(")");
            }
        }

        writer.AppendLine(");");
    }

    static void AppendElements(SourceWriter writer, ImmutableEquatableArray<string> elements)
    {
        for (int i = 0; i < elements.length; i++)
        {
            writer.Append(elements[i]);
            writer.AppendLine(i < elements.length - 1 ? "," : null);
        }
    }
}
