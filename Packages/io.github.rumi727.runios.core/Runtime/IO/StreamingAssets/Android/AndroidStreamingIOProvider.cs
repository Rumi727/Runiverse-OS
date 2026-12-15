#nullable enable
using Cysharp.Threading.Tasks;
using RuniOS.Linq.Async;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.Android;

namespace RuniOS.IO
{
    /// <summary>
    /// Provides read-only access to Android streaming assets through the <see cref="IIOProvider"/> API.<br/>
    /// The provider uses Android <c>AssetManager</c> to open assets and enumerate asset directories.
    /// <br/><br/>
    /// Android StreamingAssets에 대한 읽기 전용 접근을 <see cref="IIOProvider"/> API로 제공합니다.<br/>
    /// 내부적으로 Android <c>AssetManager</c>를 사용해 에셋을 열고 에셋 디렉터리를 열거합니다.
    /// </summary>
    public class AndroidStreamingIOProvider : IIOProvider
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            _assetManager = null;
            if (Application.platform != RuntimePlatform.Android)
                return;

            AndroidJavaObject? currentActivity = AndroidApplication.currentActivity;
            if (currentActivity == null)
                return;

            _assetManager = currentActivity.Call<AndroidJavaObject>("getAssets");
        }

        static AndroidJavaObject? _assetManager;
        static AndroidJavaObject assetManager => _assetManager ??= CreateAssetManager();

        static AndroidJavaObject CreateAssetManager()
        {
            if (Application.platform != RuntimePlatform.Android)
                throw new PlatformNotSupportedException($"{nameof(AndroidStreamingIOProvider)} can only run on Android.");

            AndroidJavaObject? currentActivity = AndroidApplication.currentActivity;
            if (currentActivity == null)
                throw new InvalidOperationException("Unable to resolve Android currentActivity.");

            AndroidJavaObject? manager = currentActivity.Call<AndroidJavaObject>("getAssets");
            return manager ?? throw new InvalidOperationException("Unable to resolve Android AssetManager.");
        }

        /// <inheritdoc/>
        public IONode rootNode => new IONode(this);

        /// <inheritdoc/>
        public bool isIndependent => false;

        /// <summary>
        /// Gets the asset directory used as this provider's root. An empty path means the root of the streaming assets.<br/>
        /// 이 프로바이더의 루트로 쓰는 에셋 디렉터리를 가져옵니다. 빈 경로는 StreamingAssets의 루트를 뜻합니다.
        /// </summary>
        public RuniPath rootPath { get; }



        /// <summary>
        /// Initializes a new <see cref="AndroidStreamingIOProvider"/> instance rooted at the streaming assets root.<br/>
        /// StreamingAssets의 루트를 루트로 삼는 새 <see cref="AndroidStreamingIOProvider"/> 인스턴스를 초기화합니다.
        /// </summary>
        public AndroidStreamingIOProvider() { }

        /// <summary>
        /// Initializes a new <see cref="AndroidStreamingIOProvider"/> instance rooted at the specified asset directory.<br/>
        /// 지정된 에셋 디렉터리를 루트로 삼는 새 <see cref="AndroidStreamingIOProvider"/> 인스턴스를 초기화합니다.
        /// </summary>
        /// <param name="rootPath">
        /// The asset directory to use as the root, relative to the streaming assets root.<br/>
        /// 루트로 삼을 에셋 디렉터리이며, StreamingAssets 루트를 기준으로 합니다.
        /// </param>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="rootPath"/> points outside the streaming assets root.<br/>
        /// <paramref name="rootPath"/>가 StreamingAssets 루트 바깥을 가리키는 경우 발생합니다.
        /// </exception>
        public AndroidStreamingIOProvider(RuniPath rootPath)
        {
            ThrowIfOutsideRoot(rootPath);
            this.rootPath = rootPath;
        }



        /// <inheritdoc/>
        /// <remarks>
        /// The directory does not need to exist.<br/>
        /// 디렉터리가 없어도 됩니다.
        /// </remarks>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="path"/> points outside the root.<br/>
        /// <paramref name="path"/>가 루트 바깥을 가리키는 경우 발생합니다.
        /// </exception>
        public IIOProvider Recreate(RuniPath path)
        {
            if (path.IsEmpty())
                return this;

            ThrowIfOutsideRoot(path);
            return new AndroidStreamingIOProvider(rootPath / path);
        }

        /// <inheritdoc/>
        public bool IsSameTarget(IIOProvider other) => other is AndroidStreamingIOProvider otherAndroid && rootPath == otherAndroid.rootPath;

        /// <summary>
        /// Determines whether an Android streaming asset directory exists at the specified provider-relative path.<br/>
        /// 지정된 프로바이더 기준 경로에 Android StreamingAssets 디렉터리가 있는지 확인합니다.
        /// </summary>
        /// <param name="path">
        /// The provider-relative directory path to inspect.<br/>
        /// 확인할 프로바이더 기준 디렉터리 경로입니다.
        /// </param>
        /// <param name="cancellationToken">
        /// The cancellation token used to cancel the operation.<br/>
        /// 작업을 취소하는 데 사용되는 취소 토큰입니다.
        /// </param>
        /// <returns>
        /// When the asynchronous operation completes, returns <see langword="true"/> if the directory exists; otherwise, <see langword="false"/>.<br/>
        /// 비동기 작업이 완료되면 디렉터리가 있으면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public UniTask<bool> DirectoryExists(RuniPath path, CancellationToken cancellationToken = default) => UniTask.RunOnThreadPool(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            string assetPath = ToAssetPath(path);
            return assetPath.Length == 0 || ListAssets(assetPath).Length > 0;
        }, cancellationToken: cancellationToken);

        /// <summary>
        /// Determines whether an Android streaming asset file exists at the specified provider-relative path.<br/>
        /// 지정된 프로바이더 기준 경로에 Android StreamingAssets 파일이 있는지 확인합니다.
        /// </summary>
        /// <param name="path">
        /// The provider-relative file path to inspect.<br/>
        /// 확인할 프로바이더 기준 파일 경로입니다.
        /// </param>
        /// <param name="cancellationToken">
        /// The cancellation token used to cancel the operation.<br/>
        /// 작업을 취소하는 데 사용되는 취소 토큰입니다.
        /// </param>
        /// <returns>
        /// When the asynchronous operation completes, returns <see langword="true"/> if the file exists; otherwise, <see langword="false"/>.<br/>
        /// 비동기 작업이 완료되면 파일이 있으면 <see langword="true"/>를 반환하고, 그렇지 않으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        public UniTask<bool> FileExists(RuniPath path, CancellationToken cancellationToken = default) => UniTask.RunOnThreadPool(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return FileExists(ToAssetPath(path));
        }, cancellationToken: cancellationToken);

        #region Entry
        /// <inheritdoc/>
        public UniTask<IOEntry?> GetEntry(RuniPath path, CancellationToken cancellationToken = default) => UniTask.RunOnThreadPool(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            string relativePath = ToAssetPath(path);
            string[] children = ListAssets(relativePath);
            string name = path.GetFileName();

            if (relativePath.Length == 0 || children.Length > 0)
            {
                return new IOEntry
                {
                    path = path,
                    metaData = new FileMetaData
                    {
                        name = name,
                        attributes = FileAttributes.Directory | FileAttributes.ReadOnly
                    },
                    isDirectory = true
                };
            }

            if (!FileExists(relativePath))
                return (IOEntry?)null;

            return new IOEntry
            {
                path = path,
                metaData = new FileMetaData
                {
                    name = name,
                    size = TryGetFileSize(relativePath),
                    attributes = FileAttributes.ReadOnly
                },
                isDirectory = false
            };
        }, cancellationToken: cancellationToken);

        /// <inheritdoc/>
        public IUniTaskAsyncEnumerable<IOEntry> EnumerateEntries(RuniPath path, bool recursive, CancellationToken cancellationToken = default)
        {
            // 열거는 나중에 스레드 풀에서 시작되므로, 루트 바깥 경로는 여기서 바로 거부합니다.
            ThrowIfOutsideRoot(path);
            return Enumerate(rootPath, path, recursive, cancellationToken).EnumerateOnThreadPool(cancellationToken: cancellationToken);

            static IEnumerable<IOEntry> Enumerate(RuniPath rootPath, RuniPath path, bool recursive, CancellationToken cancellationToken)
            {
                string[] rootItems = ListAssets((rootPath / path).value);
                if (rootItems.Length <= 0)
                    yield break;

                Queue<(RuniPath path, string[] items)> queue = new Queue<(RuniPath path, string[] items)>();
                queue.Enqueue((path, rootItems));

                while (queue.Count > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    (RuniPath currentPath, string[] items) = queue.Dequeue();

                    foreach (string item in items)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        RuniPath entryPath = currentPath / item;
                        string assetPath = (rootPath / entryPath).value;
                        string[] childItems = ListAssets(assetPath);
                        bool isDirectory = childItems.Length > 0;

                        IOEntry entry;
                        if (isDirectory)
                        {
                            entry = new IOEntry
                            {
                                path = entryPath,
                                metaData = new FileMetaData
                                {
                                    name = item,
                                    attributes = FileAttributes.Directory | FileAttributes.ReadOnly
                                },
                                isDirectory = true
                            };
                        }
                        else
                        {
                            entry = new IOEntry
                            {
                                path = entryPath,
                                metaData = new FileMetaData
                                {
                                    name = item,
                                    size = TryGetFileSize(assetPath),
                                    attributes = FileAttributes.ReadOnly
                                },
                                isDirectory = false
                            };
                        }

                        yield return entry;

                        if (recursive && isDirectory)
                            queue.Enqueue((entryPath, childItems));
                    }
                }
            }
        }
        #endregion

        #region Read
        /// <inheritdoc/>
        public UniTask<Stream> OpenRead(RuniPath path, CancellationToken cancellationToken = default) => UniTask.RunOnThreadPool<Stream>(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            string relativePath = ToAssetPath(path);
            if (!TryOpenAsset(relativePath, out AndroidJavaObject? inputStream) || inputStream == null)
                throw new FileNotFoundException($"Streaming asset not found: '{relativePath}'.", relativePath);

            return new AndroidAssetStream(inputStream, TryGetFileSize(relativePath));
        }, cancellationToken: cancellationToken);
        #endregion

        // AssetManager에 넘길 경로입니다. 에셋에는 루트 바깥이라는 개념이 없으므로, 맨 앞의 ".."은 넘기기 전에 거부합니다.
        string ToAssetPath(RuniPath path)
        {
            ThrowIfOutsideRoot(path);
            return (rootPath / path).value;
        }

        static void ThrowIfOutsideRoot(RuniPath path)
        {
            if (path.IsOutsideRoot())
                throw new ArgumentException($"The path '{path}' points outside the root.", nameof(path));
        }

        static void EnsureJniThreadAttached() => AndroidJNI.AttachCurrentThread();

        static string[] ListAssets(string relativePath)
        {
            EnsureJniThreadAttached();
            return assetManager.Call<string[]>("list", relativePath) ?? [];
        }

        static bool TryOpenAsset(string relativePath, out AndroidJavaObject? stream)
        {
            EnsureJniThreadAttached();
            try
            {
                stream = assetManager.Call<AndroidJavaObject>("open", relativePath);
                return stream != null;
            }
            catch (AndroidJavaException exception) when (IsMissingAssetError(exception))
            {
                stream = null;
                return false;
            }
        }

        static bool FileExists(string relativePath)
        {
            if (!TryOpenAsset(relativePath, out AndroidJavaObject? stream) || stream == null)
                return false;

            EnsureJniThreadAttached();
            stream.Call("close");
            stream.Dispose();
            return true;
        }

        static long? TryGetFileSize(string relativePath)
        {
            EnsureJniThreadAttached();
            try
            {
                using AndroidJavaObject? fileDescriptor = assetManager.Call<AndroidJavaObject>("openFd", relativePath);
                return fileDescriptor?.Call<long>("getLength");
            }
            catch (AndroidJavaException exception) when (IsAssetFdUnsupportedError(exception))
            {
                return null;
            }
        }

        static bool IsMissingAssetError(AndroidJavaException exception)
        {
            string message = exception.Message;
            return message.Contains("FileNotFoundException", StringComparison.Ordinal) ||
                message.Contains("No such file", StringComparison.OrdinalIgnoreCase);
        }

        static bool IsAssetFdUnsupportedError(AndroidJavaException exception)
        {
            string message = exception.Message;
            return message.Contains("FileNotFoundException", StringComparison.Ordinal) ||
                message.Contains("can not be opened as a file descriptor", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("probably compressed", StringComparison.OrdinalIgnoreCase);
        }

        sealed class AndroidAssetStream(AndroidJavaObject javaInputStream, long? length) : Stream
        {
            long _position;
            bool _disposed;

            public override bool CanRead => !_disposed;
            public override bool CanSeek => false;
            public override bool CanWrite => false;

            public override long Length => length ?? throw new NotSupportedException("Length is not available for this Android asset stream.");

            public override long Position
            {
                get => _position;
                set => throw new NotSupportedException();
            }

            public override void Flush() { }

            public override int Read(byte[] buffer, int offset, int count)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                ArgumentNullException.ThrowIfNull(buffer);
                if (offset < 0)
                    throw new ArgumentOutOfRangeException(nameof(offset));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));

                if (offset + count > buffer.Length)
                    throw new ArgumentException("The sum of offset and count is larger than the buffer length.");

                if (count == 0)
                    return 0;

                EnsureJniThreadAttached();
                int bytesRead = javaInputStream.Call<int>("read", buffer, offset, count);
                if (bytesRead < 0)
                    return 0;

                _position += bytesRead;
                return bytesRead;
            }

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            protected override void Dispose(bool disposing)
            {
                if (_disposed)
                    return;

                if (disposing)
                {
                    EnsureJniThreadAttached();
                    javaInputStream.Call("close");
                    javaInputStream.Dispose();
                }

                _disposed = true;
                base.Dispose(disposing);
            }
        }

        void IDisposable.Dispose() { }
    }
}
