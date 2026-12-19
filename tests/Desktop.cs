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
        private static extern bool GetWindowRect(IntPtr hwnd, out Edges bounds);
        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hwnd, int message, IntPtr key, IntPtr flags);
        [DllImport("user32.dll")]
        private static extern bool GetKeyboardState([Out] byte[] state);
        [DllImport("user32.dll")]
        private static extern bool SetKeyboardState(byte[] state);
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

        private static void Press(IntPtr hwnd, Key key, bool quick = false)
        {
            Check(Native.GetForegroundWindow() == hwnd, "Test window lost focus before " + key);
            var vk = new IntPtr(KeyInterop.VirtualKeyFromKey(key));
            // Address only our own window. Never send keyboard events to other applications.
            Check(PostMessage(hwnd, 0x0100, vk, new IntPtr(1)), "Key down failed");
            Check(PostMessage(hwnd, 0x0101, vk, new IntPtr(unchecked((int)0xC0000001))), "Key up failed");
            Pump(key == Key.Enter && !quick ? Overlay.DoubleTapMs + 100 : 85);
        }

        private static void DragKey(IntPtr hwnd, Key key, ModifierKeys modifiers = ModifierKeys.None)
        {
            Check(Native.LeftDown, "Left button released before " + key);
            Check(PostMessage(hwnd, Native.HotKeyMessage, new IntPtr(DragKeys.Id(key, modifiers)), IntPtr.Zero),
                "Could not deliver drag shortcut");
            Pump(85);
        }

        private static void PressHistory(IntPtr hwnd, bool redo)
        {
            // WPF looks up modifiers on the calling UI thread. Supply them only
            // to this test thread and let the real PreviewKeyDown handle Z.
            var saved = new byte[256];
            Check(GetKeyboardState(saved), "Cannot save the test thread's keyboard state");
            var local = (byte[])saved.Clone();
            local[0x11] = local[KeyInterop.VirtualKeyFromKey(Key.LeftCtrl)] = 0x80;
            if (redo) local[0x10] = local[KeyInterop.VirtualKeyFromKey(Key.LeftShift)] = 0x80;
            try
            {
                Check(SetKeyboardState(local), "Cannot set test modifiers");
                var expected = redo ? ModifierKeys.Control | ModifierKeys.Shift : ModifierKeys.Control;
                Check(Keyboard.Modifiers == expected, "Unexpected keyboard modifiers");
                Press(hwnd, Key.Z);
            }
            finally
            {
                Check(SetKeyboardState(saved), "Cannot restore test modifiers");
            }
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
            int releases = 0, dragged = 0;
            bool testDrag = false;
            Pixel dropped = Pixel.Empty;
            target.PreviewMouseDown += delegate(object sender, MouseButtonEventArgs e) {
                if (e.ChangedButton == MouseButton.Left) ++left;
                if (e.ChangedButton == MouseButton.Right) ++right;
                if (e.ChangedButton == MouseButton.Middle) ++middle;
                if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2) ++doubles;
                if (testDrag && e.ChangedButton == MouseButton.Left) target.CaptureMouse();
                e.Handled = true;
            };
            target.PreviewMouseMove += delegate(object sender, MouseEventArgs e) {
                if (target.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) ++dragged;
            };
            target.PreviewMouseUp += delegate(object sender, MouseButtonEventArgs e) {
                if (e.ChangedButton != MouseButton.Left) return;
                ++releases;
                var point = target.PointToScreen(e.GetPosition(target));
                dropped = new Pixel((int)Math.Round(point.X), (int)Math.Round(point.Y));
                target.ReleaseMouseCapture();
            };
            IntPtr receiver = new WindowInteropHelper(target).EnsureHandle();
            string warning = null;
            int actions = 0;
            // Exercise replay across displays with a simulated destination first.
            bool simulate = true;
            int simulated = 0;
            bool holding = false, blockMove = false;
            var overlay = new Overlay(msg => warning = msg, (action, pixel) => {
                if (simulate) { ++simulated; return null; }
                // A release must always be possible, even after a failed move.
                if (action == PointerAction.ReleaseLeft)
                {
                    Check(holding, "Unmatched button release");
                    string result = Native.Perform(action, pixel);
                    if (result == null) holding = false;
                    return result;
                }
                if (blockMove && action == PointerAction.Move) return "Test blocked move";
                // The live mouse can only be sent to the verified, blank test surface.
                if (Native.WindowFromPoint(pixel) != receiver || Native.GetForegroundWindow() != receiver ||
                    Math.Abs(pixel.X - center.X) > 20 || Math.Abs(pixel.Y - center.Y) > 20)
                    return "Test stopped because the input target was not our test window.";
                ++actions;
                string error = Native.Perform(action, pixel);
                if (action == PointerAction.HoldLeft && error == null) holding = true;
                return error;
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
                    left = right = middle = doubles = releases = 0;
                }
                Check(Native.GetForegroundWindow() == receiver,
                    "Windows did not grant focus to the test window. Run this test from an active terminal.");
                Check(Native.WindowFromPoint(center) == receiver && !Native.LeftDown, "Test target or mouse unavailable.");
                // Focusing the test may have involved moving the mouse.
                Check(Native.GetCursorPos(out saved) && screen.Contains(saved),
                    "Pointer changed displays before the test started. Run again with the mouse idle.");
                Action open = delegate {
                    Check(Native.GetForegroundWindow() == receiver, "Focus did not return to the test window");
                    PostMessage(hwnd, Native.HotKeyMessage, new IntPtr(Native.ShortcutId), IntPtr.Zero);
                    Pump(160);
                    Check(warning == null && overlay.IsVisible && Native.GetForegroundWindow() == hwnd,
                        warning ?? "Grid did not open");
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
                PressHistory(hwnd, true);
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
                PressHistory(hwnd, true);
                CheckBounds(hwnd, savedBounds);
                Check(overlay.IsVisible && view.Grid.Area == savedArea && view.Grid.Aim == savedAim &&
                    view.Grid.Depth == 2 && simulated == 1 && Native.GetCursorPos(out cursor) && cursor == saved,
                    "Replay lost the path, moved the pointer or sent a click");
                PressHistory(hwnd, false);
                Check(view.Grid.Area == savedArea && !view.Grid.Nudged, "Ctrl+Z failed to undo the nudge");
                Press(hwnd, Key.Back);
                Check(view.Grid.Depth == 1 && view.Grid.CanRedo, "Cannot edit recalled path");
                PressHistory(hwnd, true);
                Check(view.Grid.Area == savedArea && !view.Grid.Nudged, "Redo must restore only one step");
                PressHistory(hwnd, true);
                Check(view.Grid.Aim == savedAim, "Redo lost the arrow adjustment");
                Press(hwnd, Key.Home);
                PressHistory(hwnd, true);
                Check(view.Grid.Depth == 0 && simulated == 1, "Home must not re-enable last turn recall");
                Press(hwnd, Key.Escape);
                open();
                PressHistory(hwnd, true);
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

                // Record a real click with a nonempty path, then park the pointer
                // elsewhere in the test window so even an accidental move is visible.
                open();
                Press(hwnd, Key.S);
                Press(hwnd, Key.S);
                Press(hwnd, Key.Left);
                Pixel clicked = view.Grid.Aim;
                Press(hwnd, Key.Enter);
                Check(actions == 7 && left == 4 && Native.GetCursorPos(out cursor) && cursor == clicked,
                    "Expected one real click inside the test window");
                var parked = new Pixel(center.X + 15, center.Y + 12);
                Check(Native.GetForegroundWindow() == receiver && Native.WindowFromPoint(parked) == receiver &&
                    Native.SetCursorPos(parked.X, parked.Y), "Could not park the pointer inside test window");
                open();
                Check(view.Grid.Aim == parked && view.CanRecall, "Fresh grid should start at parked pointer");
                PressHistory(hwnd, true);
                Check(overlay.IsVisible && view.Grid.Depth == 2 && view.Grid.Aim == clicked && view.Grid.Nudged,
                    "Ctrl+Shift+Z did not restore the clicked target");
                Press(hwnd, Key.Back);
                Check(view.Grid.Depth == 2 && !view.Grid.Nudged, "Backspace did not undo the adjustment");
                PressHistory(hwnd, false);
                Check(view.Grid.Depth == 1 && view.Grid.CanRedo, "Ctrl+Z did not undo the cell");
                PressHistory(hwnd, true);
                PressHistory(hwnd, true);
                Check(view.Grid.Aim == clicked && view.Grid.Nudged && !view.Grid.CanRedo, "Redo did not restore the aim");
                Press(hwnd, Key.Escape);
                Check(Native.GetCursorPos(out cursor) && cursor == parked && actions == 7 &&
                    left == 4 && right == 1 && middle == 1 && doubles == 1, "Recall changed the pointer or clicked");
                Console.WriteLine("PASS  Ctrl+Shift+Z restored a real clicked turn, zero extra clicks or moves");
                Console.WriteLine("PASS  Backspace and Ctrl+Z undid separate steps, Ctrl+Shift+Z redid both");
                bool help = false;
                overlay.HelpRequested += delegate { help = true; };
                open();
                Press(hwnd, Key.F1);
                Check(help && !overlay.IsVisible && actions == 7, "F1 didn't close the overlay safely");
                Console.WriteLine("PASS  Keyboard shortcut for help");

                open();
                Press(hwnd, Key.Enter, true);
                Check(view.WaitingForEnter && actions == 7, "First tap clicked immediately");
                Press(hwnd, Key.Escape);
                Pump(Overlay.DoubleTapMs);
                Check(!overlay.IsVisible && actions == 7 && left == 4 && releases == 4, "Delayed click escaped cancellation");
                Console.WriteLine("PASS  Escape cancels a pending single click");

                const int busyId = 73;
                Check(Native.RegisterHotKey(receiver, busyId, (uint)Controls.RedoModifiers, 'Z'),
                    "Could not reserve a conflicting test shortcut");
                try
                {
                    open();
                    Press(hwnd, Key.Enter, true);
                    Press(hwnd, Key.Enter, true);
                    Pump(Overlay.DoubleTapMs);
                    Check(warning != null && warning.Contains("shortcut") && !view.Dragging &&
                        !Native.LeftDown && actions == 7 && left == 4, "Shortcut conflict must abort before mouse down");
                    warning = null;
                    Press(hwnd, Key.Escape);
                }
                finally { Native.UnregisterHotKey(receiver, busyId); }
                Console.WriteLine("PASS  Shortcut conflict prevents a drag without a stray press or click");

                testDrag = true;
                Action startDrag = delegate {
                    int down = left, up = releases;
                    open();
                    Press(hwnd, Key.S);
                    Press(hwnd, Key.Left);
                    Press(hwnd, Key.Enter, true);
                    Check(view.WaitingForEnter && !Native.LeftDown && left == down, "First Enter leaked a press");
                    Press(hwnd, Key.Enter, true);
                    Pump(Overlay.DoubleTapMs);
                    Check(warning == null && holding && Native.LeftDown && view.Dragging && target.IsMouseCaptured &&
                        Native.GetForegroundWindow() == receiver && left == down + 1 && releases == up,
                        warning ?? "Double tap didn't deliver one sustained press to the target");
                    Check(view.Grid.Depth == 0 && !view.CanRecall && view.Grid.Aim == new Pixel(center.X - 1, center.Y),
                        "Drag must have a fresh grid at the picked point");
                };
                startDrag();
                DragKey(hwnd, Key.S);
                DragKey(hwnd, Key.Right, ModifierKeys.Shift);
                var destination = new Pixel(center.X + 10, center.Y);
                Check(dragged > 0 && Native.GetCursorPos(out cursor) && cursor == destination && target.IsMouseCaptured,
                    "The destination didn't receive live movement with the button down");
                DragKey(hwnd, Key.Back);
                Check(view.Grid.Aim == center, "Drag undo failed");
                DragKey(hwnd, Key.Z, Controls.RedoModifiers);
                Check(view.Grid.Aim == destination, "Drag redo failed");
                DragKey(hwnd, Key.Enter);
                Check(!overlay.IsVisible && !holding && !Native.LeftDown && !target.IsMouseCaptured &&
                    left == 5 && releases == 5 && dropped == destination, "Expected one release exactly at the target");
                Console.WriteLine("PASS  Two Enter taps held left, grid and arrows dragged, one Enter dropped at the target");
                open();
                PressHistory(hwnd, true);
                Check(view.Grid.Aim == destination && view.Grid.Depth == 1 && view.Grid.Nudged &&
                    !Native.LeftDown && left == 5 && releases == 5, "Recalled a drag instead of just its destination");
                Press(hwnd, Key.Escape);
                startDrag();
                Check(Native.WindowFromPoint(parked) == receiver && Native.SetCursorPos(parked.X, parked.Y),
                    "Could not move within the test window");
                Pump(85);
                Check(view.Grid.Aim == parked && Native.LeftDown, "Drag didn't follow physical pointer movement");
                DragKey(hwnd, Key.Escape);
                Check(!holding && !Native.LeftDown && !overlay.IsVisible && releases == 6 && dropped == parked,
                    "Escape didn't release at the actual pointer");
                startDrag();
                blockMove = true;
                DragKey(hwnd, Key.Right);
                Check(warning == "Test blocked move" && !holding && !Native.LeftDown && !overlay.IsVisible &&
                    releases == 7 && dropped == new Pixel(center.X - 1, center.Y), "Failed move didn't release in place");
                blockMove = false;
                warning = null;
                startDrag();
                overlay.ReleaseShortcut();
                Pump(85);
                Check(!holding && !Native.LeftDown && !overlay.IsVisible && releases == 8, "Shutdown left the button down");
                var keys = new DragKeys(hwnd);
                Check(keys.Register() == null, "Drag shortcuts were left reserved");
                keys.Unregister();
                Console.WriteLine("PASS  Recall is aim only. Mouse movement, Esc, a blocked move and shutdown leave no stuck button");
            }
            finally
            {
                try { overlay.Cancel(false); }
                finally { if (holding) Native.Perform(PointerAction.ReleaseLeft, Pixel.Empty); }
                overlay.ReleaseShortcut();
                overlay.Close();
                Pixel current;
                if (moved && Native.GetCursorPos(out current) && Native.WindowFromPoint(current) == receiver)
                    Native.SetCursorPos(saved.X, saved.Y);
                bool restore = Native.GetForegroundWindow() == receiver;
                target.Close();
                if (restore && original != IntPtr.Zero) Native.SetForegroundWindow(original);
            }
        }
    }
}
