#nullable enable
namespace RuniOS.IO
{
    /// <summary>
    /// Defines how <see cref="PhysicalIOProvider"/> validates provider-relative paths before physical file-system access.<br/>
    /// Combine the flags to allow each kind of link or reparse point separately.
    /// <br/><br/>
    /// <see cref="PhysicalIOProvider"/>가 실제 파일 시스템 접근 전에 프로바이더 기준 경로를 검증하는 방식을 정의합니다.<br/>
    /// 플래그를 조합해 링크와 재분석 지점의 종류마다 따로 허용할 수 있습니다.
    /// </summary>
    /// <remarks>
    /// Paths that leave the provider root through <c>..</c> are always blocked unless <see cref="Unrestricted"/> is set.<br/>
    /// Links are checked when a path is used, not when the link is created, because a relative link changes its target when its directory moves.<br/>
    /// Hard links are not checked: they cannot be told apart from ordinary files.
    /// <br/><br/>
    /// <see cref="Unrestricted"/>가 없으면 <c>..</c>로 프로바이더 루트를 벗어나는 경로는 항상 차단됩니다.<br/>
    /// 상대 링크는 디렉터리를 옮기면 대상이 바뀌므로, 링크는 만들 때가 아니라 경로를 사용할 때 검사합니다.<br/>
    /// 하드 링크는 일반 파일과 구별할 수 없으므로 검사하지 않습니다.
    /// </remarks>
    [Flags]
    public enum SandboxPolicy
    {
        /// <summary>
        /// Blocks every path that passes through a symbolic link or reparse point.<br/>
        /// 심볼릭 링크나 재분석 지점을 지나는 모든 경로를 차단합니다.
        /// </summary>
        BlockLinks = 0,
        /// <summary>
        /// Allows reparse points that do not redirect the path, such as cloud file placeholders, compressed (WOF) files, and deduplicated files.<br/>
        /// 클라우드 파일 자리 표시자, 압축(WOF) 파일, 중복 제거된 파일처럼 경로를 바꾸지 않는 재분석 지점을 허용합니다.
        /// </summary>
        AllowNonLinkReparsePoints = 1 << 0,
        /// <summary>
        /// Allows symbolic links and junctions whose final location stays inside the provider root, and blocks the ones that escape it.<br/>
        /// 최종 위치가 프로바이더 루트 안에 있는 심볼릭 링크와 정션은 허용하고, 밖으로 벗어나는 것은 차단합니다.
        /// </summary>
        AllowInternalLinks = 1 << 1,
        /// <summary>
        /// Performs no sandbox validation before physical file-system access. The other flags are ignored.<br/>
        /// 실제 파일 시스템 접근 전 샌드박스 검증을 수행하지 않습니다. 다른 플래그는 무시합니다.
        /// </summary>
        Unrestricted = 1 << 2
    }
}
