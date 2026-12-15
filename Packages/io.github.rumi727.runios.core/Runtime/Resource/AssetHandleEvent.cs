#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System.Diagnostics;

namespace RuniOS.Resource
{
    /// <summary>
    /// Represents one entry of the history in <see cref="IAssetHandleDiagnostics.history"/>.<br/>
    /// <see cref="IAssetHandleDiagnostics.history"/>에 있는 이력 항목 하나를 나타냅니다.
    /// </summary>
    /// <param name="kind">
    /// What happened.<br/>
    /// 일어난 일입니다.
    /// </param>
    /// <param name="frame">
    /// The number of times the default R3 frame provider has run, counted the same way as the delayed unload, when the event happened.<br/>
    /// Only the difference between two events is meaningful; it is not <c>Time.frameCount</c>.
    /// <br/><br/>
    /// 이벤트가 일어났을 때까지 R3 기본 프레임 공급자가 돈 횟수로, 지연 언로드와 같은 방식으로 셉니다.<br/>
    /// 두 이벤트 사이의 차이만 의미가 있으며 <c>Time.frameCount</c>가 아닙니다.
    /// </param>
    /// <param name="time">
    /// The real time since startup when the event happened, in seconds.<br/>
    /// 이벤트가 일어났을 때 시작 후 실제 경과 시간(초)입니다.
    /// </param>
    /// <param name="stackTrace">
    /// The stack trace of the scope request for <see cref="AssetHandleEventKind.loadStarted"/>; otherwise, <see langword="null"/>.<br/>
    /// <see cref="AssetHandleEventKind.loadStarted"/>이면 스코프를 요청한 곳의 스택 트레이스이고, 그렇지 않으면 <see langword="null"/>입니다.
    /// </param>
    public readonly record struct AssetHandleEvent(AssetHandleEventKind kind, long frame, double time, StackTrace? stackTrace);
}
#endif
