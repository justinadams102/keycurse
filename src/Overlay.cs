using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;
using Pixel = System.Drawing.Point;
using Box = System.Drawing.Rectangle;

namespace Keycurse
{
    internal sealed class Overlay : Window
    {
        private readonly GridSurface surface = new GridSurface();
        private readonly IntPtr hwnd;
        private readonly Action<string> notify;
        private readonly Func<PointerAction, Pixel, string> perform;
        private IntPtr previous;
        private Pixel openingCursor;
        private Screen[] monitors;
        private int monitor;
        private AimGrid lastTurn;
        private string lastDisplay;
        private bool active;
        private Key pending;
        public string Shortcut { get; private set; }
        public event Action Opening;
        public event Action HelpRequested;

        public Overlay(Action<string> notify, Func<PointerAction, Pixel, string> perform)
        {
            this.notify = notify;
            this.perform = perform;
            Title = "Keycurse grid";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Cursor = Cursors.None;
            Content = surface;
            hwnd = new WindowInteropHelper(this).EnsureHandle();
            HwndSource.FromHwnd(hwnd).AddHook(Messages);
            foreach (char letter in "GKJ")
            {
                if (!Native.RegisterHotKey(hwnd, Native.ShortcutId, Native.CtrlAltNoRepeat, letter)) continue;
                Shortcut = "Ctrl + Alt + " + letter;
                break;
            }
            Deactivated += delegate { Cancel(false); };
            PreviewMouseDown += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                Cancel(true);
            };
        }

        private IntPtr Messages(IntPtr window, int message, IntPtr id, IntPtr data, ref bool handled)
        {
            if (message == Native.HotKeyMessage && id.ToInt32() == Native.ShortcutId)
            {
                handled = true;
                Toggle();
            }
            else if (message == Native.DisplayChangeMessage)
                Cancel(true);
            return IntPtr.Zero;
        }

        public void Toggle()
        {
            if (active) { Cancel(true); return; }
            if (Opening != null) Opening();
            previous = Native.GetForegroundWindow();
            if (!Native.GetCursorPos(out openingCursor)) return;
            monitors = Screen.AllScreens.OrderBy(s => s.Bounds.X).ThenBy(s => s.Bounds.Y).ToArray();
            monitor = Math.Max(0, Array.FindIndex(monitors, s => s.Bounds.Contains(openingCursor)));
            active = true;
            pending = Key.None;
            surface.Peek = false;
            surface.CanRecall = lastTurn != null && LastMonitor() >= 0;
            if (!Position()) return;
            Show();
            Activate();
            Focus();
            if (Native.GetForegroundWindow() != hwnd)
            {
                Cancel(false);
                notify("The grid couldn't get keyboard focus. Close any open menu and try again.");
            }
        }

        private int LastMonitor()
        {
            return Array.FindIndex(monitors, s => s.DeviceName == lastDisplay && s.Bounds == lastTurn.Bounds);
        }

        private bool Position(AimGrid restored = null)
        {
            Box bounds = monitors[monitor].Bounds;
            surface.MonitorCount = monitors.Length;
            surface.MonitorNumber = monitor + 1;
            surface.Grid = restored ?? new AimGrid(bounds, openingCursor);
            surface.InvalidateVisual();
            const uint noActivate = 0x10;
            if (Native.SetWindowPos(hwnd, new IntPtr(-1), bounds.X, bounds.Y, bounds.Width, bounds.Height, noActivate))
                return true;
            Cancel(true);
            notify("Unable to place the grid on this display.");
            return false;
        }

        // The only system-wide registration is the activation shortcut. All aiming
        // keys are ordinary window events, scoped to this focused, visible window.
        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (!active) return;
            if (e.Key == Key.System) return; // keep Alt+Tab and Alt+F4 available
            e.Handled = true;
            if (e.Key == Key.Escape)
            {
                pending = Key.Escape;
                return;
            }
            if (pending != Key.None) return;
            if (e.Key == Key.F1 && !e.IsRepeat) { pending = Key.F1; return; }
            if (e.Key == Key.G && Keyboard.Modifiers == ModifierKeys.None && !e.IsRepeat)
            {
                surface.Pairs = !surface.Pairs;
                surface.InvalidateVisual();
                return;
            }
            if (e.Key == Key.H) { surface.Peek = true; surface.InvalidateVisual(); return; }
            if (e.Key == Key.Tab && !e.IsRepeat && monitors.Length > 1)
            {
                surface.CanRecall = false;
                monitor = (monitor + (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1)
                    + monitors.Length) % monitors.Length;
                Position();
                return;
            }
            if (Navigate(e.Key, Keyboard.Modifiers, e.IsRepeat)) return;
            if (!e.IsRepeat && Controls.ActionFor(e.Key) != PointerAction.None &&
                Keyboard.Modifiers == ModifierKeys.None)
                pending = e.Key;
        }

        internal bool Navigate(Key key, ModifierKeys modifiers, bool repeated)
        {
            if (!active) return false;
            if (surface.CanRecall && Controls.IsRedo(key, modifiers) && !repeated)
            {
                surface.CanRecall = false;
                int savedMonitor = LastMonitor();
                if (savedMonitor < 0) return true;
                monitor = savedMonitor;
                Position(lastTurn.CopyPath());
                return true;
            }
            if (!Controls.Navigate(surface.Grid, key, modifiers, repeated)) return false;
            surface.CanRecall = false;
            surface.InvalidateVisual();
            return true;
        }

        protected override void OnPreviewKeyUp(KeyEventArgs e)
        {
            if (!active) return;
            e.Handled = true;
            if (e.Key == Key.H) { surface.Peek = false; surface.InvalidateVisual(); }
            // Finish on release so holding Enter cannot type into the destination.
            Key released = e.Key == Key.System ? e.SystemKey : e.Key;
            if (pending == Key.None || released != pending) return;
            if (pending == Key.Escape) { Cancel(true); return; }
            if (pending == Key.F1)
            {
                Cancel(true);
                if (HelpRequested != null) HelpRequested();
                return;
            }
            if (Keyboard.Modifiers != ModifierKeys.None || Native.GetForegroundWindow() != hwnd)
            {
                pending = Key.None;
                return;
            }
            AimGrid completed = surface.Grid.CopyPath();
            string display = monitors[monitor].DeviceName;
            PointerAction action = Controls.ActionFor(pending);
            Cancel(true);
            string error = perform(action, completed.Aim);
            if (error != null) notify(error);
            else
            {
                lastTurn = completed;
                lastDisplay = display;
            }
        }

        public void Cancel(bool restore)
        {
            if (!active) return;
            active = false;
            pending = Key.None;
            restore = restore && Native.GetForegroundWindow() == hwnd;
            Hide();
            if (restore && previous != IntPtr.Zero) Native.SetForegroundWindow(previous);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (active)
            {
                e.Cancel = true;
                Cancel(true);
            }
            base.OnClosing(e);
        }

        public void ReleaseShortcut()
        {
            if (Shortcut != null) Native.UnregisterHotKey(hwnd, Native.ShortcutId);
        }
    }
}
