#nullable enable
using RuniOS.Services;
using System.Diagnostics.CodeAnalysis;

namespace RuniOS.IO
{
    /// <summary>
    /// Resolves an existing physical path to its final path with the operating system.<br/>
    /// 존재하는 물리 경로를 운영체제로 최종 경로까지 해석합니다.
    /// </summary>
    /// <remarks>
    /// <see cref="PhysicalIOProvider"/> uses this service to check its sandbox with a fixed number of system calls.<br/>
    /// When no service is registered, or <see cref="TryResolve"/> fails, the provider resolves the path itself.
    /// <br/><br/>
    /// <see cref="PhysicalIOProvider"/>는 이 서비스로 시스템 콜 횟수를 고정한 채 샌드박스를 검사합니다.<br/>
    /// 등록된 서비스가 없거나 <see cref="TryResolve"/>가 실패하면 프로바이더가 직접 경로를 해석합니다.
    /// </remarks>
    public interface IFinalPathResolverService : IService
    {
        /// <summary>
        /// Resolves every link in <paramref name="path"/> and gets the absolute path of the file or directory it reaches.<br/>
        /// <paramref name="path"/>의 모든 링크를 해석해, 최종적으로 닿는 파일이나 디렉터리의 절대 경로를 가져옵니다.
        /// </summary>
        /// <param name="path">
        /// The absolute physical path to resolve.<br/>
        /// 해석할 절대 물리 경로입니다.
        /// </param>
        /// <param name="finalPath">
        /// When this method returns <see langword="true"/>, the final path in the same form as <see cref="PhysicalPath"/>, without a trailing separator; otherwise, <see langword="null"/>.<br/>
        /// 이 메서드가 <see langword="true"/>를 반환하면 끝 구분자가 없는 <see cref="PhysicalPath"/>와 같은 형식의 최종 경로이고, 그렇지 않으면 <see langword="null"/>입니다.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the path was resolved; <see langword="false"/> if it does not exist, ends in a dangling link, or cannot be resolved for another reason.<br/>
        /// 경로를 해석했으면 <see langword="true"/>를 반환하고, 경로가 없거나 대상이 없는 링크로 끝나거나 다른 이유로 해석할 수 없으면 <see langword="false"/>를 반환합니다.
        /// </returns>
        bool TryResolve(string path, [NotNullWhen(true)] out string? finalPath);
    }
}
