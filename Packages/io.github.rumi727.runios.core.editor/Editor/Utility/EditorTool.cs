#nullable enable
namespace RuniOS.Editor
{
    [InitializeOnLoad]
    public static partial class EditorTool
    {
        static EditorTool() => _ = projectPath;

        /*static EditorTool() => Selection.selectionChanged += ClearCache;

        static void ClearCache() => usePropertyAnimArraySerializedProperty.Clear();*/
    }
}