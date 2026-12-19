using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Keycurse
{
    internal static class Native
    {
        public const int HotKeyMessage = 0x0312, DisplayChangeMessage = 0x007E;
        public const uint CtrlAltNoRepeat = 0x4003;
        public const int ShortcutId = 1;

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")]
        internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        internal static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y,
            int width, int height, uint flags);
        [DllImport("user32.dll")]
        internal static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")]
        internal static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")]
        private static extern uint SendInput(uint count, MouseInput[] inputs, int size);

        // Native INPUT has a DWORD discriminator followed by an aligned union.
        // The MOUSEINPUT variant occupies the full union on x86 and x64.
        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput
        {
            public uint type;
            public MouseData mouse;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseData
        {
            public int x, y;
            public uint data, flags, time;
            public UIntPtr extra;
        }

        private static MouseInput Button(uint flags)
        {
            return new MouseInput { mouse = new MouseData { flags = flags } };
        }

        public static string Perform(PointerAction action, Point point)
        {
            if (action == PointerAction.None) return null;
            Point actual;
            if (!SetCursorPos(point.X, point.Y) || !GetCursorPos(out actual) || actual != point)
                return "Windows restricted the pointer position. No click was sent.";
            if (action == PointerAction.Move) return null;

            const uint left = 0x02, right = 0x08, middle = 0x20;
            uint down = action == PointerAction.RightClick ? right :
                action == PointerAction.MiddleClick ? middle : left;
            uint up = down << 1;
            MouseInput[] events = action == PointerAction.DoubleClick
                ? new[] { Button(down), Button(up), Button(down), Button(up) }
                : new[] { Button(down), Button(up) };
            int size = Marshal.SizeOf(typeof(MouseInput));
            uint sent = SendInput((uint)events.Length, events, size);
            if (sent == events.Length) return null;
            if (sent % 2 != 0) SendInput(1, new[] { Button(up) }, size);
            return "Windows blocked the click. Try a regular, non-administrator window.";
        }
    }
}
