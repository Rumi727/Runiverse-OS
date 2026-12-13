#nullable enable
using RuniOS.Services;

namespace RuniOS.Inputs
{
    /// <summary>
    /// Receives input directly from the operating system, independently of frames.<br/>
    /// 프레임과 관계없이 운영 체제에서 직접 입력을 받습니다.
    /// </summary>
    /// <remarks>
    /// This service is for code that needs exact timing, such as the judgement of a rhythm game. It does not replace the Input System and does not send events to it.<br/>
    /// 이 서비스는 리듬 게임의 판정처럼 정확한 타이밍이 필요한 코드를 위한 것입니다. Input System을 대신하지 않으며, Input System에 이벤트를 보내지도 않습니다.
    /// </remarks>
    public interface IPreciseInputService : IService
    {
        /// <summary>
        /// Starts receiving input and reports it to the specified handler until the returned object is disposed.<br/>
        /// 입력을 받기 시작하며, 반환된 객체가 해제될 때까지 지정된 핸들러에 알립니다.
        /// </summary>
        /// <param name="handler">
        /// The handler to report the input to. It is called on an input thread.<br/>
        /// 입력을 알릴 핸들러입니다. 입력 스레드에서 호출됩니다.
        /// </param>
        /// <returns>
        /// An object that stops receiving input when it is disposed. Disposing waits for the running handler call to finish, and <paramref name="handler"/> is not called after that.<br/>
        /// 해제하면 입력 받기를 멈추는 객체를 반환합니다. 해제는 실행 중인 핸들러 호출이 끝날 때까지 기다리며, 그 뒤로는 <paramref name="handler"/>가 호출되지 않습니다.
        /// </returns>
        /// <remarks>
        /// This method and the disposal of the returned object must be called on the main thread. The returned object must be disposed before the assembly of <paramref name="handler"/> is unloaded.<br/>
        /// 이 메서드와 반환된 객체의 해제는 메인 스레드에서 호출해야 합니다. 반환된 객체는 <paramref name="handler"/>의 어셈블리가 언로드되기 전에 해제해야 합니다.
        /// </remarks>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the input of the operating system cannot be opened.<br/>
        /// 운영 체제의 입력을 열 수 없으면 발생합니다.
        /// </exception>
        IDisposable Listen(IPreciseInputHandler handler);
    }
}
