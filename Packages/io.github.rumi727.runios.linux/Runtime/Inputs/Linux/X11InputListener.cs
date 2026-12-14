#nullable enable
using System.Diagnostics;
using System.Threading;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RuniOS.Inputs.Linux
{
    sealed unsafe partial class X11InputListener : IDisposable
    {
        const int pollTimeout = 50;

        readonly IPreciseInputHandler handler;
        readonly Thread thread;

        // Written by the main thread, read by the input thread.
        volatile bool stopping;
        volatile bool focused;

        // The fields below are used only by the input thread once it has started.
        readonly IntPtr display;
        readonly int opcode;

        // Holds only the presses that were reported, so that their releases are reported too.
        readonly bool[] heldKeys = new bool[256];
        readonly bool[] heldButtons = new bool[256];

        int motionDevice = -1;
        bool motionDeviceIsRelative;

        Vector2 lastPointerPosition = new Vector2(float.NaN, float.NaN);

        public X11InputListener(IPreciseInputHandler handler)
        {
            this.handler = handler;

            // The connection is not shared with the one of Unity, so they do not wait for each other.
            display = Native.XOpenDisplay(null);
            if (display == IntPtr.Zero)
                throw new InvalidOperationException("Cannot connect to the X11 display.");

            if (!TrySelectRawEvents(display, out opcode))
            {
                Native.XCloseDisplay(display);
                throw new InvalidOperationException("The X11 server does not support the raw events of XInput 2.1.");
            }

#if UNITY_EDITOR
            focused = UnityEditorInternal.InternalEditorUtility.isApplicationActive;
            UnityEditor.EditorApplication.focusChanged += OnFocusChanged;
#else
            focused = Application.isFocused;
            Application.focusChanged += OnFocusChanged;

            UpdateScreenSize();
            Application.onBeforeRender += UpdateScreenSize;
#endif

            thread = new Thread(Run) { IsBackground = true, Name = "X11 Precise Input", Priority = System.Threading.ThreadPriority.Highest };
            thread.Start();
        }

        public void Dispose()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.focusChanged -= OnFocusChanged;
#else
            Application.focusChanged -= OnFocusChanged;
            Application.onBeforeRender -= UpdateScreenSize;
#endif

            stopping = true;
            thread.Join();
        }

        void OnFocusChanged(bool focus) => focused = focus;

        static bool TrySelectRawEvents(IntPtr display, out int opcode)
        {
            int queriedOpcode;
            fixed (byte* name = "XInputExtension\0"u8)
            {
                int firstEvent;
                int firstError;

                if (Native.XQueryExtension(display, name, &queriedOpcode, &firstEvent, &firstError) == 0)
                {
                    opcode = 0;
                    return false;
                }
            }

            opcode = queriedOpcode;

            // Before 2.1, raw events are not delivered while another client grabs the device.
            int major = 2;
            int minor = 1;
            if (Native.XIQueryVersion(display, &major, &minor) != 0)
                return false;

            uint bits = (1u << Native.XI_RawKeyPress) | (1u << Native.XI_RawKeyRelease) |
                        (1u << Native.XI_RawButtonPress) | (1u << Native.XI_RawButtonRelease) | (1u << Native.XI_RawMotion);
            Native.XIEventMask mask = new Native.XIEventMask { deviceid = Native.XIAllMasterDevices, mask_len = sizeof(uint), mask = (byte*)&bits };

            return Native.XISelectEvents(display, Native.XDefaultRootWindow(display), &mask, 1) == 0;
        }

        void Run()
        {
            Native.PollFd poll = new Native.PollFd { fd = Native.XConnectionNumber(display), events = Native.POLLIN };

            while (!stopping)
            {
                while (!stopping && Native.XPending(display) > 0)
                {
                    Native.XEvent xEvent;
                    Native.XNextEvent(display, &xEvent);

#if !UNITY_EDITOR
                    if (HandleWindowEvent(&xEvent))
                        continue;
#endif

                    if (xEvent.type != Native.GenericEvent || xEvent.extension != opcode || Native.XGetEventData(display, &xEvent) == 0)
                        continue;

                    try
                    {
                        Handle((Native.XIRawEvent*)xEvent.data);
                    }
                    catch (Exception e)
                    {
                        // An exception that leaves the thread would terminate the process.
                        Debug.LogException(e);
                    }
                    finally
                    {
                        Native.XFreeEventData(display, &xEvent);
                    }
                }

                try
                {
                    if (focused)
                        ReleaseMissedKeys();
                    else
                        ReleaseHeldInput();
                }
                catch (Exception e)
                {
                    // What is still held is released in the next iteration.
                    Debug.LogException(e);
                }

                // Events that arrived during the query are already read from the connection, so poll would not wake up for them.
                if (Native.XPending(display) > 0)
                    continue;

                // Wakes up as soon as an event arrives; the timeout is for stopping, losing the focus, and missed releases.
                Native.poll(&poll, 1, pollTimeout);
            }

            Native.XCloseDisplay(display);
        }

        void Handle(Native.XIRawEvent* rawEvent)
        {
            long timestamp = ToTimestamp(rawEvent->time);

            switch (rawEvent->evtype)
            {
                case Native.XI_RawKeyPress:
                    HandleKeyDown(rawEvent->detail, timestamp);
                    break;

                case Native.XI_RawKeyRelease:
                    HandleKeyUp(rawEvent->detail, timestamp);
                    break;

                case Native.XI_RawButtonPress:
                    HandleButtonDown(rawEvent->detail, timestamp);
                    break;

                case Native.XI_RawButtonRelease:
                    HandleButtonUp(rawEvent->detail, timestamp);
                    break;

                case Native.XI_RawMotion:
                    HandleMotion(rawEvent, timestamp);
                    break;
            }
        }

        void HandleKeyDown(int keycode, long timestamp)
        {
            // The server repeats the press while the key is held.
            if (!focused || heldKeys[keycode])
                return;

            Key key = X11KeyMap.ToKey(keycode);
            if (key == Key.None)
                return;

            heldKeys[keycode] = true;
            handler.OnKeyDown(key, timestamp);
        }

        void HandleKeyUp(int keycode, long timestamp)
        {
            if (!heldKeys[keycode])
                return;

            heldKeys[keycode] = false;
            handler.OnKeyUp(X11KeyMap.ToKey(keycode), timestamp);
        }

        void HandleButtonDown(int button, long timestamp)
        {
            if (!focused)
                return;

            // X11 reports each notch of the wheel as a button.
            switch (button)
            {
                case 4:
                {
                    handler.OnMouseScroll(Vector2.up, timestamp);
                    return;
                }
                case 5:
                {
                    handler.OnMouseScroll(Vector2.down, timestamp);
                    return;
                }
                case 6:
                {
                    handler.OnMouseScroll(Vector2.left, timestamp);
                    return;
                }
                case 7:
                {
                    handler.OnMouseScroll(Vector2.right, timestamp);
                    return;
                }
            }

            if (!TryGetMouseButton(button, out MouseButton mouseButton))
                return;

            heldButtons[button] = true;
            handler.OnMouseDown(mouseButton, timestamp);
        }

        void HandleButtonUp(int button, long timestamp)
        {
            if (!heldButtons[button] || !TryGetMouseButton(button, out MouseButton mouseButton))
                return;

            heldButtons[button] = false;
            handler.OnMouseUp(mouseButton, timestamp);
        }

        /// <summary>
        /// 누르고 있는 키와 버튼을 모두 뗀 것으로 알립니다. 포커스를 잃은 뒤에 떼면 XWayland가 그 이벤트를 보내지 않기 때문입니다.
        /// </summary>
        void ReleaseHeldInput()
        {
            long timestamp = Stopwatch.GetTimestamp();

            for (int i = 0; i < heldKeys.Length; i++)
                HandleKeyUp(i, timestamp);

            for (int i = 0; i < heldButtons.Length; i++)
                HandleButtonUp(i, timestamp);
        }

        /// <summary>
        /// 누르고 있는 것으로 기억하지만 서버에서는 이미 뗀 키를 뗀 것으로 알립니다.
        /// Alt+Tab으로 같은 애플리케이션의 다른 창으로 넘어가면, XWayland가 키 상태만 바꾸고 뗌 이벤트는 보내지 않기 때문입니다.
        /// </summary>
        void ReleaseMissedKeys()
        {
            byte* keys = stackalloc byte[32];
            bool queried = false;

            for (int i = 0; i < heldKeys.Length; i++)
            {
                if (!heldKeys[i])
                    continue;

                // The query waits for the server, so it is made only while a key is held.
                if (!queried)
                {
                    Native.XQueryKeymap(display, keys);
                    queried = true;
                }

                if ((keys[i / 8] & (1 << (i % 8))) == 0)
                    HandleKeyUp(i, Stopwatch.GetTimestamp());
            }
        }

        static bool TryGetMouseButton(int button, out MouseButton mouseButton)
        {
            switch (button)
            {
                case 1:
                {
                    mouseButton = MouseButton.Left;
                    return true;
                }
                case 2:
                {
                    mouseButton = MouseButton.Middle;
                    return true;
                }
                case 3:
                {
                    mouseButton = MouseButton.Right;
                    return true;
                }
                case 8:
                {
                    mouseButton = MouseButton.Back;
                    return true;
                }
                case 9:
                {
                    mouseButton = MouseButton.Forward;
                    return true;
                }
                default:
                {
                    mouseButton = default;
                    return false;
                }
            }
        }

        void HandleMotion(Native.XIRawEvent* rawEvent, long timestamp)
        {
            if (!focused || rawEvent->mask_len == 0)
                return;

            // The values are packed, so the index of Y depends on whether X is present. The wheel uses the axes after them.
            bool hasX = (rawEvent->mask[0] & 1) != 0;
            bool hasY = (rawEvent->mask[0] & 2) != 0;
            if (!hasX && !hasY)
                return;

            if (TryGetPointerPosition(rawEvent->deviceid, out Vector2 position) && position != lastPointerPosition)
            {
                lastPointerPosition = position;
                handler.OnPointerMove(position, timestamp);
            }

            if (!IsRelative(rawEvent->sourceid))
                return;

            double x = hasX ? rawEvent->raw_values[0] : 0;
            double y = hasY ? rawEvent->raw_values[hasX ? 1 : 0] : 0;

            // Y of X11 points down.
            handler.OnMouseMove(new Vector2((float)x, (float)-y), timestamp);
        }

        /// <summary>
        /// 장치가 이동량을 주는지 확인합니다. 펜 태블릿처럼 절대 좌표를 주는 장치의 값은 이동량이 아닙니다.
        /// </summary>
        bool IsRelative(int device)
        {
            if (device == motionDevice)
                return motionDeviceIsRelative;

            motionDevice = device;
            motionDeviceIsRelative = false;

            // Asking only for a device that was just removed would be an X error, which terminates the process by default.
            int count;
            Native.XIDeviceInfo* devices = Native.XIQueryDevice(display, Native.XIAllDevices, &count);
            if (devices == null)
                return false;

            for (int i = 0; i < count; i++)
            {
                if (devices[i].deviceid != device)
                    continue;

                for (int j = 0; j < devices[i].num_classes; j++)
                {
                    Native.XIValuatorClassInfo* valuator = devices[i].classes[j];
                    if (valuator->type == Native.XIValuatorClass && valuator->number == 0)
                        motionDeviceIsRelative = valuator->mode == Native.XIModeRelative;
                }
            }

            Native.XIFreeDeviceInfo(devices);
            return motionDeviceIsRelative;
        }

        /// <summary>
        /// X 서버의 시각을 <see cref="Stopwatch"/> 타임스탬프로 바꿉니다.
        /// </summary>
        /// <remarks>
        /// 둘 다 CLOCK_MONOTONIC을 쓰지만, 서버 시각은 밀리초 단위의 32비트 값이라 약 49일마다 한 바퀴 돕니다.
        /// </remarks>
        static long ToTimestamp(ulong time)
        {
            long ticksPerMillisecond = Stopwatch.Frequency / 1000;
            long now = Stopwatch.GetTimestamp() / ticksPerMillisecond;
            int elapsed = unchecked((int)((uint)now - (uint)time));

            return (now - elapsed) * ticksPerMillisecond;
        }
    }
}
