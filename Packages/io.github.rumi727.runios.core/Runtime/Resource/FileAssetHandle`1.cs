#nullable enable
using Cysharp.Threading.Tasks;
using RuniOS.IO;

namespace RuniOS.Resource
{
    /// <summary>
    /// Provides the base class for handles that load one asset from one file.<br/>
    /// 파일 하나에서 에셋 하나를 로드하는 핸들의 기반 클래스를 제공합니다.
    /// </summary>
    /// <param name="node">
    /// The node that points to the asset file.<br/>
    /// 에셋 파일을 가리키는 노드입니다.
    /// </param>
    /// <param name="fileMetaData">
    /// The initial metadata of the asset file.<br/>
    /// 에셋 파일의 초기 메타데이터입니다.
    /// </param>
    /// <param name="unloadDelayFrame">
    /// The number of frames to wait before unloading after the last scope is returned.<br/>
    /// 마지막 스코프가 반환된 후 언로드까지 대기할 프레임 수입니다.
    /// </param>
    public abstract class FileAssetHandle<TAsset>(IONode node, FileMetaData fileMetaData, int unloadDelayFrame = 600) : AssetHandle<TAsset>(unloadDelayFrame), IFileAssetHandle where TAsset : notnull
    {
        /// <summary>
        /// Gets the node that points to the asset file.<br/>
        /// 에셋 파일을 가리키는 노드를 가져옵니다.
        /// </summary>
        public IONode node { get; } = node;

        /// <summary>
        /// Gets the metadata of the asset file, which is updated each time the file is loaded.<br/>
        /// 에셋 파일의 메타데이터를 가져옵니다. 파일을 로드할 때마다 갱신됩니다.
        /// </summary>
        public FileMetaData fileMetaData { get; private set; } = fileMetaData;

        /// <inheritdoc/>
        protected internal override string displayName => node.path.value;

        /// <inheritdoc/>
        protected sealed override async UniTask<TAsset?> Load()
        {
            if (await node.file.GetEntry() is not { } entry)
                return default;

            fileMetaData = entry.metaData;
            return await LoadFile();
        }

        /// <summary>
        /// Loads the asset from the file of <see cref="node"/>. This method is called only when the file exists.<br/>
        /// <see cref="node"/>의 파일에서 에셋을 로드합니다. 파일이 있을 때만 호출됩니다.
        /// </summary>
        /// <returns>
        /// When the asynchronous operation completes, returns the loaded asset, or <see langword="null"/> if it could not be loaded.<br/>
        /// 비동기 작업이 완료되면 로드된 에셋을 반환하고, 로드하지 못한 경우 <see langword="null"/>을 반환합니다.
        /// </returns>
        /// <exception cref="Exception">
        /// Any exception that may be thrown while loading.<br/>
        /// 로드 중 발생할 수 있는 모든 예외입니다.
        /// </exception>
        protected abstract UniTask<TAsset?> LoadFile();

        /// <inheritdoc/>
        public override bool IsSameTarget(IAssetHandle other)
        {
            if (isSealed || other is not FileAssetHandle<TAsset> otherHandle)
                return false;

            if (GetType() != other.GetType() || !node.IsSameTarget(otherHandle.node) || !fileMetaData.IsSameRevision(otherHandle.fileMetaData))
                return false;

            return this is not IAssetSidecarHandle sidecarHandle || sidecarHandle.sidecar.IsSameTarget(((IAssetSidecarHandle)other).sidecar);
        }
    }
}
