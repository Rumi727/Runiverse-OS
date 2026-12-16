#nullable enable
using System.Runtime.InteropServices;
// ReSharper disable All 좀 닥 쳐 시 발 새 끼 야

namespace RuniOS.Inputs.Linux
{
    sealed unsafe partial class X11InputListener
    {
        static partial class Native
        {
            public const int DestroyNotify = 17;
            public const int ConfigureNotify = 22;
            public const int GenericEvent = 35;

            public const long StructureNotifyMask = 1 << 17;
            public const ulong PointerRoot = 1;

            public const int XI_RawKeyPress = 13;
            public const int XI_RawKeyRelease = 14;
            public const int XI_RawButtonPress = 15;
            public const int XI_RawButtonRelease = 16;
            public const int XI_RawMotion = 17;

            public const int XIAllDevices = 0;
            public const int XIAllMasterDevices = 1;

            public const int XIValuatorClass = 2;
            public const int XIModeRelative = 0;

            public const short POLLIN = 1;

            /// <summary>64비트 XEvent(XGenericEventCookie)의 필요한 필드만 나타냅니다.</summary>
            [StructLayout(LayoutKind.Explicit, Size = 192)]
            public struct XEvent
            {
                [FieldOffset(0)] public int type;
                [FieldOffset(32)] public int extension;
                [FieldOffset(48)] public void* data;
            }

            /// <summary>64비트 XIRawEvent의 필요한 필드만 나타냅니다.</summary>
            [StructLayout(LayoutKind.Explicit)]
            public struct XIRawEvent
            {
                [FieldOffset(36)] public int evtype;
                [FieldOffset(40)] public ulong time;
                [FieldOffset(48)] public int deviceid;
                [FieldOffset(52)] public int sourceid;
                [FieldOffset(56)] public int detail;
                [FieldOffset(64)] public int mask_len;
                [FieldOffset(72)] public byte* mask;
                [FieldOffset(88)] public double* raw_values;
            }

            [StructLayout(LayoutKind.Sequential)]
            public struct XIEventMask
            {
                public int deviceid;
                public int mask_len;
                public byte* mask;
            }

            [StructLayout(LayoutKind.Sequential)]
            public struct XIDeviceInfo
            {
                public int deviceid;
                public byte* name;
                public int use;
                public int attachment;
                public int enabled;
                public int num_classes;
                public XIValuatorClassInfo** classes;
            }

            /// <summary>64비트 XIValuatorClassInfo의 필요한 필드만 나타냅니다. type이 XIValuatorClass가 아니면 나머지 필드는 유효하지 않습니다.</summary>
            [StructLayout(LayoutKind.Explicit)]
            public struct XIValuatorClassInfo
            {
                [FieldOffset(0)] public int type;
                [FieldOffset(8)] public int number;
                [FieldOffset(52)] public int mode;
            }

            /// <summary>64비트 XConfigureEvent의 필요한 필드만 나타냅니다.</summary>
            [StructLayout(LayoutKind.Explicit)]
            public struct XConfigureEvent
            {
                [FieldOffset(40)] public UIntPtr window;
                [FieldOffset(56)] public int width;
                [FieldOffset(60)] public int height;
            }

            [StructLayout(LayoutKind.Sequential)]
            public struct XIButtonState
            {
                public int mask_len;
                public byte* mask;
            }

            /// <summary>XIModifierState이며, XIGroupState도 같은 타입입니다.</summary>
            [StructLayout(LayoutKind.Sequential)]
            public struct XIModifierState
            {
                public int @base;
                public int latched;
                public int locked;
                public int effective;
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

            [LibraryImport("libX11.so.6")]
            public static partial int XFree(void* data);

            [LibraryImport("libX11.so.6")]
            public static partial int XQueryKeymap(IntPtr display, byte* keys);

            [LibraryImport("libX11.so.6")]
            public static partial int XGetInputFocus(IntPtr display, UIntPtr* focus, int* revertTo);

            [LibraryImport("libX11.so.6")]
            public static partial int XSelectInput(IntPtr display, UIntPtr window, long eventMask);

            [LibraryImport("libX11.so.6")]
            public static partial int XGetGeometry(IntPtr display, UIntPtr window, UIntPtr* root, int* x, int* y, uint* width, uint* height, uint* borderWidth, uint* depth);

            [LibraryImport("libXi.so.6")]
            public static partial int XIQueryPointer(IntPtr display, int device, UIntPtr window, UIntPtr* root, UIntPtr* child, double* rootX, double* rootY, double* x, double* y, XIButtonState* buttons, XIModifierState* modifiers, XIModifierState* group);

            [LibraryImport("libXi.so.6")]
            public static partial int XIQueryVersion(IntPtr display, int* major, int* minor);

            [LibraryImport("libXi.so.6")]
            public static partial int XISelectEvents(IntPtr display, UIntPtr window, XIEventMask* masks, int maskCount);

            [LibraryImport("libXi.so.6")]
            public static partial XIDeviceInfo* XIQueryDevice(IntPtr display, int device, int* count);

            [LibraryImport("libXi.so.6")]
            public static partial void XIFreeDeviceInfo(XIDeviceInfo* info);

            [LibraryImport("libc")]
            public static partial int poll(PollFd* fds, ulong count, int timeout);
        }
    }
}
