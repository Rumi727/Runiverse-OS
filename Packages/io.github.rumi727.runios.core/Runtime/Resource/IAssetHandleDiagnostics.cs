#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
namespace RuniOS.Resource
{
    /// <summary>
    /// Provides diagnostic information about an asset handle without depending on the asset type.<br/>
    /// This type exists only in the editor and in builds with <c>UNITY_ENABLE_CHECKS</c>.
    /// <br/><br/>
    /// 에셋 타입에 의존하지 않고 에셋 핸들의 진단 정보를 제공합니다.<br/>
    /// 이 타입은 에디터와 <c>UNITY_ENABLE_CHECKS</c>가 정의된 빌드에만 존재합니다.
    /// </summary>
    public interface IAssetHandleDiagnostics
    {
        /// <summary>
        /// Gets the name that identifies the handle, the same name used in its log messages.<br/>
        /// 핸들을 구분하는 이름을 가져옵니다. 핸들의 로그 메시지에 쓰이는 이름과 같습니다.
        /// </summary>
        string displayName { get; }

        /// <summary>
        /// Gets the current load state of the handle.<br/>
        /// 핸들의 현재 로드 상태를 가져옵니다.
        /// </summary>
        AssetHandleState state { get; }

        /// <summary>
        /// Gets the number of frames the handle waits after its last scope is returned before it unloads the asset.<br/>
        /// 마지막 스코프가 반환된 뒤 에셋을 언로드하기까지 기다리는 프레임 수를 가져옵니다.
        /// </summary>
        int unloadDelayFrame { get; }

        /// <summary>
        /// Gets the number of frames left until the scheduled unload, or <see langword="null"/> if no unload is scheduled.<br/>
        /// 예약된 언로드까지 남은 프레임 수를 가져옵니다. 예약된 언로드가 없으면 <see langword="null"/>입니다.
        /// </summary>
        int? remainingUnloadFrames { get; }

        /// <summary>
        /// Gets the number of scopes that have not been returned and have not been garbage collected.<br/>
        /// 반환되지 않았고 아직 가비지 컬렉트되지 않은 스코프 수를 가져옵니다.
        /// </summary>
        int scopeCount { get; }

        /// <summary>
        /// Gets the scopes counted by <see cref="scopeCount"/>. The order has no meaning.<br/>
        /// <see cref="scopeCount"/>가 세는 스코프들을 가져옵니다. 순서에는 의미가 없습니다.
        /// </summary>
        IEnumerable<IAssetScope> scopes { get; }

        /// <summary>
        /// Gets the recent load and unload history of the handle, oldest first.<br/>
        /// 핸들의 최근 로드·언로드 이력을 오래된 것부터 가져옵니다.
        /// </summary>
        /// <remarks>
        /// Only events raised while <see cref="ResourceDiagnostics.recordStackTraces"/> is <see langword="true"/> are recorded, and only the most recent ones are kept.<br/>
        /// <see cref="ResourceDiagnostics.recordStackTraces"/>가 <see langword="true"/>인 동안 발생한 이벤트만 기록되며, 가장 최근 것만 남습니다.
        /// </remarks>
        IReadOnlyList<AssetHandleEvent> history { get; }
    }
}
#endif
