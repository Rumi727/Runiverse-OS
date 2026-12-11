#nullable enable
using Cysharp.Threading.Tasks;
using RuniOS.IO;
using RuniOS.Resource.Textures;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.Scripting;

namespace RuniOS.Resource.Sprites
{
    public sealed partial class SpriteAssetRegistry : SimpleAssetRegistry<SpriteAssetHandle>
    {
        /// <inheritdoc cref="registryId" />
        public static readonly Identifier id = new Identifier("runios", "sprites");

        /// <inheritdoc/>
        public override Identifier registryId => id;

        /// <inheritdoc/>
        public override RuniPath registryName => TextureAssetRegistry.id.path;

        /// <inheritdoc/>
        public override Type providedAssetType => typeof(Sprite);

        /// <inheritdoc/>
        public override IPatternMatcher assetMatcher => IPatternMatcher.pictureMatcher;
        public override IPatternMatcher auxiliaryMatcher => IPatternMatcher.jsonMatcher;

        [Preserve]
        [OnCodeLoaded]
        static void OnCodeLoaded() => AssetRegistryManager.Register<SpriteAssetRegistry>();

        [Preserve]
        [OnCodeUnloading]
        static void OnCodeUnloading() => AssetRegistryManager.Unregister<SpriteAssetRegistry>();

        /// <inheritdoc/>
        protected override UniTask<SpriteAssetHandle> CreateHandle(AssetDiscoveryContext context, Identifier identifier, IONode node, FileMetaData fileMetaData) => UniTask.FromResult(new SpriteAssetHandle(identifier, node, fileMetaData, CreateSidecar(context, node)));
    }
}