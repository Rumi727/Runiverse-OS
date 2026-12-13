#nullable enable
using System.Diagnostics;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RuniOS.Inputs
{
    /// <summary>
    /// Handles the input reported by <see cref="IPreciseInputService"/>.<br/>
    /// <see cref="IPreciseInputService"/>가 알리는 입력을 처리합니다.
    /// </summary>
    /// <remarks>
    /// The methods are called on an input thread, so they must not use APIs that are restricted to the main thread.<br/>
    /// The calls of one <see cref="IPreciseInputService.Listen"/> never overlap. An exception thrown by a method is logged, and the following input is still reported.<br/>
    /// Presses, movement, and scrolling are not reported while the application does not have the focus.
    /// <br/><br/>
    /// 메서드는 입력 스레드에서 호출되므로 메인 스레드에서만 쓸 수 있는 API를 사용하면 안 됩니다.<br/>
    /// 한 <see cref="IPreciseInputService.Listen"/>의 호출은 서로 겹치지 않습니다. 메서드가 던진 예외는 로그로 남으며, 이후의 입력은 계속 알립니다.<br/>
    /// 애플리케이션에 포커스가 없는 동안에는 누름, 이동 및 스크롤을 알리지 않습니다.
    /// </remarks>
    public interface IPreciseInputHandler
    {
        /// <summary>
        /// Called once when a key is pressed. Repeats while the key is held are not reported.<br/>
        /// 키를 누르면 한 번 호출됩니다. 누르고 있는 동안의 반복 입력은 알리지 않습니다.
        /// </summary>
        /// <param name="key">
        /// The key at the pressed position, regardless of the keyboard layout.<br/>
        /// 키보드 배열과 관계없이 누른 위치의 키입니다.
        /// </param>
        /// <param name="timestamp">
        /// The time of the event as a <see cref="Stopwatch.GetTimestamp"/> value.<br/>
        /// <see cref="Stopwatch.GetTimestamp"/> 값으로 나타낸 이벤트의 시각입니다.
        /// </param>
        void OnKeyDown(Key key, long timestamp) { }

        /// <summary>
        /// Called when a key reported by <see cref="OnKeyDown"/> is released, or when the application loses the focus while the key is held.<br/>
        /// <see cref="OnKeyDown"/>으로 알린 키를 떼거나, 누르고 있는 동안 애플리케이션이 포커스를 잃으면 호출됩니다.
        /// </summary>
        /// <param name="key">
        /// The released key.<br/>
        /// 뗀 키입니다.
        /// </param>
        /// <param name="timestamp">
        /// The time of the event as a <see cref="Stopwatch.GetTimestamp"/> value.<br/>
        /// <see cref="Stopwatch.GetTimestamp"/> 값으로 나타낸 이벤트의 시각입니다.
        /// </param>
        void OnKeyUp(Key key, long timestamp) { }

        /// <summary>
        /// Called when a mouse button is pressed.<br/>
        /// 마우스 버튼을 누르면 호출됩니다.
        /// </summary>
        /// <param name="button">
        /// The pressed button.<br/>
        /// 누른 버튼입니다.
        /// </param>
        /// <param name="timestamp">
        /// The time of the event as a <see cref="Stopwatch.GetTimestamp"/> value.<br/>
        /// <see cref="Stopwatch.GetTimestamp"/> 값으로 나타낸 이벤트의 시각입니다.
        /// </param>
        void OnMouseDown(MouseButton button, long timestamp) { }

        /// <summary>
        /// Called when a button reported by <see cref="OnMouseDown"/> is released, or when the application loses the focus while the button is held.<br/>
        /// <see cref="OnMouseDown"/>으로 알린 버튼을 떼거나, 누르고 있는 동안 애플리케이션이 포커스를 잃으면 호출됩니다.
        /// </summary>
        /// <param name="button">
        /// The released button.<br/>
        /// 뗀 버튼입니다.
        /// </param>
        /// <param name="timestamp">
        /// The time of the event as a <see cref="Stopwatch.GetTimestamp"/> value.<br/>
        /// <see cref="Stopwatch.GetTimestamp"/> 값으로 나타낸 이벤트의 시각입니다.
        /// </param>
        void OnMouseUp(MouseButton button, long timestamp) { }

        /// <summary>
        /// Called when the mouse moves.<br/>
        /// 마우스가 움직이면 호출됩니다.
        /// </summary>
        /// <param name="delta">
        /// The movement before pointer acceleration is applied. Right and up are positive.<br/>
        /// 포인터 가속을 적용하기 전의 이동량입니다. 오른쪽과 위쪽이 양수입니다.
        /// </param>
        /// <param name="timestamp">
        /// The time of the event as a <see cref="Stopwatch.GetTimestamp"/> value.<br/>
        /// <see cref="Stopwatch.GetTimestamp"/> 값으로 나타낸 이벤트의 시각입니다.
        /// </param>
        void OnMouseMove(Vector2 delta, long timestamp) { }

        /// <summary>
        /// Called when the position of the pointer changes, whichever device moved it.<br/>
        /// 어떤 장치로 움직였는지와 관계없이 포인터의 위치가 바뀌면 호출됩니다.
        /// </summary>
        /// <param name="position">
        /// The position in pixels from the lower left corner of the game screen.<br/>
        /// 게임 화면의 왼쪽 아래를 기준으로 한 픽셀 단위 위치입니다.
        /// </param>
        /// <param name="timestamp">
        /// The time of the event as a <see cref="Stopwatch.GetTimestamp"/> value.<br/>
        /// <see cref="Stopwatch.GetTimestamp"/> 값으로 나타낸 이벤트의 시각입니다.
        /// </param>
        /// <remarks>
        /// In the editor, the position is relative to the focused window if it is not the Game view.<br/>
        /// 에디터에서 포커스된 창이 Game 뷰가 아니면 그 창을 기준으로 한 위치입니다.
        /// <br/><br/>
        /// The position stops at the edge of the desktop, while <see cref="OnMouseMove"/> keeps reporting the movement.<br/>
        /// 위치는 데스크톱 가장자리에서 멈추지만, <see cref="OnMouseMove"/>는 계속 이동을 알립니다.
        /// </remarks>
        void OnPointerMove(Vector2 position, long timestamp) { }

        /// <summary>
        /// Called when the mouse wheel is scrolled.<br/>
        /// 마우스 휠을 돌리면 호출됩니다.
        /// </summary>
        /// <param name="delta">
        /// The scrolled amount, where one notch is <c>1</c>. Right and up are positive.<br/>
        /// 돌린 양이며, 한 칸이 <c>1</c>입니다. 오른쪽과 위쪽이 양수입니다.
        /// </param>
        /// <param name="timestamp">
        /// The time of the event as a <see cref="Stopwatch.GetTimestamp"/> value.<br/>
        /// <see cref="Stopwatch.GetTimestamp"/> 값으로 나타낸 이벤트의 시각입니다.
        /// </param>
        void OnMouseScroll(Vector2 delta, long timestamp) { }
    }
}
