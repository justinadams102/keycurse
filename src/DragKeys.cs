using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace Keycurse
{
    // The target must keep focus and mouse capture. Reserve just the grid
    // shortcuts for this drag, including Enter and Esc before pressing down.
    internal sealed class DragKeys
    {
        private readonly IntPtr hwnd;
        private readonly HashSet<int> registered = new HashSet<int>();

        public DragKeys(IntPtr hwnd) { this.hwnd = hwnd; }

        public static int Id(Key key, ModifierKeys modifiers)
        {
            return 0x1000 | ((int)modifiers << 8) | KeyInterop.VirtualKeyFromKey(key);
        }

        public bool Resolve(int id, out Key key, out ModifierKeys modifiers)
        {
            key = KeyInterop.KeyFromVirtualKey(id & 255);
            modifiers = (ModifierKeys)((id >> 8) & 15);
            return registered.Contains(id);
        }

        public static bool IsDown(Key key)
        {
            return Native.GetAsyncKeyState(KeyInterop.VirtualKeyFromKey(key)) < 0;
        }

        public string Register()
        {
            foreach (var modifiers in new[] { ModifierKeys.None, ModifierKeys.Shift,
                Controls.UndoModifiers, Controls.RedoModifiers })
            {
                foreach (Key key in Keys(modifiers))
                {
                    const uint noRepeat = 0x4000;
                    uint flags = (uint)modifiers | (Controls.IsArrow(key) ? 0 : noRepeat);
                    int id = Id(key, modifiers);
                    if (!Native.RegisterHotKey(hwnd, id, flags, (uint)KeyInterop.VirtualKeyFromKey(key)))
                    {
                        Unregister();
                        string prefix = modifiers == ModifierKeys.None ? "" : modifiers + " + ";
                        return "Cannot start a drag. Another shortcut is using " + prefix + key + ".";
                    }
                    registered.Add(id);
                }
            }
            return null;
        }

        private static IEnumerable<Key> Keys(ModifierKeys modifiers)
        {
            if (Controls.NudgeSize(modifiers) != 0)
            {
                yield return Key.Left;
                yield return Key.Right;
                yield return Key.Up;
                yield return Key.Down;
            }
            if ((modifiers & ModifierKeys.Control) != 0) { yield return Key.Z; yield break; }
            yield return Key.Tab;
            if (modifiers == ModifierKeys.Shift) yield break;
            foreach (Key key in new[] { Key.Enter, Key.Escape, Key.Back, Key.Home, Key.G, Key.H,
                Key.F1, Key.Space, Key.R, Key.F, Key.M })
                yield return key;
            for (Key key = Key.A; key <= Key.Z; key++)
                if (Controls.CellIndex(key) >= 0) yield return key;
            for (Key key = Key.NumPad1; key <= Key.NumPad9; key++) yield return key;
        }

        public void Unregister()
        {
            foreach (int id in registered) Native.UnregisterHotKey(hwnd, id);
            registered.Clear();
        }
    }
}
