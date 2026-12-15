#nullable enable
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
namespace RuniOS.Resource
{
    /// <summary>
    /// Controls the diagnostic information recorded by the resource system.<br/>
    /// This type exists only in the editor and in builds with <c>UNITY_ENABLE_CHECKS</c>.
    /// <br/><br/>
    /// 리소스 시스템이 기록하는 진단 정보를 제어합니다.<br/>
    /// 이 타입은 에디터와 <c>UNITY_ENABLE_CHECKS</c>가 정의된 빌드에만 존재합니다.
    /// </summary>
    public static class ResourceDiagnostics
    {
        /// <summary>
        /// Gets or sets whether asset scopes and asset handles record stack traces and handle history.<br/>
        /// The default is <see langword="false"/> in the editor and <see langword="true"/> in other builds.
        /// <br/><br/>
        /// 에셋 스코프와 에셋 핸들이 스택 트레이스와 핸들 이력을 기록할지 여부를 가져오거나 설정합니다.<br/>
        /// 기본값은 에디터에서 <see langword="false"/>, 그 외 빌드에서 <see langword="true"/>입니다.
        /// </summary>
        /// <remarks>
        /// Only scopes created and events raised while this is <see langword="true"/> carry the recorded information.<br/>
        /// Recording captures a <see cref="System.Diagnostics.StackTrace"/> with file information on each scope request, so it has a noticeable cost.
        /// <br/><br/>
        /// 이 값이 <see langword="true"/>인 동안 만들어진 스코프와 발생한 이벤트만 기록된 정보를 가집니다.<br/>
        /// 기록 중에는 스코프를 요청할 때마다 파일 정보가 포함된 <see cref="System.Diagnostics.StackTrace"/>를 만들므로 비용이 큽니다.
        /// </remarks>
#if UNITY_EDITOR
        public static bool recordStackTraces { get; set; }
#else
        public static bool recordStackTraces { get; set; } = true;
#endif
    }
}
#endif
