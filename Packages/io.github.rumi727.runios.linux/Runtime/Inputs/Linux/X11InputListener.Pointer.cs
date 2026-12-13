#nullable enable
namespace RuniOS.Inputs.Linux
{
    sealed unsafe partial class X11InputListener
    {
        /// <summary>
        /// 포인터의 현재 화면 좌표를 가져옵니다. 마우스의 raw 이벤트에는 위치가 없어서 서버에 물어봅니다.
        /// </summary>
        bool TryGetPointerPosition(int device, out Vector2 position)
        {
#if UNITY_EDITOR
            if (PointerView.editor is { } view && TryQueryPointer(device, Native.XDefaultRootWindow(display), out Vector2 desktopPosition))
            {
                position = view.ToView(desktopPosition);
                return true;
            }
#else
            if (TryUpdateWindow() && TryQueryPointer(device, window, out Vector2 windowPosition))
            {
                // The resolution of the game can differ from the size of its window in full screen.
                position = new Vector2(windowPosition.x * screenWidth / windowWidth, (windowHeight - 1 - windowPosition.y) * screenHeight / windowHeight);
                return true;
            }
#endif

            position = default;
            return false;
        }

        /// <param name="window">좌표의 기준이 될 창입니다. 왼쪽 위가 원점입니다.</param>
        bool TryQueryPointer(int device, UIntPtr window, out Vector2 position)
        {
            UIntPtr root, child;
            double rootX, rootY, x, y;
            Native.XIButtonState buttons = default;
            Native.XIModifierState modifiers, group;

            bool sameScreen = Native.XIQueryPointer(display, device, window, &root, &child, &rootX, &rootY, &x, &y, &buttons, &modifiers, &group) != 0;
            if (buttons.mask != null)
                Native.XFree(buttons.mask);

            position = new Vector2((float)x, (float)y);
            return sameScreen;
        }

#if !UNITY_EDITOR
        // Written by the main thread, read by the input thread.
        volatile int screenWidth;
        volatile int screenHeight;

        // The window of the game. Its position is not needed, because the pointer is queried relative to it.
        UIntPtr window;
        int windowWidth;
        int windowHeight;

        void UpdateScreenSize()
        {
            screenWidth = Screen.width;
            screenHeight = Screen.height;
        }

        /// <summary>
        /// 게임 창을 아직 모르면 찾습니다. 포커스가 있을 때만 호출되므로, 포커스된 창이 게임 창입니다.
        /// </summary>
        bool TryUpdateWindow()
        {
            if (window != UIntPtr.Zero)
                return true;

            UIntPtr focusedWindow;
            int revertTo;
            Native.XGetInputFocus(display, &focusedWindow, &revertTo);

            // None and PointerRoot are not windows.
            if ((ulong)focusedWindow <= Native.PointerRoot)
                return false;

            UIntPtr root;
            int x, y;
            uint width, height, borderWidth, depth;
            Native.XSelectInput(display, focusedWindow, Native.StructureNotifyMask);
            if (Native.XGetGeometry(display, focusedWindow, &root, &x, &y, &width, &height, &borderWidth, &depth) == 0)
                return false;

            window = focusedWindow;
            windowWidth = (int)width;
            windowHeight = (int)height;

            return true;
        }

        bool HandleWindowEvent(Native.XEvent* xEvent)
        {
            switch (xEvent->type)
            {
                case Native.ConfigureNotify:
                {
                    Native.XConfigureEvent* configureEvent = (Native.XConfigureEvent*)xEvent;
                    if (configureEvent->window == window)
                    {
                        windowWidth = configureEvent->width;
                        windowHeight = configureEvent->height;
                    }

                    return true;
                }
                case Native.DestroyNotify:
                {
                    window = UIntPtr.Zero;
                    return true;
                }
                default:
                    return false;
            }
        }
#endif
    }
}
