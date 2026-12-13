#nullable enable
#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

// ReSharper disable All

/// <summary>
/// 유니티 프레임과 관계없이 전용 스레드에서 X11(XInput2 raw 이벤트)의 키와 마우스 버튼 누름을 받는 테스트용 입력입니다.
/// </summary>
/// <remarks>
/// XWayland에서는 X11 창에 포커스(마우스는 커서)가 있을 때만 이벤트가 옵니다.
/// </remarks>
public sealed unsafe partial class X11RawInput : IDisposable
{
    const int pollTimeout = 50;

    /// <param name="onKeyDown">키를 누르는 순간 입력 스레드에서 X11 키코드와 <see cref="Stopwatch"/> 타임스탬프로 호출됩니다. 반복 입력은 제외합니다.</param>
    /// <param name="onButtonDown">마우스 버튼을 누르는 순간 입력 스레드에서 X11 버튼 번호와 <see cref="Stopwatch"/> 타임스탬프로 호출됩니다. 휠도 버튼으로 옵니다.</param>
    public X11RawInput(Action<int, long> onKeyDown, Action<int, long> onButtonDown)
    {
        this.onKeyDown = onKeyDown;
        this.onButtonDown = onButtonDown;

        thread = new Thread(Run) { IsBackground = true, Name = "X11 Raw Input", Priority = ThreadPriority.Highest };
        thread.Start();
    }

    readonly Action<int, long> onKeyDown;
    readonly Action<int, long> onButtonDown;
    readonly Thread thread;
    volatile bool stopping;

    /// <summary>
    /// 입력을 받지 못하게 된 이유를 가져오며, 문제가 없으면 null입니다.
    /// </summary>
    public string? error => _error;
    volatile string? _error;

    public void Dispose()
    {
        stopping = true;
        thread.Join();
    }

    void Run()
    {
        IntPtr display = IntPtr.Zero;

        try
        {
            // The connection belongs to this thread only, so it does not share a lock with the one of Unity.
            display = Native.XOpenDisplay(null);
            if (display == IntPtr.Zero)
            {
                _error = "X11 디스플레이에 연결할 수 없습니다.";
                return;
            }

            if (!TrySelectRawEvents(display, out int opcode))
            {
                _error = "XInput2 raw 이벤트를 쓸 수 없습니다.";
                return;
            }

            Listen(display, opcode);
        }
        catch (Exception e)
        {
            // An exception that leaves the thread would terminate the editor.
            _error = e.ToString();
        }
        finally
        {
            if (display != IntPtr.Zero)
                Native.XCloseDisplay(display);
        }
    }

    static bool TrySelectRawEvents(IntPtr display, out int opcode)
    {
        int queriedOpcode, firstEvent, firstError;
        fixed (byte* name = System.Text.Encoding.ASCII.GetBytes("XInputExtension\0"))
        {
            if (Native.XQueryExtension(display, name, &queriedOpcode, &firstEvent, &firstError) == 0)
            {
                opcode = 0;
                return false;
            }
        }

        opcode = queriedOpcode;

        // Before 2.1, raw events are not delivered while another client grabs the keyboard.
        int major = 2;
        int minor = 1;
        if (Native.XIQueryVersion(display, &major, &minor) != 0)
            return false;

        uint bits = (1u << Native.XI_RawKeyPress) | (1u << Native.XI_RawKeyRelease) | (1u << Native.XI_RawButtonPress);
        Native.XIEventMask mask = new Native.XIEventMask { deviceid = Native.XIAllMasterDevices, mask_len = sizeof(uint), mask = (byte*)&bits };

        return Native.XISelectEvents(display, Native.XDefaultRootWindow(display), &mask, 1) == 0;
    }

    void Listen(IntPtr display, int opcode)
    {
        bool* held = stackalloc bool[256];
        for (int i = 0; i < 256; i++)
            held[i] = false;

        Native.PollFd poll = new Native.PollFd { fd = Native.XConnectionNumber(display), events = Native.POLLIN };
        Native.XEvent xEvent;

        while (!stopping)
        {
            while (Native.XPending(display) > 0)
            {
                Native.XNextEvent(display, &xEvent);
                long timestamp = Stopwatch.GetTimestamp();

                if (xEvent.type != Native.GenericEvent || xEvent.extension != opcode || Native.XGetEventData(display, &xEvent) == 0)
                    continue;

                int detail = ((Native.XIRawEvent*)xEvent.data)->detail;
                Native.XFreeEventData(display, &xEvent);

                if (xEvent.evtype == Native.XI_RawButtonPress)
                {
                    onButtonDown.Invoke(detail, timestamp);
                    continue;
                }

                int key = detail & 0xff;
                bool down = xEvent.evtype == Native.XI_RawKeyPress;
                bool pressed = down && !held[key];
                held[key] = down;

                if (pressed)
                    onKeyDown.Invoke(key, timestamp);
            }

            // Wakes up as soon as an event arrives; the timeout is only for stopping.
            Native.poll(&poll, 1, pollTimeout);
        }
    }

    static partial class Native
    {
        public const int GenericEvent = 35;
        public const int XI_RawKeyPress = 13;
        public const int XI_RawKeyRelease = 14;
        public const int XI_RawButtonPress = 15;
        public const int XIAllMasterDevices = 1;
        public const short POLLIN = 1;

        /// <summary>64비트 XEvent(XGenericEventCookie)의 필요한 필드만 나타냅니다.</summary>
        [StructLayout(LayoutKind.Explicit, Size = 192)]
        public struct XEvent
        {
            [FieldOffset(0)] public int type;
            [FieldOffset(32)] public int extension;
            [FieldOffset(36)] public int evtype;
            [FieldOffset(48)] public void* data;
        }

        /// <summary>64비트 XIRawEvent의 필요한 필드만 나타냅니다.</summary>
        [StructLayout(LayoutKind.Explicit)]
        public struct XIRawEvent
        {
            [FieldOffset(56)] public int detail;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct XIEventMask
        {
            public int deviceid;
            public int mask_len;
            public byte* mask;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PollFd
        {
            public int fd;
            public short events;
            public short revents;
        }

        [LibraryImport("libX11.so.6")]
        public static partial IntPtr XOpenDisplay(byte* name);

        [LibraryImport("libX11.so.6")]
        public static partial int XCloseDisplay(IntPtr display);

        [LibraryImport("libX11.so.6")]
        public static partial int XConnectionNumber(IntPtr display);

        [LibraryImport("libX11.so.6")]
        public static partial UIntPtr XDefaultRootWindow(IntPtr display);

        [LibraryImport("libX11.so.6")]
        public static partial int XQueryExtension(IntPtr display, byte* name, int* opcode, int* firstEvent, int* firstError);

        [LibraryImport("libX11.so.6")]
        public static partial int XPending(IntPtr display);

        [LibraryImport("libX11.so.6")]
        public static partial int XNextEvent(IntPtr display, XEvent* xEvent);

        [LibraryImport("libX11.so.6")]
        public static partial int XGetEventData(IntPtr display, XEvent* xEvent);

        [LibraryImport("libX11.so.6")]
        public static partial void XFreeEventData(IntPtr display, XEvent* xEvent);

        [LibraryImport("libXi.so.6")]
        public static partial int XIQueryVersion(IntPtr display, int* major, int* minor);

        [LibraryImport("libXi.so.6")]
        public static partial int XISelectEvents(IntPtr display, UIntPtr window, XIEventMask* masks, int maskCount);

        [LibraryImport("libc")]
        public static partial int poll(PollFd* fds, ulong count, int timeout);
    }
}
#endif
