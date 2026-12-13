#nullable enable
using RuniOS.Resource;
using RuniOS.Services;

namespace RuniOS.Inputs.Linux
{
    /// <summary>
    /// Receives input through the raw events of the X11 XInput2 extension.<br/>
    /// X11 XInput2 확장의 raw 이벤트로 입력을 받습니다.
    /// </summary>
    /// <remarks>
    /// Under XWayland, key events arrive only while an X11 window has the focus, and mouse events only while the pointer is over one.<br/>
    /// XWayland에서는 X11 창에 포커스가 있을 때만 키 이벤트가 오고, 포인터가 X11 창 위에 있을 때만 마우스 이벤트가 옵니다.
    /// </remarks>
    public sealed partial class X11PreciseInputService : IPreciseInputService
    {
        X11PreciseInputService() { }

        /// <summary>
        /// Gets the X11 precise input service instance.<br/>
        /// X11 정밀 입력 서비스 인스턴스를 가져옵니다.
        /// </summary>
        public static X11PreciseInputService instance { get; } = new X11PreciseInputService();

        /// <summary>
        /// The identifier of the X11 precise input service.<br/>
        /// X11 정밀 입력 서비스의 식별자입니다.
        /// </summary>
        public static readonly Identifier id = new Identifier("runios", "precise-input/x11");
        Identifier IService.id => id;

        bool IService.isAvailable => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"));

        IDisposable IPreciseInputService.Listen(IPreciseInputHandler handler) => new X11InputListener(handler);

#if UNITY_EDITOR_LINUX || !UNITY_EDITOR
        [UnityEngine.Scripting.Preserve]
        [Unity.Scripting.LifecycleManagement.OnAssemblyLoaded]
        static void OnAssemblyLoaded() => ServiceRegistry.Register(instance);

        [UnityEngine.Scripting.Preserve]
        [Unity.Scripting.LifecycleManagement.OnAssemblyUnloading]
        static void OnAssemblyUnloading() => ServiceRegistry.Unregister(instance);
#endif
    }
}
