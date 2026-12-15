#nullable enable
using RuniOS.Resource;
using RuniOS.Services;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace RuniOS.IO.Windows
{
    /// <summary>
    /// Resolves final paths by opening a handle to the path and asking Windows for the final path of that handle.<br/>
    /// 경로의 핸들을 열고 그 핸들의 최종 경로를 Windows에 물어 최종 경로를 해석합니다.
    /// </summary>
    public sealed unsafe partial class WindowsFinalPathResolverService : IFinalPathResolverService
    {
        const uint shareAll = 0x1 | 0x2 | 0x4; // FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE
        const uint openExisting = 3; // OPEN_EXISTING
        const uint backupSemanticsFlag = 0x02000000; // FILE_FLAG_BACKUP_SEMANTICS, 디렉터리 핸들을 열 때 필요
        const uint normalizedDosName = 0; // FILE_NAME_NORMALIZED | VOLUME_NAME_DOS
        const int stackBufferLength = 1024;

        WindowsFinalPathResolverService() { }

        /// <summary>
        /// Gets the Windows final path resolver service instance.<br/>
        /// Windows 최종 경로 해석 서비스 인스턴스를 가져옵니다.
        /// </summary>
        public static WindowsFinalPathResolverService instance { get; } = new();

        /// <summary>
        /// Gets the identifier of the Windows final path resolver service.<br/>
        /// Windows 최종 경로 해석 서비스의 식별자를 가져옵니다.
        /// </summary>
        public static readonly Identifier id = new Identifier("runios", "final-path-resolver/windows");
        Identifier IService.id => id;

        /// <inheritdoc cref="IFinalPathResolverService.TryResolve"/>
        /// <remarks>
        /// Symbolic links, junctions, and mount points are resolved; other reparse points, such as cloud file placeholders, keep their path.<br/>
        /// The <c>\\?\</c> prefix is removed from drive and UNC paths. Volume GUID paths keep it.
        /// <br/><br/>
        /// 심볼릭 링크, 정션, 마운트 지점은 해석하고, 클라우드 파일 자리 표시자 같은 그 밖의 재분석 지점은 경로를 그대로 둡니다.<br/>
        /// 드라이브 경로와 UNC 경로에서는 <c>\\?\</c> 접두사를 제거합니다. 볼륨 GUID 경로는 그대로 둡니다.
        /// </remarks>
        public static bool TryResolve(string path, [NotNullWhen(true)] out string? finalPath)
        {
            finalPath = null;

            // 접근 권한 없이(0) 열어 위치만 가리키는 핸들을 얻습니다. 링크는 끝까지 따라갑니다.
            nint handle = Native.CreateFileW(path, 0, shareAll, 0, openExisting, backupSemanticsFlag, 0);
            if (handle == -1)
                return false;

            try
            {
                char* stackBuffer = stackalloc char[stackBufferLength];
                uint length = Native.GetFinalPathNameByHandleW(handle, stackBuffer, stackBufferLength, normalizedDosName);
                if (length == 0)
                    return false;

                if (length < stackBufferLength)
                {
                    finalPath = RemovePrefix(new ReadOnlySpan<char>(stackBuffer, (int)length));
                    return true;
                }

                // 버퍼가 모자라면 필요한 길이(널 문자 포함)를 돌려주므로, 드문 긴 경로만 힙에 다시 받습니다.
                char[] heapBuffer = new char[length];
                fixed (char* heapPointer = heapBuffer)
                {
                    length = Native.GetFinalPathNameByHandleW(handle, heapPointer, (uint)heapBuffer.Length, normalizedDosName);
                    if (length == 0 || length >= heapBuffer.Length)
                        return false;
                }

                finalPath = RemovePrefix(heapBuffer.AsSpan(0, (int)length));
                return true;
            }
            finally
            {
                Native.CloseHandle(handle);
            }
        }

        bool IFinalPathResolverService.TryResolve(string path, [NotNullWhen(true)] out string? finalPath) => TryResolve(path, out finalPath);

        static string RemovePrefix(ReadOnlySpan<char> path)
        {
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
                return string.Concat(@"\\", path.Slice(8));
            if (path.Length >= 6 && path.StartsWith(@"\\?\", StringComparison.Ordinal) && path[5] == ':')
                return path.Slice(4).ToString();

            return path.ToString();
        }

#if UNITY_EDITOR_WIN || !UNITY_EDITOR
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
            [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
            public static partial nint CreateFileW(string fileName, uint desiredAccess, uint shareMode, nint securityAttributes, uint creationDisposition, uint flagsAndAttributes, nint templateFile);

            [LibraryImport("kernel32.dll")]
            public static partial uint GetFinalPathNameByHandleW(nint file, char* filePath, uint filePathLength, uint flags);

            [LibraryImport("kernel32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static partial bool CloseHandle(nint handle);
        }
    }
}
