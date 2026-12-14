#nullable enable
using RuniOS.IO;
using RuniOS.Resource;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace RuniOS.Storages
{
    /// <summary>
    /// Provides access to the persistent files owned by a single namespace.<br/>
    /// 네임스페이스 하나가 소유하는 영구 파일에 접근할 수 있게 합니다.
    /// </summary>
    /// <remarks>
    /// Files are stored under <c>scope/namespace/path</c> in the persistent data folder.<br/>
    /// Writing is limited to the namespace of the instance, while any namespace can be read through <see cref="GetProvider"/>.
    /// <br/><br/>
    /// 파일은 영구 데이터 폴더의 <c>스코프/네임스페이스/경로</c> 아래에 저장됩니다.<br/>
    /// 쓰기는 인스턴스의 네임스페이스로 제한되며, 읽기는 <see cref="GetProvider"/>로 모든 네임스페이스에서 할 수 있습니다.
    /// </remarks>
    public sealed partial class Storage
    {
        static PhysicalPath rootPath;

        // persistentDataPath는 메인 스레드에서만 읽을 수 있으므로 미리 받아 둡니다.
        [OnAssemblyLoaded]
        static void OnAssemblyLoaded() => rootPath = (PhysicalPath)Application.persistentDataPath;

        /// <summary>
        /// Gets the namespace that owns the files written through this instance.<br/>
        /// 이 인스턴스로 쓰는 파일을 소유하는 네임스페이스를 가져옵니다.
        /// </summary>
        public string nameSpace { get; }

        /// <summary>
        /// Initializes a new <see cref="Storage"/> for the specified namespace.<br/>
        /// 지정된 네임스페이스의 새 <see cref="Storage"/>를 초기화합니다.
        /// </summary>
        /// <param name="nameSpace">
        /// The namespace that owns the files.<br/>
        /// 파일을 소유하는 네임스페이스입니다.
        /// </param>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="nameSpace"/> is empty.<br/>
        /// <paramref name="nameSpace"/>가 비어 있는 경우 발생합니다.
        /// </exception>
        /// <exception cref="InvalidIdentifierException">
        /// Thrown when <paramref name="nameSpace"/> contains characters that are not allowed in a namespace.<br/>
        /// <paramref name="nameSpace"/>에 네임스페이스에서 허용되지 않는 문자가 있는 경우 발생합니다.
        /// </exception>
        public Storage(string nameSpace)
        {
            // Identifier는 빈 네임스페이스를 기본 네임스페이스로 바꾸므로, 남의 폴더에 쓰지 않게 거부합니다.
            ArgumentException.ThrowIfNullOrEmpty(nameSpace);
            if (!Identifier.IsNamespaceValid(nameSpace))
                throw new InvalidIdentifierException(Identifier.GetInvalidNamespaceMessage(nameSpace));

            this.nameSpace = nameSpace;
        }

        /// <summary>
        /// Gets a writable provider whose root is the specified folder in the namespace of this instance.<br/>
        /// 이 인스턴스의 네임스페이스에 있는 지정된 폴더를 루트로 하는 쓰기 가능한 프로바이더를 가져옵니다.
        /// </summary>
        /// <param name="scope">
        /// The scope that contains the folder.<br/>
        /// 폴더가 있는 스코프입니다.
        /// </param>
        /// <param name="path">
        /// The path of the folder without a namespace. An empty path refers to the whole namespace.<br/>
        /// 네임스페이스를 뺀 폴더 경로입니다. 빈 경로는 네임스페이스 전체를 가리킵니다.
        /// </param>
        /// <returns>
        /// The provider for the folder. The folder itself is not created and may not exist.<br/>
        /// 폴더의 프로바이더를 반환합니다. 폴더 자체는 만들지 않으므로 없을 수 있습니다.
        /// </returns>
        /// <exception cref="InvalidIdentifierException">
        /// Thrown when <paramref name="path"/> contains characters that are not allowed in an identifier.<br/>
        /// <paramref name="path"/>에 식별자에서 허용되지 않는 문자가 있는 경우 발생합니다.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="scope"/> is <see langword="default"/>, or a segment of the namespace or <paramref name="path"/> ends with a dot.<br/>
        /// <paramref name="scope"/>가 <see langword="default"/>이거나, 네임스페이스나 <paramref name="path"/>의 세그먼트가 점으로 끝나는 경우 발생합니다.
        /// </exception>
        public IWritableIOProvider GetWritableProvider(StorageScope scope, string path) => new PhysicalIOProvider(GetPhysicalPath(scope, path));

        /// <summary>
        /// Gets a provider for reading the folder identified by the specified <paramref name="identifier"/>, regardless of its owner.<br/>
        /// 소유자와 관계없이, 지정된 <paramref name="identifier"/>가 가리키는 폴더를 읽는 프로바이더를 가져옵니다.
        /// </summary>
        /// <param name="scope">
        /// The scope that contains the folder.<br/>
        /// 폴더가 있는 스코프입니다.
        /// </param>
        /// <param name="identifier">
        /// The namespace and path of the folder. An empty path refers to the whole namespace.<br/>
        /// 폴더의 네임스페이스와 경로입니다. 빈 경로는 네임스페이스 전체를 가리킵니다.
        /// </param>
        /// <returns>
        /// The provider for the folder. The folder itself is not created and may not exist.<br/>
        /// 폴더의 프로바이더를 반환합니다. 폴더 자체는 만들지 않으므로 없을 수 있습니다.
        /// </returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="scope"/> is <see langword="default"/>, or a segment of <paramref name="identifier"/> ends with a dot.<br/>
        /// <paramref name="scope"/>가 <see langword="default"/>이거나, <paramref name="identifier"/>의 세그먼트가 점으로 끝나는 경우 발생합니다.
        /// </exception>
        public static IIOProvider GetProvider(StorageScope scope, Identifier identifier) => new PhysicalIOProvider(ResolvePath(scope, identifier));

        internal PhysicalPath GetPhysicalPath(StorageScope scope, string path) => ResolvePath(scope, new Identifier(nameSpace, path));

        static PhysicalPath ResolvePath(StorageScope scope, Identifier identifier)
        {
            PhysicalPath scopePath = GetScopePath(scope);

            // ".."은 프로바이더의 루트 자체를 밖으로 옮기므로 프로바이더의 샌드박스가 막지 못합니다.
            // Windows는 이름 끝의 점을 지우므로, "runios."처럼 점으로 끝나는 이름도 다른 폴더와 겹칩니다.
            if (RuniPathUtility.HasSegmentEndingWithDot(identifier.nameSpace) || RuniPathUtility.HasSegmentEndingWithDot(identifier.path.value))
                throw new ArgumentException($"A segment of a storage identifier cannot end with '.': '{identifier}'", nameof(identifier));

            return scopePath / identifier.nameSpace / identifier.path;
        }

        internal static PhysicalPath GetScopePath(StorageScope scope)
        {
            if (scope.root.IsEmpty())
                throw new ArgumentException("The storage scope does not refer to any location.", nameof(scope));

            return rootPath / scope.root;
        }
    }
}