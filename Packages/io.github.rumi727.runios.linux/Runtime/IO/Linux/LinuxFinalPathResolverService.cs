#nullable enable
using RuniOS.Resource;
using RuniOS.Services;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;

namespace RuniOS.IO.Linux
{
    /// <summary>
    /// Resolves final paths by opening the path and reading the link of its file descriptor under <c>/proc/self/fd</c>.<br/>
    /// 경로를 열고 <c>/proc/self/fd</c> 아래 파일 설명자의 링크를 읽어 최종 경로를 해석합니다.
    /// </summary>
    public sealed unsafe partial class LinuxFinalPathResolverService : IFinalPathResolverService
    {
        const int pathOnlyFlag = 0x200000; // O_PATH
        const int closeOnExecFlag = 0x80000; // O_CLOEXEC
        const int maxPathLength = 4096; // PATH_MAX

        LinuxFinalPathResolverService() { }

        /// <summary>
        /// Gets the Linux final path resolver service instance.<br/>
        /// Linux 최종 경로 해석 서비스 인스턴스를 가져옵니다.
        /// </summary>
        public static LinuxFinalPathResolverService instance { get; } = new();

        /// <summary>
        /// Gets the identifier of the Linux final path resolver service.<br/>
        /// Linux 최종 경로 해석 서비스의 식별자를 가져옵니다.
        /// </summary>
        public static readonly Identifier id = new Identifier("runios", "final-path-resolver/linux");
        Identifier IService.id => id;

        /// <inheritdoc cref="IFinalPathResolverService.TryResolve"/>
        /// <remarks>
        /// This takes three system calls (<c>open</c> with <c>O_PATH</c>, <c>readlink</c>, <c>close</c>) regardless of the depth of the path.<br/>
        /// 경로 깊이와 상관없이 시스템 콜 3번(<c>O_PATH</c>로 <c>open</c>, <c>readlink</c>, <c>close</c>)으로 해석합니다.
        /// </remarks>
        public static bool TryResolve(string path, [NotNullWhen(true)] out string? finalPath)
        {
            finalPath = null;

            // O_PATH는 내용을 읽을 권한 없이 위치만 가리키는 설명자를 열고, 링크는 끝까지 따라갑니다.
            int fd = Native.open(path, pathOnlyFlag | closeOnExecFlag);
            if (fd < 0)
                return false;

            try
            {
                ReadOnlySpan<byte> prefix = "/proc/self/fd/"u8;
                byte* linkPath = stackalloc byte[32];
                var linkPathSpan = new Span<byte>(linkPath, 32);

                prefix.CopyTo(linkPathSpan);
                if (!fd.TryFormat(linkPathSpan.Slice(prefix.Length, linkPathSpan.Length - prefix.Length - 1), out int written))
                    return false;
                linkPath[prefix.Length + written] = 0;

                byte* buffer = stackalloc byte[maxPathLength];
                nint length = Native.readlink(linkPath, buffer, maxPathLength);

                // 버퍼를 가득 채웠으면 잘렸을 수 있고, '/'로 시작하지 않으면 파일 시스템 경로가 아닙니다.
                if (length <= 0 || length >= maxPathLength || buffer[0] != (byte)'/')
                    return false;

                finalPath = Encoding.UTF8.GetString(buffer, (int)length);
                return true;
            }
            finally
            {
                Native.close(fd);
            }
        }

        bool IFinalPathResolverService.TryResolve(string path, [NotNullWhen(true)] out string? finalPath) => TryResolve(path, out finalPath);

#if UNITY_EDITOR_LINUX || !UNITY_EDITOR
        [UnityEngine.Scripting.Preserve]
        [Unity.Scripting.LifecycleManagement.OnAssemblyLoaded]
        static void OnAssemblyLoaded() => ServiceRegistry.Register(instance);

        [UnityEngine.Scripting.Preserve]
        [Unity.Scripting.LifecycleManagement.OnAssemblyUnloading]
        static void OnAssemblyUnloading() => ServiceRegistry.Unregister(instance);
#endif

        // ReSharper disable InconsistentNaming
        static partial class Native
        {
            [LibraryImport("libc", StringMarshalling = StringMarshalling.Utf8)]
            public static partial int open(string path, int flags);

            [LibraryImport("libc")]
            public static partial nint readlink(byte* path, byte* buffer, nint bufferSize);

            [LibraryImport("libc")]
            public static partial int close(int fd);
        }
    }
}
