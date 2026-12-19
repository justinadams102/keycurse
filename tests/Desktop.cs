using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Pixel = System.Drawing.Point;
using Box = System.Drawing.Rectangle;
using Screen = System.Windows.Forms.Screen;

namespace Keycurse
{
    internal static partial class Tests
    {
        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Pixel pt);
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out Edges bounds);
        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hwnd, int message, IntPtr key, IntPtr flags);
        [StructLayout(LayoutKind.Sequential)]
        private struct Edges { public int Left, Top, Right, Bottom; }

        private static void Pump(int ms)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        private static void Press(IntPtr hwnd, Key key)
        {
            Check(Native.GetForegroundWindow() == hwnd, "Test window lost focus before " + key);
            var vk = new IntPtr(KeyInterop.VirtualKeyFromKey(key));
            // Address only our own window. Never send keyboard events to other applications.
            Check(PostMessage(hwnd, 0x0100, vk, new IntPtr(1)), "Key down failed");
            Check(PostMessage(hwnd, 0x0101, vk, new IntPtr(unchecked((int)0xC0000001))), "Key up failed");
            Pump(85);
        }

        private static void CheckBounds(IntPtr hwnd, Box expected)
        {
            Edges r;
            Check(GetWindowRect(hwnd, out r), "GetWindowRect failed");
            Box actual = Box.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            Check(actual == expected, "Expected " + expected + " but found " + actual);
            Console.WriteLine("PASS  Physical overlay fits " + actual);
        }

        private static void Desktop()
        {
            Pixel saved;
            Check(Native.GetCursorPos(out saved), "No interactive desktop");
            IntPtr original = Native.GetForegroundWindow();
            Box screen = Screen.FromPoint(saved).Bounds;
            Pixel center = AimGrid.Center(screen);
            var target = new Window {
                Title = "Keycurse input test", WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize, Width = 360, Height = 200,
                Background = Brushes.MidnightBlue,
                Content = new System.Windows.Controls.TextBlock {
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Foreground = Brushes.White, Text = "Keycurse  /  Testing pointer actions"
                }
            };
            int left = 0, right = 0, middle = 0, doubles = 0;
            target.PreviewMouseDown += delegate(object sender, MouseButtonEventArgs e) {
                if (e.ChangedButton == MouseButton.Left) ++left;
                if (e.ChangedButton == MouseButton.Right) ++right;
                if (e.ChangedButton == MouseButton.Middle) ++middle;
                if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2) ++doubles;
                e.Handled = true;
            };
            IntPtr receiver = new WindowInteropHelper(target).EnsureHandle();
            string warning = null;
            int actions = 0;
            // Exercise replay across displays with a simulated destination first.
            bool simulate = true;
            int simulated = 0;
            var overlay = new Overlay(msg => warning = msg, (action, pixel) => {
                if (simulate) { ++simulated; return null; }
                // The live mouse can only be sent to the verified, blank test surface.
                if (WindowFromPoint(pixel) != receiver || Native.GetForegroundWindow() != receiver ||
                    Math.Abs(pixel.X - center.X) > 20 || Math.Abs(pixel.Y - center.Y) > 20)
                    return "Test stopped because the input target was not our test window.";
                ++actions;
                return Native.Perform(action, pixel);
            });
            IntPtr hwnd = new WindowInteropHelper(overlay).Handle;
            bool moved = false;
            try
            {
                Check(overlay.Shortcut != null, "All shortcuts busy");
                Console.WriteLine("PASS  Windows registered " + overlay.Shortcut);
                target.Show();
                Native.SetWindowPos(receiver, IntPtr.Zero, center.X - 180, center.Y - 100, 360, 200, 0);
                target.Activate();
                Pump(350);
                if (Native.GetForegroundWindow() != receiver)
                {
                    var label = (System.Windows.Controls.TextBlock)target.Content;
                    label.Text = "Focus this test window to continue";
                    Console.WriteLine("Waiting for focus on the Keycurse input test window.");
                    for (int i = 0; i < 200 && Native.GetForegroundWindow() != receiver; i++)
                        Pump(100);
                    label.Text = "Keycurse  /  Testing pointer actions";
                    Pump(200);
                    left = right = middle = doubles = 0;
                }
                Check(Native.GetForegroundWindow() == receiver,
                    "Windows did not grant focus to the test window. Run this test from an active terminal.");
                Check(WindowFromPoint(center) == receiver, "Another window covers the test target.");
                Action open = delegate {
                    Check(Native.GetForegroundWindow() == receiver, "Focus did not return to the test window");
                    PostMessage(hwnd, Native.HotKeyMessage, new IntPtr(Native.ShortcutId), IntPtr.Zero);
                    Pump(160);
                    Check(warning == null && overlay.IsVisible && Native.GetForegroundWindow() == hwnd,
                        warning ?? "Grid did not open");
                };
                // Provide modifiers to the window handler directly. Posting WM_KEYDOWN
                // to the test window does not change Windows' global modifier state.
                Action<ModifierKeys> history = modifiers => {
                    Check(overlay.Navigate(Key.Z, modifiers, false), "History shortcut wasn't handled");
                    Pump(85);
                };
                open();
                var view = (GridSurface)overlay.Content;
                Check(view.Grid.Aim == saved && !view.Grid.Nudged, "Initial crosshair not on pointer");
                var monitors = Screen.AllScreens.Select(s => s.Bounds).OrderBy(s => s.X).ThenBy(s => s.Y).ToArray();
                int first = Array.IndexOf(monitors, screen);
                for (int i = 0; i < monitors.Length; ++i)
                {
                    CheckBounds(hwnd, monitors[(first + i) % monitors.Length]);
                    if (monitors.Length > 1) Press(hwnd, Key.Tab);
                }
                Press(hwnd, Key.G);
                Check(view.Pairs, "Pair mode didn't turn on");
                Check(view.Grid.Aim == saved && view.MeasurePairs().HasValue, "Tab back should keep the cursor and labels");
                history(Controls.RedoModifiers);
                Check(!view.CanRecall && view.Grid.Depth == 0 && simulated == 0, "First turn has no history");
                Press(hwnd, Key.E);
                Press(hwnd, Key.A);
                Check(view.Grid.Area == AimGrid.Cell(AimGrid.Cell(screen, 2), 3), "EA didn't select the previewed area");
                Press(hwnd, Key.Escape);
                Pixel cursor = saved;
                Check(!overlay.IsVisible && actions == 0 && Native.GetCursorPos(out cursor) && saved == cursor,
                    "Escape should leave the pointer untouched");
                Console.WriteLine("PASS  Display switching, pair selection and cancel");
                open();
                Check(!view.CanRecall, "Cancelled turn should not be saved");
                if (monitors.Length > 1) Press(hwnd, Key.Tab);
                Press(hwnd, Key.E);
                Press(hwnd, Key.A);
                Press(hwnd, Key.Left);
                Box savedBounds = view.Grid.Bounds;
                Box savedArea = view.Grid.Area;
                Pixel savedAim = view.Grid.Aim;
                Press(hwnd, Key.Enter);
                Check(!overlay.IsVisible && simulated == 1, "Failed to complete the simulated turn");
                open();
                Check(view.CanRecall, "Previous turn missing on activation");
                history(Controls.RedoModifiers);
                CheckBounds(hwnd, savedBounds);
                Check(overlay.IsVisible && view.Grid.Area == savedArea && view.Grid.Aim == savedAim &&
                    view.Grid.Depth == 2 && simulated == 1, "Replay lost the path or sent a click");
                history(Controls.UndoModifiers);
                history(Controls.UndoModifiers);
                Check(view.Grid.Depth == 1 && view.Grid.CanRedo, "Cannot edit recalled path");
                history(Controls.RedoModifiers);
                Check(view.Grid.Area == savedArea && !view.Grid.Nudged, "Redo must restore only one step");
                history(Controls.RedoModifiers);
                Check(view.Grid.Aim == savedAim, "Redo lost the arrow adjustment");
                Press(hwnd, Key.Home);
                history(Controls.RedoModifiers);
                Check(view.Grid.Depth == 0 && simulated == 1, "Home must not re-enable last turn recall");
                Press(hwnd, Key.Escape);
                open();
                history(Controls.RedoModifiers);
                Check(view.Grid.Aim == savedAim && simulated == 1, "Cancel overwrote the last completed turn");
                Press(hwnd, Key.Escape);
                Console.WriteLine("PASS  Replay across displays, cancel, editable history, no repeated clicks");
                simulate = false;
                open();
                Check(view.Pairs, "Pair preference didn't last");
                Press(hwnd, Key.G);
                Press(hwnd, Key.S);
                Press(hwnd, Key.Right);
                moved = true;
                Press(hwnd, Key.Space);
                Check(warning == null && Native.GetCursorPos(out cursor) && cursor.X == center.X + 1 &&
                    cursor.Y == center.Y && actions == 1 && left + right + middle == 0, warning ?? "Move failed");
                Console.WriteLine("PASS  Nudge and move without clicking");
                open();
                Check(view.Grid.Depth == 0 && view.Grid.Aim == cursor, "Reopen at current pointer");
                Press(hwnd, Key.Down);
                Press(hwnd, Key.Space);
                Check(warning == null && Native.GetCursorPos(out cursor) && cursor.X == center.X + 1 &&
                    cursor.Y == center.Y + 1 && actions == 2 && left + right + middle == 0,
                    warning ?? "First key should nudge from the pointer without selecting a cell");
                Console.WriteLine("PASS  Reopen and nudge from the last pointer position with no grid keys");
                foreach (Key key in new[] { Key.Enter, Key.R, Key.M, Key.F })
                {
                    open();
                    Press(hwnd, key);
                    Check(warning == null, warning);
                }
                Check(actions == 6 && left == 3 && right == 1 && middle == 1 && doubles == 1,
                    String.Format("Unexpected mouse counts L {0}, R {1}, M {2}, double {3}", left, right, middle, doubles));
                Console.WriteLine("PASS  Real left, right, middle and double clicks reached the isolated test window");
                bool help = false;
                overlay.HelpRequested += delegate { help = true; };
                open();
                Press(hwnd, Key.F1);
                Check(help && !overlay.IsVisible && actions == 6, "F1 didn't close the overlay safely");
                Console.WriteLine("PASS  Keyboard shortcut for help");
            }
            finally
            {
                overlay.Cancel(false);
                overlay.ReleaseShortcut();
                overlay.Close();
                Pixel current;
                if (moved && Native.GetCursorPos(out current) && WindowFromPoint(current) == receiver)
                    Native.SetCursorPos(saved.X, saved.Y);
                bool restore = Native.GetForegroundWindow() == receiver;
                target.Close();
                if (restore && original != IntPtr.Zero) Native.SetForegroundWindow(original);
            }
        }
    }
}
