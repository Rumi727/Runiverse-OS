#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System.Diagnostics;

namespace RuniOS.Resource
{
    /// <summary>
    /// Provides diagnostic information about an asset scope.<br/>
    /// This type exists only in the editor and in builds with <c>UNITY_ENABLE_CHECKS</c>.
    /// <br/><br/>
    /// 에셋 스코프의 진단 정보를 제공합니다.<br/>
    /// 이 타입은 에디터와 <c>UNITY_ENABLE_CHECKS</c>가 정의된 빌드에만 존재합니다.
    /// </summary>
    public interface IAssetScopeDiagnostics
    {
        /// <summary>
        /// Gets the stack trace of the scope request that created this scope.<br/>
        /// 이 스코프를 만든 스코프 요청의 스택 트레이스를 가져옵니다.
        /// </summary>
        /// <remarks>
        /// The stack trace is captured when the scope is requested, before the request waits for the asset to load, so it shows the requester even when the scope is created after the load.<br/>
        /// It is <see langword="null"/> if <see cref="ResourceDiagnostics.recordStackTraces"/> was <see langword="false"/> when the scope was requested.
        /// <br/><br/>
        /// 스택 트레이스는 요청이 에셋 로드를 기다리기 전, 스코프를 요청한 시점에 잡으므로 로드가 끝난 뒤 스코프가 만들어져도 요청한 곳을 가리킵니다.<br/>
        /// 스코프를 요청할 때 <see cref="ResourceDiagnostics.recordStackTraces"/>가 <see langword="false"/>였으면 <see langword="null"/>입니다.
        /// </remarks>
        StackTrace? creationStackTrace { get; }
    }
}
#endif
