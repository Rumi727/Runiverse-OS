#nullable enable
using Cysharp.Threading.Tasks;
using RuniOS.Resource;
using Unity.Scripting.LifecycleManagement;

namespace RuniOS.Editor
{
    sealed partial class ResourceReloadPostprocessor : AssetPostprocessor
    {
        [OnCodeInitializing]
        static void OnCodeInitializing() => EditorApplication.delayCall += () => ResourceManager.Reload().Forget();

        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (importedAssets
                    .Concat(deletedAssets)
                    .Concat(movedAssets)
                    .Any(x => x.Contains("StreamingAssets", StringComparison.OrdinalIgnoreCase)))
                ResourceManager.Reload().Forget();
        }
    }
}
