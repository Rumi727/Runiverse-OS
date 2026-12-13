namespace RuniOS.CodeAnalysis.Generators;

public partial class SourceWriter
{
    public SourceWriter AppendLineRequiredByAssembly()
    {
        AppendLine("[global::Unity.Scripting.RequiredByAssembly]");
        return this;
    }
}
