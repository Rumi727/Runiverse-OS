#nullable enable
using RuniOS.IO;

namespace RuniOS.Resource
{
    /// <summary>
    /// Represents a handle that loads one asset from one file, without depending on the asset type.<br/>
    /// 에셋 타입에 의존하지 않고, 파일 하나에서 에셋 하나를 로드하는 핸들을 나타냅니다.
    /// </summary>
    public interface IFileAssetHandle : IAssetHandle
    {
        /// <summary>
        /// Gets the node that points to the asset file.<br/>
        /// 에셋 파일을 가리키는 노드를 가져옵니다.
        /// </summary>
        IONode node { get; }

        /// <summary>
        /// Gets the metadata of the asset file, which is updated each time the file is loaded.<br/>
        /// 에셋 파일의 메타데이터를 가져옵니다. 파일을 로드할 때마다 갱신됩니다.
        /// </summary>
        FileMetaData fileMetaData { get; }
    }
}
