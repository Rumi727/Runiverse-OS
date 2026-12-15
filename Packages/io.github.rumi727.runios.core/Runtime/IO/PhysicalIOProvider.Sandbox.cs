#nullable enable
using System.Diagnostics.CodeAnalysis;
using System.IO;

namespace RuniOS.IO
{
    public partial class PhysicalIOProvider
    {
        // 운영체제가 따라가는 링크 수의 상한(Linux의 MAXSYMLINKS)과 맞춥니다.
        const int maxFollowedLinks = 40;

#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && UNITY_STANDALONE_WIN)
        const StringComparison pathComparison = StringComparison.OrdinalIgnoreCase;
        static readonly StringComparer pathComparer = StringComparer.OrdinalIgnoreCase;
#else
        const StringComparison pathComparison = StringComparison.Ordinal;
        static readonly StringComparer pathComparer = StringComparer.Ordinal;
#endif



        /// <summary>
        /// Combines <paramref name="path"/> with <see cref="targetPath"/> and validates the result against the configured sandbox policy.<br/>
        /// <paramref name="path"/>를 <see cref="targetPath"/>와 결합하고 설정된 샌드박스 정책으로 결과를 검증합니다.
        /// </summary>
        /// <param name="path">
        /// The provider-relative path to resolve.<br/>
        /// 해석할 프로바이더 기준 경로입니다.
        /// </param>
        /// <returns>
        /// The normalized physical path used for the file-system operation.<br/>
        /// 파일 시스템 작업에 사용할 정규화된 물리 경로를 반환합니다.
        /// </returns>
        /// <exception cref="UnauthorizedAccessException">
        /// Thrown when the resolved path violates the configured sandbox policy.<br/>
        /// 해석된 경로가 설정된 샌드박스 정책을 위반한 경우 발생합니다.
        /// </exception>
        string ResolveFullPath(RuniPath path)
        {
            PhysicalPath fullPath = targetPath / path;
            ValidateSandboxPolicy(fullPath);
            return fullPath.value;
        }

        /// <summary>
        /// Applies the configured sandbox policy to the specified path.<br/>
        /// The path is judged by its final location, resolved the same way the operating system resolves it.
        /// <br/><br/>
        /// 지정된 경로에 설정된 샌드박스 정책을 적용합니다.<br/>
        /// 경로는 운영체제가 해석하는 것과 같은 방식으로 해석한 최종 위치로 판정합니다.
        /// </summary>
        /// <param name="fullPath">
        /// The physical path to validate.<br/>
        /// 검증할 물리 경로입니다.
        /// </param>
        /// <exception cref="UnauthorizedAccessException">
        /// Thrown when the path violates the configured sandbox policy.<br/>
        /// 경로가 설정된 샌드박스 정책을 위반한 경우 발생합니다.
        /// </exception>
        /// <exception cref="IOException">
        /// Thrown when resolving the path follows too many links.<br/>
        /// 경로를 해석하다 링크를 너무 많이 따라간 경우 발생합니다.
        /// </exception>
        void ValidateSandboxPolicy(PhysicalPath fullPath)
        {
            if ((sandboxPolicy & SandboxPolicy.Unrestricted) != 0)
                return;

            if (!fullPath.TryGetRelativePath(targetPath, out RuniPath relativePath))
                throw CreateSandboxException(fullPath, targetPath);

            string finalRootPath = GetFinalRootPath();
            string finalPath;
            bool hasLink;
            bool hasNonLinkReparsePoint;

            // 서비스는 최종 경로만 알려 주므로, 링크가 아닌 재분석 지점을 차단해야 할 때는 이름마다 확인하는 직접 해석을 씁니다.
            if ((sandboxPolicy & SandboxPolicy.AllowNonLinkReparsePoints) != 0 && TryResolveWithService(fullPath.value, out string? serviceFinalPath))
            {
                finalPath = serviceFinalPath;
                hasLink = !IsSamePath(finalPath, finalRootPath, relativePath.value);
                hasNonLinkReparsePoint = false;
            }
            else
                finalPath = ResolveFinalPath(finalRootPath, relativePath.value, out hasLink, out hasNonLinkReparsePoint);

            if (hasNonLinkReparsePoint && (sandboxPolicy & SandboxPolicy.AllowNonLinkReparsePoints) == 0)
                throw CreateReparsePointException(fullPath);
            if (hasLink && (sandboxPolicy & SandboxPolicy.AllowInternalLinks) == 0)
                throw CreateReparsePointException(fullPath);
            if (!IsSameOrUnder(finalPath, finalRootPath))
                throw CreateSandboxException((PhysicalPath)finalPath, targetPath);
        }

        /// <summary>
        /// Resolves <paramref name="path"/> with <see cref="IFinalPathResolverService"/>, including a path whose last name does not exist yet.<br/>
        /// <paramref name="path"/>를 <see cref="IFinalPathResolverService"/>로 해석하며, 마지막 이름이 아직 없는 경로도 해석합니다.
        /// </summary>
        bool TryResolveWithService(string path, [NotNullWhen(true)] out string? finalPath)
        {
            finalPath = null;
            if (finalPathResolver == null)
                return false;
            if (finalPathResolver.TryResolve(path, out finalPath))
                return true;

            // 존재 확인은 없는 파일을 찾는 경우가 많으므로, 마지막 이름만 없으면 부모를 해석해 이름을 이어 붙입니다.
            // 마지막 이름이 있는데 실패했다면 대상이 없는 링크일 수 있으므로 직접 해석에 맡깁니다.
            if (new FileInfo(path).Attributes != (FileAttributes)(-1))
                return false;

            string? parentPath = Path.GetDirectoryName(path);
            if (parentPath == null || !finalPathResolver.TryResolve(parentPath, out string? finalParentPath))
                return false;

            finalPath = Path.Join(finalParentPath, Path.GetFileName(path.AsSpan()));
            return true;
        }

        /// <summary>
        /// Gets the final path of <paramref name="fullPath"/> without applying the sandbox policy.<br/>
        /// 샌드박스 정책을 적용하지 않고 <paramref name="fullPath"/>의 최종 경로를 가져옵니다.
        /// </summary>
        /// <param name="fullPath">
        /// A physical path under <see cref="targetPath"/>.<br/>
        /// <see cref="targetPath"/> 아래의 물리 경로입니다.
        /// </param>
        string GetFinalPath(PhysicalPath fullPath)
        {
            if (TryResolveWithService(fullPath.value, out string? finalPath))
                return finalPath;

            fullPath.TryGetRelativePath(targetPath, out RuniPath relativePath);
            return ResolveFinalPath(GetFinalRootPath(), relativePath.value, out _, out _);
        }

        /// <summary>
        /// Gets the final path of <see cref="targetPath"/>, resolving it on first use.<br/>
        /// <see cref="targetPath"/>의 최종 경로를 가져오며, 처음 사용할 때 해석합니다.
        /// </summary>
        string GetFinalRootPath()
        {
            string? finalRootPath = _finalRootPath;
            if (finalRootPath != null)
                return finalRootPath;

            if (finalPathResolver == null || !finalPathResolver.TryResolve(targetPath.value, out finalRootPath))
            {
                string rootPath = targetPath.GetPathRoot();
                finalRootPath = ResolveFinalPath(rootPath, targetPath.value.Substring(rootPath.Length), out _, out _);
            }

            // 여러 스레드가 같은 값을 계산해 넣을 뿐이고 참조 쓰기는 원자적이므로 잠그지 않습니다.
            _finalRootPath = finalRootPath;
            return finalRootPath;
        }
        string? _finalRootPath;

        /// <summary>
        /// Resolves the links in <paramref name="relativePath"/> under <paramref name="finalPath"/> one name at a time, the same way the operating system does.<br/>
        /// Names that do not exist are appended as they are, because nothing below them can be a link.
        /// <br/><br/>
        /// <paramref name="finalPath"/> 아래의 <paramref name="relativePath"/>에 있는 링크를 운영체제와 같은 방식으로 이름 하나씩 해석합니다.<br/>
        /// 없는 이름 아래에는 링크가 있을 수 없으므로 없는 이름은 그대로 이어 붙입니다.
        /// </summary>
        /// <param name="finalPath">
        /// The path to start from. It must contain no links.<br/>
        /// 해석을 시작할 경로입니다. 링크가 없어야 합니다.
        /// </param>
        /// <param name="relativePath">
        /// The names to resolve under <paramref name="finalPath"/>, separated by either directory separator.<br/>
        /// <paramref name="finalPath"/> 아래에서 해석할, 디렉터리 구분자로 나뉜 이름들입니다.
        /// </param>
        /// <param name="hasLink">
        /// Whether a symbolic link or junction was followed.<br/>
        /// 심볼릭 링크나 정션을 따라갔는지 여부입니다.
        /// </param>
        /// <param name="hasNonLinkReparsePoint">
        /// Whether a reparse point that does not redirect the path was passed.<br/>
        /// 경로를 바꾸지 않는 재분석 지점을 지났는지 여부입니다.
        /// </param>
        /// <returns>
        /// The final path.<br/>
        /// 최종 경로를 반환합니다.
        /// </returns>
        /// <exception cref="IOException">
        /// Thrown when more than 40 links are followed.<br/>
        /// 링크를 40개보다 많이 따라간 경우 발생합니다.
        /// </exception>
        static string ResolveFinalPath(string finalPath, string relativePath, out bool hasLink, out bool hasNonLinkReparsePoint)
        {
            hasLink = false;
            hasNonLinkReparsePoint = false;

            string pending = relativePath;
            int index = 0;
            int followedLinks = 0;
            bool exists = true;

            while (TryGetNextName(pending, ref index, out ReadOnlySpan<char> name))
            {
                if (name is ".")
                    continue;
                if (name is "..")
                {
                    // finalPath에는 링크가 없으므로 이름을 하나 지우면 실제 부모입니다. 부모는 다시 있을 수 있으므로 존재 여부를 다시 확인합니다.
                    finalPath = Path.GetDirectoryName(finalPath) ?? finalPath;
                    exists = true;
                    continue;
                }

                string candidate = Path.Join(finalPath, name);
                if (!exists)
                {
                    finalPath = candidate;
                    continue;
                }

                // finalPath에 링크가 없으므로 이 조회는 마지막 이름 하나만 확인합니다. 없는 경로는 -1을 반환합니다.
                var info = new FileInfo(candidate);
                FileAttributes attributes = info.Attributes;
                if (attributes == (FileAttributes)(-1))
                {
                    exists = false;
                    finalPath = candidate;
                    continue;
                }

                if ((attributes & FileAttributes.ReparsePoint) == 0)
                {
                    finalPath = candidate;
                    continue;
                }

                // 링크가 아닌 재분석 지점(클라우드 파일 자리 표시자, WOF 압축 파일 등)은 대상이 없으며 경로를 바꾸지 않습니다.
                string? linkTarget = info.LinkTarget;
                if (linkTarget == null)
                {
                    hasNonLinkReparsePoint = true;
                    finalPath = candidate;
                    continue;
                }

                if (++followedLinks > maxFollowedLinks)
                    throw new IOException($"Too many levels of symbolic links: '{candidate}'.");

                hasLink = true;

                // 링크는 드물므로, 대상과 남은 이름을 이어 붙인 문자열을 새로 만들어 이어서 해석합니다.
                ReadOnlySpan<char> rest = pending.AsSpan(index);
#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && UNITY_STANDALONE_WIN)
                // Windows는 대상의 ".."을 링크를 따라가기 전에 문자열로 정리하므로, 링크가 있는 디렉터리 기준 전체 경로로 정규화합니다.
                string linkFullPath = Path.GetFullPath(Path.IsPathRooted(linkTarget) ? RemoveWindowsPathPrefix(linkTarget) : Path.Join(finalPath, linkTarget));
                int linkRootLength = Path.GetPathRoot(linkFullPath.AsSpan()).Length;

                finalPath = linkFullPath.Substring(0, linkRootLength);
                pending = string.Concat(linkFullPath.AsSpan(linkRootLength), "/", rest);
#else
                if (Path.IsPathRooted(linkTarget))
                {
                    int rootLength = Path.GetPathRoot(linkTarget.AsSpan()).Length;

                    finalPath = linkTarget.Substring(0, rootLength);
                    pending = string.Concat(linkTarget.AsSpan(rootLength), "/", rest);
                }
                else
                    pending = string.Concat(linkTarget, "/", rest);
#endif

                index = 0;
            }

            return finalPath;
        }

        /// <summary>
        /// Reads the next name of <paramref name="path"/> from <paramref name="index"/>, skipping empty names.<br/>
        /// <paramref name="path"/>의 다음 이름을 <paramref name="index"/>부터 읽으며, 빈 이름은 건너뜁니다.
        /// </summary>
        static bool TryGetNextName(string path, ref int index, out ReadOnlySpan<char> name)
        {
            while (index < path.Length && IsDirectorySeparator(path[index]))
                index++;

            int start = index;
            while (index < path.Length && !IsDirectorySeparator(path[index]))
                index++;

            name = path.AsSpan(start, index - start);
            return name.Length > 0;
        }

        /// <summary>
        /// Removes the <c>\\?\</c> prefix from a Windows drive or UNC path.<br/>
        /// Other prefixed paths, such as volume GUID paths, are returned unchanged.
        /// <br/><br/>
        /// Windows 드라이브 경로나 UNC 경로에서 <c>\\?\</c> 접두사를 제거합니다.<br/>
        /// 볼륨 GUID 경로처럼 그 밖의 접두사 경로는 그대로 반환합니다.
        /// </summary>
        static string RemoveWindowsPathPrefix(string path)
        {
            const string prefix = @"\\?\";
            const string uncPrefix = @"\\?\UNC\";

            if (path.StartsWith(uncPrefix, StringComparison.OrdinalIgnoreCase))
                return string.Concat(@"\\", path.AsSpan(uncPrefix.Length));
            if (path.Length >= prefix.Length + 2 && path.StartsWith(prefix, StringComparison.Ordinal) && path[prefix.Length + 1] == ':')
                return path.Substring(prefix.Length);

            return path;
        }

        static bool IsDirectorySeparator(char c) => c == Path.DirectorySeparatorChar || c == Path.AltDirectorySeparatorChar;

        /// <summary>
        /// Determines whether <paramref name="path"/> is <paramref name="rootPath"/> or below it.<br/>
        /// <paramref name="path"/>가 <paramref name="rootPath"/>이거나 그 아래에 있는지 확인합니다.
        /// </summary>
        static bool IsSameOrUnder(string path, string rootPath)
        {
            if (!path.StartsWith(rootPath, pathComparison))
                return false;
            if (path.Length == rootPath.Length)
                return true;

            // 접두사 뒤에 구분자가 있어야 "folder_A"가 "folder"의 하위 경로로 판정되지 않습니다. 드라이브 루트처럼 구분자로 끝나는 루트는 예외입니다.
            return IsDirectorySeparator(rootPath[^1]) || IsDirectorySeparator(path[rootPath.Length]);
        }

        /// <summary>
        /// Determines whether <paramref name="path"/> equals <paramref name="rootPath"/> combined with <paramref name="relativePath"/>, without allocating.<br/>
        /// <paramref name="path"/>가 <paramref name="rootPath"/>와 <paramref name="relativePath"/>를 결합한 경로와 같은지 할당 없이 확인합니다.
        /// </summary>
        static bool IsSamePath(string path, string rootPath, string relativePath)
        {
            if (relativePath.Length == 0)
                return string.Equals(path, rootPath, pathComparison);
            if (!IsSameOrUnder(path, rootPath) || path.Length == rootPath.Length)
                return false;

            int start = IsDirectorySeparator(rootPath[^1]) ? rootPath.Length : rootPath.Length + 1;
            ReadOnlySpan<char> rest = path.AsSpan(start);
            if (rest.Length != relativePath.Length)
                return false;

            for (int i = 0; i < rest.Length; i++)
            {
                char left = rest[i];
                char right = relativePath[i];
                if (left == right || (IsDirectorySeparator(left) && IsDirectorySeparator(right)))
                    continue;
#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && UNITY_STANDALONE_WIN)
                if (char.ToUpperInvariant(left) == char.ToUpperInvariant(right))
                    continue;
#endif

                return false;
            }

            return true;
        }

        /// <summary>
        /// Creates an exception for a path that escapes the provider root.<br/>
        /// 프로바이더 루트 밖으로 벗어난 경로에 대한 예외를 생성합니다.
        /// </summary>
        /// <param name="path">
        /// The offending physical path.<br/>
        /// 문제가 된 물리 경로입니다.
        /// </param>
        /// <param name="rootPath">
        /// The physical root path that should contain <paramref name="path"/>.<br/>
        /// <paramref name="path"/>를 포함해야 하는 물리 루트 경로입니다.
        /// </param>
        /// <returns>
        /// An exception describing the sandbox boundary violation.<br/>
        /// 샌드박스 경계 위반을 설명하는 예외를 반환합니다.
        /// </returns>
        static UnauthorizedAccessException CreateSandboxException(PhysicalPath path, PhysicalPath rootPath) => new UnauthorizedAccessException
        (
            $"The file path '{path}' is outside the bounds of the target directory '{rootPath}'. " +
            "This may indicate an invalid symbolic link, reparse point, or path traversal violation."
        );

        /// <summary>
        /// Creates an exception for a path blocked by the sandbox policy.<br/>
        /// 샌드박스 정책에 의해 차단된 경로에 대한 예외를 생성합니다.
        /// </summary>
        /// <param name="path">
        /// The physical path that contains a blocked reparse point.<br/>
        /// 차단된 재분석 지점을 포함한 물리 경로입니다.
        /// </param>
        /// <returns>
        /// An exception describing the blocked reparse-point access.<br/>
        /// 차단된 재분석 지점 접근을 설명하는 예외를 반환합니다.
        /// </returns>
        static UnauthorizedAccessException CreateReparsePointException(PhysicalPath path) => new UnauthorizedAccessException
        (
            $"Reparse point access is blocked by policy: '{path}'."
        );
    }
}
