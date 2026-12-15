#nullable enable
using Cysharp.Threading.Tasks;
using Cysharp.Threading.Tasks.Linq;
using RuniOS.Linq.Async;
using RuniOS.Services;
using System.IO;
using System.IO.Enumeration;
using System.Threading;

namespace RuniOS.IO
{
    /// <summary>
    /// Exposes a physical local file-system directory through the <see cref="IWritableIOProvider"/> API.<br/>
    /// All provider-relative <see cref="RuniPath"/> values are resolved under <see cref="targetPath"/>.
    /// <br/><br/>
    /// 실제 로컬 파일 시스템 디렉터리를 <see cref="IWritableIOProvider"/> API로 제공합니다.<br/>
    /// 모든 프로바이더 기준 <see cref="RuniPath"/> 값은 <see cref="targetPath"/> 아래에서 해석됩니다.
    /// </summary>
    public partial class PhysicalIOProvider : IWritableIOProvider, IPhysicalBackedIOProvider
    {
        /// <summary>
        /// Initializes a new <see cref="PhysicalIOProvider"/> with the specified physical root and sandbox policy.<br/>
        /// 지정된 물리 루트와 샌드박스 정책으로 새 <see cref="PhysicalIOProvider"/>를 초기화합니다.
        /// </summary>
        /// <remarks>
        /// The <see cref="IFinalPathResolverService"/> registered at this point is used for the lifetime of the provider.<br/>
        /// 이 시점에 등록된 <see cref="IFinalPathResolverService"/>를 프로바이더가 살아 있는 동안 사용합니다.
        /// </remarks>
        /// <param name="targetPath">
        /// The physical root path exposed by this provider.<br/>
        /// 이 프로바이더가 노출하는 물리 루트 경로입니다.
        /// </param>
        /// <param name="sandboxPolicy">
        /// The sandbox policy applied before physical file-system access.<br/>
        /// 실제 파일 시스템 접근 전에 적용할 샌드박스 정책입니다.
        /// </param>
        public PhysicalIOProvider(PhysicalPath targetPath, SandboxPolicy sandboxPolicy = SandboxPolicy.AllowInternalLinks | SandboxPolicy.AllowNonLinkReparsePoints) : this(targetPath, sandboxPolicy, ServiceRegistry.Get<IFinalPathResolverService>()) { }

        // Recreate는 서비스를 다시 조회하지 않고 부모의 것을 물려받습니다.
        PhysicalIOProvider(PhysicalPath targetPath, SandboxPolicy sandboxPolicy, IFinalPathResolverService? finalPathResolver)
        {
            this.targetPath = targetPath;
            this.sandboxPolicy = sandboxPolicy;
            this.finalPathResolver = finalPathResolver;
        }

        /// <inheritdoc/>
        public IOWriteNode rootNode => new IOWriteNode(this);

        /// <summary>
        /// Gets the physical root path used by this provider.<br/>
        /// 이 프로바이더가 기준으로 사용하는 물리 루트 경로를 가져옵니다.
        /// </summary>
        public PhysicalPath targetPath { get; }

        /// <summary>
        /// Gets the sandbox policy used before physical file-system access.<br/>
        /// 실제 파일 시스템 접근 전에 사용하는 샌드박스 정책을 가져옵니다.
        /// </summary>
        public SandboxPolicy sandboxPolicy { get; }

        /// <inheritdoc/>
        public bool isIndependent => false;

        /// <inheritdoc/>
        public bool isThreadSafe => true;

        /// <inheritdoc/>
        public bool supportsSymbolicLink => true;

        readonly IFinalPathResolverService? finalPathResolver;

        /// <summary>
        /// Creates a provider rooted at the specified provider-relative path with the same <see cref="sandboxPolicy"/>.<br/>
        /// 지정된 프로바이더 기준 경로를 새 루트로 삼고 같은 <see cref="sandboxPolicy"/>를 쓰는 프로바이더를 생성합니다.
        /// </summary>
        /// <param name="path">
        /// The provider-relative path to use as the new root. The directory does not need to exist.<br/>
        /// 새 루트로 삼을 프로바이더 기준 경로입니다. 디렉터리가 없어도 됩니다.
        /// </param>
        /// <returns>
        /// A provider whose root is <paramref name="path"/>, or this provider when <paramref name="path"/> is empty.<br/>
        /// 루트가 <paramref name="path"/>인 프로바이더를 반환하며, <paramref name="path"/>가 비어 있으면 이 프로바이더를 반환합니다.
        /// </returns>
        /// <exception cref="UnauthorizedAccessException">
        /// Thrown when the new root violates <see cref="sandboxPolicy"/>, for example when it is outside <see cref="targetPath"/>.<br/>
        /// 새 루트가 <see cref="targetPath"/> 바깥에 있는 경우처럼 <see cref="sandboxPolicy"/>를 위반하는 경우 발생합니다.
        /// </exception>
        public PhysicalIOProvider Recreate(RuniPath path)
        {
            if (path.IsEmpty())
                return this;

            PhysicalPath fullPath = targetPath / path;
            ValidateSandboxPolicy(fullPath);
            return new PhysicalIOProvider(fullPath, sandboxPolicy, finalPathResolver);
        }
        IWritableIOProvider IWritableIOProvider.Recreate(RuniPath path) => Recreate(path);

        /// <inheritdoc/>
        /// <remarks>
        /// The path is combined with <see cref="targetPath"/> without applying <see cref="sandboxPolicy"/>.<br/>
        /// 경로를 <see cref="sandboxPolicy"/>를 적용하지 않고 <see cref="targetPath"/>와 결합합니다.
        /// </remarks>
        public PhysicalPath GetPhysicalPath(RuniPath path) => targetPath.Combine(path);

        /// <inheritdoc/>
        public bool IsSameTarget(IIOProvider other) => other is PhysicalIOProvider otherPhysical && targetPath == otherPhysical.targetPath && sandboxPolicy == otherPhysical.sandboxPolicy;

        /// <inheritdoc/>
        public UniTask<bool> DirectoryExists(RuniPath path, CancellationToken cancellationToken = default) => UniTask.FromResult(PhysicalPath.IsRepresentable(path) && Directory.Exists(ResolveFullPath(path)));

        /// <inheritdoc/>
        public UniTask<bool> FileExists(RuniPath path, CancellationToken cancellationToken = default) => UniTask.FromResult(PhysicalPath.IsRepresentable(path) && File.Exists(ResolveFullPath(path)));

        #region Entry
        /// <inheritdoc/>
        public UniTask<IOEntry?> GetEntry(RuniPath path, CancellationToken cancellationToken = default)
        {
            // 있을 수 없는 이름의 파일은 없는 파일과 같습니다.
            if (!PhysicalPath.IsRepresentable(path))
                return UniTask.FromResult<IOEntry?>(null);

            string fullPath = ResolveFullPath(path);
            var info = new FileInfo(fullPath);
            if (!info.Exists)
            {
                // 파일이 아니면 디렉토리인지 확인
                var dirInfo = new DirectoryInfo(fullPath);
                if (!dirInfo.Exists)
                    return UniTask.FromResult<IOEntry?>(null); // 둘 다 없으면 null

                return UniTask.FromResult<IOEntry?>(new IOEntry
                {
                    path = path,
                    metaData = new FileMetaData
                    {
                        name = dirInfo.Name,
                        creationTime = dirInfo.CreationTimeUtc,
                        lastAccessTime = dirInfo.LastAccessTimeUtc,
                        lastWriteTime = dirInfo.LastWriteTimeUtc,
                        attributes = dirInfo.Attributes
                    },
                    isDirectory = true
                });
            }

            return UniTask.FromResult<IOEntry?>(new IOEntry
            {
                path = path,
                metaData = new FileMetaData
                {
                    name = info.Name,
                    size = info.Length,
                    creationTime = info.CreationTimeUtc,
                    lastAccessTime = info.LastAccessTimeUtc,
                    lastWriteTime = info.LastWriteTimeUtc,
                    attributes = info.Attributes
                },
                isDirectory = false
            });
        }

        /// <inheritdoc/>
        public IUniTaskAsyncEnumerable<IOEntry> EnumerateEntries(RuniPath path, bool recursive, CancellationToken cancellationToken = default)
        {
            // 시작 경로는 열거를 시작하기 전에 검사해, 위반이면 호출 시점에 바로 예외를 던집니다.
            PhysicalPath fullPath = targetPath / path;
            ValidateSandboxPolicy(fullPath);

            // 열거는 반복기 안에서 시작되어 스레드 풀을 거치므로, 없는 디렉터리도 예외가 나기까지 메인 스레드로 돌아오는 프레임을 기다리게 됩니다.
            // 없는 디렉터리를 자주 열거하는 쪽(리소스 팩 등)을 위해 여기서 바로 예외를 던집니다.
            if (!Directory.Exists(fullPath.value))
                throw new DirectoryNotFoundException($"Could not find a part of the path '{fullPath}'.");

            // 생각보다 I/O가 엄청 빠름 수만개 파일도 0.2초면 끝내버림
            // 하지만 ToUniTaskAsyncEnumerable()를 쓰니까 OneDrive 같은 실제 물리 장치에 마운트된게 아닐 때 렉 생겨서 몇 ms 밖에 안되는거 스레드 풀에 보내는게 나을듯
            return EnumerateEntries(fullPath, recursive).EnumerateOnThreadPool();
        }

        // 반복기로 만들어, 다시 열거할 때마다 방문한 링크 대상 집합을 새로 시작합니다.
        IEnumerable<IOEntry> EnumerateEntries(PhysicalPath fullPath, bool recursive)
        {
            // 이번 열거에서 따라 들어간 디렉터리의 최종 경로입니다. 링크 디렉터리를 처음 만날 때 만듭니다.
            HashSet<string>? visitedFinalPaths = null;

            var enumerable = new FileSystemEnumerable<IOEntry>
            (
                fullPath.value,
                (ref FileSystemEntry entry) =>
                {
                    PhysicalPath entryFullPath = (PhysicalPath)entry.ToFullPath();
                    if (!entryFullPath.TryGetRelativePath(targetPath, out RuniPath entryPath))
                        throw CreateSandboxException(entryFullPath, targetPath);

                    return new IOEntry
                    {
                        path = entryPath,
                        metaData = new FileMetaData
                        {
                            name = entry.FileName.ToString(),
                            size = entry.IsDirectory ? null : entry.Length,
                            creationTime = entry.CreationTimeUtc.UtcDateTime,
                            lastAccessTime = entry.LastAccessTimeUtc.UtcDateTime,
                            lastWriteTime = entry.LastWriteTimeUtc.UtcDateTime,
                            attributes = entry.Attributes
                        },
                        isDirectory = entry.IsDirectory
                    };
                },
                new EnumerationOptions
                {
                    RecurseSubdirectories = recursive,
                    IgnoreInaccessible = true,
                    MatchCasing = MatchCasing.CaseSensitive,
                    MatchType = MatchType.Simple,
                    ReturnSpecialDirectories = false,
                    // 숨김·시스템 항목을 건너뛰는 기본값 대신 모든 항목을 반환하고, 숨길지는 사용하는 쪽이 정합니다.
                    AttributesToSkip = 0
                }
            )
            {
                // 시작 경로는 이미 검사했고, 따라 들어간 링크도 그 링크 항목을 여기서 검사했으므로, 항목 자신이 재분석 지점일 때만 검사합니다.
                ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                {
                    if ((entry.Attributes & FileAttributes.ReparsePoint) == 0)
                        return true;

                    try
                    {
                        ValidateSandboxPolicy((PhysicalPath)entry.ToFullPath());
                        return true;
                    }
                    catch (IOException e)
                    {
                        // 순환 링크처럼 해석할 수 없는 항목 하나 때문에 열거 전체를 끝내지 않고, 경고만 남기고 없는 것으로 칩니다.
                        // 정책을 위반한 링크(UnauthorizedAccessException)는 숨기지 않고 그대로 던집니다.
                        Debug.LogWarning($"Skipped an entry that cannot be resolved: {e.Message}");
                        return false;
                    }
                },
                ShouldRecursePredicate = (ref FileSystemEntry entry) =>
                {
                    if ((entry.Attributes & FileAttributes.ReparsePoint) == 0)
                        return true;
#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && UNITY_STANDALONE_WIN)
                    // 링크가 아닌 재분석 지점(클라우드 파일 자리 표시자 등)인 디렉터리는 경로를 바꾸지 않으므로 그냥 들어갑니다. Windows 밖에서는 재분석 지점이 곧 링크입니다.
                    if (new FileInfo(entry.ToFullPath()).LinkTarget == null)
                        return true;
#endif

                    // .NET은 링크 디렉터리 안으로도 재귀하므로, 링크가 순환하면 끝없이 들어갑니다.
                    // 그래서 링크는 이번 열거에서 처음 보는 최종 경로일 때만 따라 들어갑니다.
                    // 재귀 여부가 포함 여부보다 먼저 정해지지만, 정책을 위반한 링크는 포함 검사가 예외로 열거를 끝내므로 그 안은 열거되지 않습니다.
                    try
                    {
                        visitedFinalPaths ??= new HashSet<string>(pathComparer) { GetFinalPath(fullPath) };
                        return visitedFinalPaths.Add(GetFinalPath((PhysicalPath)entry.ToFullPath()));
                    }
                    catch (IOException)
                    {
                        // 해석할 수 없는 링크는 포함 검사에서 경고를 남기고 건너뜁니다.
                        return false;
                    }
                }
            };

            foreach (IOEntry entry in enumerable)
                yield return entry;
        }
        #endregion

        #region Read
        // 비동기 파일 API는 스레드 풀을 거쳐, 메인 스레드에서 기다리면 호출마다 다음 업데이트까지 미뤄집니다.
        // 로컬 파일 하나를 읽고 쓰는 일은 그보다 훨씬 빠르므로 바로 처리합니다.

        /// <inheritdoc cref="IIOProvider.OpenRead(RuniPath, CancellationToken)"/>
        public FileStream OpenRead(RuniPath path) => File.OpenRead(ResolveFullPath(path));
        UniTask<Stream> IIOProvider.OpenRead(RuniPath path, CancellationToken cancellationToken) => UniTask.FromResult<Stream>(OpenRead(path));

        /// <inheritdoc/>
        public UniTask<byte[]> ReadAllBytes(RuniPath path, CancellationToken cancellationToken = default) =>
            UniTask.FromResult(File.ReadAllBytes(ResolveFullPath(path)));

        /// <inheritdoc/>
        public UniTask<string> ReadAllText(RuniPath path, CancellationToken cancellationToken = default) =>
            UniTask.FromResult(File.ReadAllText(ResolveFullPath(path)));

        /// <inheritdoc/>
        public IUniTaskAsyncEnumerable<string> ReadLines(RuniPath path, CancellationToken cancellationToken = default) =>
            File.ReadLines(ResolveFullPath(path)).ToUniTaskAsyncEnumerable();
        #endregion

        #region Write
        /// <inheritdoc/>
        public UniTask CreateDirectory(RuniPath path, CancellationToken cancellationToken = default)
        {
            Directory.CreateDirectory(ResolveFullPath(path));
            return UniTask.CompletedTask;
        }

        /// <inheritdoc cref="IWritableIOProvider.OpenWrite(RuniPath, CancellationToken)"/>
        public FileStream OpenWrite(RuniPath path) => File.OpenWrite(ResolveFullPath(path));
        UniTask<Stream> IWritableIOProvider.OpenWrite(RuniPath path, CancellationToken cancellationToken) => UniTask.FromResult<Stream>(OpenWrite(path));

        /// <inheritdoc cref="IWritableIOProvider.CreateFile(RuniPath, CancellationToken)"/>
        public FileStream CreateFile(RuniPath path) => File.Create(ResolveFullPath(path));
        UniTask<Stream> IWritableIOProvider.CreateFile(RuniPath path, CancellationToken cancellationToken) => UniTask.FromResult<Stream>(CreateFile(path));

        /// <inheritdoc/>
        public UniTask WriteAllBytes(RuniPath path, byte[] bytes, CancellationToken cancellationToken = default)
        {
            File.WriteAllBytes(ResolveFullPath(path), bytes);
            return UniTask.CompletedTask;
        }

        /// <inheritdoc/>
        public UniTask WriteAllText(RuniPath path, string text, CancellationToken cancellationToken = default)
        {
            File.WriteAllText(ResolveFullPath(path), text);
            return UniTask.CompletedTask;
        }

        /// <inheritdoc/>
        public UniTask WriteLines(RuniPath path, IEnumerable<string> lines, CancellationToken cancellationToken = default)
        {
            File.WriteAllLines(ResolveFullPath(path), lines);
            return UniTask.CompletedTask;
        }
        #endregion

        /// <inheritdoc/>
        public UniTask DeleteDirectory(RuniPath path, CancellationToken cancellationToken = default)
        {
            Directory.Delete(ResolveFullPath(path), true);
            return UniTask.CompletedTask;
        }

        /// <inheritdoc/>
        public UniTask DeleteFile(RuniPath path, CancellationToken cancellationToken = default)
        {
            File.Delete(ResolveFullPath(path));
            return UniTask.CompletedTask;
        }

        /// <inheritdoc/>
        public UniTask CopyFile(RuniPath sourcePath, RuniPath destinationPath, bool overwrite = false, CancellationToken cancellationToken = default)
        {
            string source = ResolveFullPath(sourcePath);
            string destination = ResolveFullPath(destinationPath);

            File.Copy(source, destination, overwrite);
            return UniTask.CompletedTask;
        }

        /// <inheritdoc/>
        public UniTask MoveFile(RuniPath sourcePath, RuniPath destinationPath, bool overwrite = false, CancellationToken cancellationToken = default)
        {
            string source = ResolveFullPath(sourcePath);
            string destination = ResolveFullPath(destinationPath);

            File.Move(source, destination, overwrite);

            return UniTask.CompletedTask;
        }

        /// <inheritdoc/>
        public UniTask MoveDirectory(RuniPath sourcePath, RuniPath destinationPath, CancellationToken cancellationToken = default)
        {
            Directory.Move(ResolveFullPath(sourcePath), ResolveFullPath(destinationPath));
            return UniTask.CompletedTask;
        }

        /// <remarks>
        /// The link stores <paramref name="target"/> as a path relative to the directory containing the link, so it stays valid when that directory is moved together with its target.<br/>
        /// On Windows, creating a symbolic link requires administrator rights or Developer Mode.
        /// <br/><br/>
        /// 링크에는 <paramref name="target"/>을 링크가 있는 디렉터리 기준 상대 경로로 저장하므로, 그 디렉터리를 대상과 함께 옮겨도 링크가 유지됩니다.<br/>
        /// Windows에서 심볼릭 링크를 만들려면 관리자 권한이나 개발자 모드가 필요합니다.
        /// </remarks>
        /// <inheritdoc/>
        public UniTask CreateSymbolicLink(RuniPath path, RuniPath target, bool isDirectory, CancellationToken cancellationToken = default)
        {
            string linkPath = ResolveFullPath(path);
            string relativeTarget = Path.GetRelativePath(Path.GetDirectoryName(linkPath)!, ResolveFullPath(target));

            if (isDirectory)
                Directory.CreateSymbolicLink(linkPath, relativeTarget);
            else
                File.CreateSymbolicLink(linkPath, relativeTarget);

            return UniTask.CompletedTask;
        }

        void IDisposable.Dispose() { }
    }
}
