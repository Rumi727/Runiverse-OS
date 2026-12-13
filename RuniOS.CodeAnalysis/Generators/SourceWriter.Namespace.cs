using System;

namespace RuniOS.CodeAnalysis.Generators;

public partial class SourceWriter
{
    public NamespaceScope Namespace(string? nameSpace) => new NamespaceScope(this, nameSpace);

    public bool BeginNamespace(string nameSpace)
    {
        EnsureBlankLine();

        Append("namespace ");
        bool valid = true;
        string[] parts = nameSpace.Split('.');

        for (int i = 0; i < parts.Length; i++)
        {
            if (i != 0)
                Append('.');

            // ToDeclarationName은 키워드를 이미 '@'로 이스케이프한 이름을 줍니다.
            valid &= AppendIdentifier(parts[i].StartsWith("@") ? parts[i].Substring(1) : parts[i]);
        }

        BeginBlock();
        return valid;
    }

    public void EndNamespace() => EndBlock();

    public readonly ref struct NamespaceScope : IDisposable
    {
        internal NamespaceScope(SourceWriter writer, string? nameSpace)
        {
            if (string.IsNullOrEmpty(nameSpace))
                return;

            this.writer = writer;
            writer.BeginNamespace(nameSpace!);
        }

        readonly SourceWriter? writer;

        public void Dispose() => writer?.EndNamespace();
    }
}