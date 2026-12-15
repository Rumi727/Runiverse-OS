#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System.Diagnostics;

namespace RuniOS.Resource
{
    // 핸들 이력의 항목 하나. frame은 R3 기본 프레임 공급자 기준이라 unloadRequestedFrame과 비교할 수 있습니다.
    internal readonly record struct AssetHandleEvent(AssetHandleEventKind kind, long frame, double time, StackTrace? stackTrace);
}
#endif
