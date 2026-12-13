#nullable enable
using UnityEngine.InputSystem;

namespace RuniOS.Inputs.Linux
{
    static class X11KeyMap
    {
        /// <summary>
        /// X11 키코드를 같은 위치의 키로 바꾸며, 대응하는 키가 없으면 <see cref="Key.None"/>을 반환합니다.
        /// </summary>
        /// <remarks>
        /// X11 키코드는 리눅스 커널의 키코드(KEY_*)에 8을 더한 값입니다.
        /// </remarks>
        public static Key ToKey(int keycode) => keycode switch
        {
            9 => Key.Escape,
            10 => Key.Digit1,
            11 => Key.Digit2,
            12 => Key.Digit3,
            13 => Key.Digit4,
            14 => Key.Digit5,
            15 => Key.Digit6,
            16 => Key.Digit7,
            17 => Key.Digit8,
            18 => Key.Digit9,
            19 => Key.Digit0,
            20 => Key.Minus,
            21 => Key.Equals,
            22 => Key.Backspace,

            23 => Key.Tab,
            24 => Key.Q,
            25 => Key.W,
            26 => Key.E,
            27 => Key.R,
            28 => Key.T,
            29 => Key.Y,
            30 => Key.U,
            31 => Key.I,
            32 => Key.O,
            33 => Key.P,
            34 => Key.LeftBracket,
            35 => Key.RightBracket,
            36 => Key.Enter,

            66 => Key.CapsLock,
            38 => Key.A,
            39 => Key.S,
            40 => Key.D,
            41 => Key.F,
            42 => Key.G,
            43 => Key.H,
            44 => Key.J,
            45 => Key.K,
            46 => Key.L,
            47 => Key.Semicolon,
            48 => Key.Quote,
            49 => Key.Backquote,
            51 => Key.Backslash,

            50 => Key.LeftShift,
            52 => Key.Z,
            53 => Key.X,
            54 => Key.C,
            55 => Key.V,
            56 => Key.B,
            57 => Key.N,
            58 => Key.M,
            59 => Key.Comma,
            60 => Key.Period,
            61 => Key.Slash,
            62 => Key.RightShift,

            37 => Key.LeftCtrl,
            133 => Key.LeftMeta,
            64 => Key.LeftAlt,
            65 => Key.Space,
            108 => Key.RightAlt,
            134 => Key.RightMeta,
            135 => Key.ContextMenu,
            105 => Key.RightCtrl,

            67 => Key.F1,
            68 => Key.F2,
            69 => Key.F3,
            70 => Key.F4,
            71 => Key.F5,
            72 => Key.F6,
            73 => Key.F7,
            74 => Key.F8,
            75 => Key.F9,
            76 => Key.F10,
            95 => Key.F11,
            96 => Key.F12,
            191 => Key.F13,
            192 => Key.F14,
            193 => Key.F15,
            194 => Key.F16,
            195 => Key.F17,
            196 => Key.F18,
            197 => Key.F19,
            198 => Key.F20,
            199 => Key.F21,
            200 => Key.F22,
            201 => Key.F23,
            202 => Key.F24,

            107 => Key.PrintScreen,
            78 => Key.ScrollLock,
            127 => Key.Pause,

            118 => Key.Insert,
            110 => Key.Home,
            112 => Key.PageUp,
            119 => Key.Delete,
            115 => Key.End,
            117 => Key.PageDown,

            111 => Key.UpArrow,
            113 => Key.LeftArrow,
            116 => Key.DownArrow,
            114 => Key.RightArrow,

            77 => Key.NumLock,
            106 => Key.NumpadDivide,
            63 => Key.NumpadMultiply,
            82 => Key.NumpadMinus,
            86 => Key.NumpadPlus,
            104 => Key.NumpadEnter,
            125 => Key.NumpadEquals,
            91 => Key.NumpadPeriod,
            90 => Key.Numpad0,
            87 => Key.Numpad1,
            88 => Key.Numpad2,
            89 => Key.Numpad3,
            83 => Key.Numpad4,
            84 => Key.Numpad5,
            85 => Key.Numpad6,
            79 => Key.Numpad7,
            80 => Key.Numpad8,
            81 => Key.Numpad9,

            172 => Key.MediaPlayPause,

            _ => Key.None
        };
    }
}
