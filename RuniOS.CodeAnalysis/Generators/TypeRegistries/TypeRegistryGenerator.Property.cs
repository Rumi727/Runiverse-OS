using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.ComponentModel;

namespace RuniOS.CodeAnalysis.Generators.TypeRegistries;

public abstract partial class TypeRegistryGenerator<TRegistry, TCandidate>
{
    void GenerateProperty(SourceProductionContext context, TRegistry registry)
    {
        TypeRegistryPropertyInfo property = registry.property;

        SourceWriter writer = new SourceWriter();
        writer.AppendLine($"[assembly: global::{TypeRegistrySymbols.nameSpace}.{TypeRegistryManifest.attributeName}(typeof({property.ownerTypeSyntax}), {SymbolDisplay.FormatLiteral(property.propertyName, true)})]");

        using (PartialTypeDeclarationsSerializer.Serialize(writer, property.ownerDeclarations, out SerializeErrorResults errors))
        {
            // TypeRegistryPropertyInfo.Create가 소유 타입을 이미 검증했습니다.
            if (!errors.isSuccess)
                return;

            writer.AppendLineCompilerGenerated();
            writer.AppendLineEditorBrowsable(EditorBrowsableState.Never);
            writer.AppendLine($"static readonly {property.registryTypeSyntax} {property.backingFieldName} = new({GetConstructorArguments(registry)});");
            writer.AppendLine();

            writer.AppendLineCompilerGenerated();
            writer.AppendLine($"{property.modifiers} {property.registryTypeSyntax} {property.propertySyntax} => {property.backingFieldName};");
        }

        context.AddSource(property.hintName, writer.ToString());
    }
}
