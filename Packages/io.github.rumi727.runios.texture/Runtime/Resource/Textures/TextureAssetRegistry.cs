#nullable enable
using Cysharp.Threading.Tasks;
using RuniOS.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Scripting;

namespace RuniOS.Resource.Textures
{
    public sealed partial class TextureAssetRegistry : SimpleAssetRegistry<TextureAssetHandle>
    {
        /// <inheritdoc cref="registryId" />
        public static readonly Identifier id = new Identifier("runios", "textures");

        /// <inheritdoc/>
        public override Identifier registryId => id;

        /// <inheritdoc/>
        public override Type providedAssetType => typeof(Texture2D);

        /// <inheritdoc/>
        public override IPatternMatcher assetMatcher => IPatternMatcher.pictureMatcher;
        public override IPatternMatcher auxiliaryMatcher => IPatternMatcher.jsonMatcher;

        [Preserve]
        [OnCodeLoaded]
        static void OnCodeLoaded() => AssetRegistryManager.Register<TextureAssetRegistry>();

        [Preserve]
        [OnCodeUnloading]
        static void OnCodeUnloading() => AssetRegistryManager.Unregister<TextureAssetRegistry>();

        /// <inheritdoc/>
        protected override UniTask<TextureAssetHandle> CreateHandle(AssetDiscoveryContext context, Identifier identifier, IONode node, FileMetaData fileMetaData) => UniTask.FromResult(new TextureAssetHandle(node, fileMetaData, CreateSidecar(context, node)));
    }
}