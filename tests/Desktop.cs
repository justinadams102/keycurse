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

        private static void KeyEvent(IntPtr hwnd, Key key, bool down)
        {
            Check(Native.GetForegroundWindow() == hwnd, "Test window lost focus before " + key);
            var vk = new IntPtr(KeyInterop.VirtualKeyFromKey(key));
            // Address only our own window. Never send keyboard events to other applications.
            int flags = down ? 1 : unchecked((int)0xC0000001);
            Check(PostMessage(hwnd, down ? 0x0100 : 0x0101, vk, new IntPtr(flags)), "Key event failed");
        }

        private static void Press(IntPtr hwnd, Key key, bool quick = false)
        {
            KeyEvent(hwnd, key, true);
            KeyEvent(hwnd, key, false);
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
            PressModified(hwnd, Key.Z, redo ? Controls.RedoModifiers : Controls.UndoModifiers);
        }

        private static void PressModified(IntPtr hwnd, Key key, ModifierKeys modifiers)
        {
            // WPF looks up modifiers on the calling UI thread. Supply them only
            // to this test thread and let the real PreviewKeyDown handle the key.
            var saved = new byte[256];
            Check(GetKeyboardState(saved), "Cannot save the test thread's keyboard state");
            var local = (byte[])saved.Clone();
            local[KeyInterop.VirtualKeyFromKey(Key.RightCtrl)] = local[KeyInterop.VirtualKeyFromKey(Key.RightShift)] = 0;
            local[0x11] = local[KeyInterop.VirtualKeyFromKey(Key.LeftCtrl)] =
                (byte)((modifiers & ModifierKeys.Control) != 0 ? 0x80 : 0);
            local[0x10] = local[KeyInterop.VirtualKeyFromKey(Key.LeftShift)] =
                (byte)((modifiers & ModifierKeys.Shift) != 0 ? 0x80 : 0);
            try
            {
                Check(SetKeyboardState(local), "Cannot set test modifiers");
                Check(Keyboard.Modifiers == modifiers, "Unexpected keyboard modifiers");
                Press(hwnd, key);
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

        private static Pixel IdlePointer(IntPtr receiver)
        {
            Pixel previous = Pixel.Empty;
            int idleTicks = 0;
            for (int i = 0; i < 100; i++)
            {
                Pump(100);
                Pixel current;
                Check(Native.GetCursorPos(out current) && Native.GetForegroundWindow() == receiver,
                    "The hover test window lost focus.");
                if (!Native.LeftDown && current == previous && Keyboard.Modifiers == ModifierKeys.None)
                {
                    if (++idleTicks == 15) return current;
                }
                else idleTicks = 0;
                previous = current;
            }
            throw new Exception("The mouse is busy. No hover test was started.");
        }

        private static void Desktop(bool hoverOnly)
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
            Pixel? hovered = null;
            Pixel? expectedHover = null;
            bool receivedHover = false;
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
                var point = target.PointToScreen(e.GetPosition(target));
                hovered = new Pixel((int)Math.Round(point.X), (int)Math.Round(point.Y));
                if (expectedHover == hovered) receivedHover = true;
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
            IntPtr hwnd = IntPtr.Zero;
            var overlay = new Overlay(msg => warning = msg, (action, pixel) => {
                if (simulate) { ++simulated; return null; }
                if (hoverOnly && action != PointerAction.Move) return "Unexpected button action in hover test.";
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
                IntPtr focus = Native.GetForegroundWindow();
                bool liveMove = action == PointerAction.Move && focus == hwnd;
                if (Native.WindowFromPoint(pixel) != receiver || (focus != receiver && !liveMove) ||
                    Math.Abs(pixel.X - center.X) > (action == PointerAction.Move ? 120 : 20) ||
                    Math.Abs(pixel.Y - center.Y) > 20 || (!holding && Native.LeftDown))
                    return "Test stopped because the input target was not our test window.";
                expectedHover = pixel;
                receivedHover = false;
                ++actions;
                string error = Native.Perform(action, pixel);
                if (action == PointerAction.HoldLeft && error == null) holding = true;
                return error;
            });
            hwnd = new WindowInteropHelper(overlay).Handle;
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
                Action shortcut = delegate {
                    Check(PostMessage(hwnd, Native.HotKeyMessage, new IntPtr(Native.ShortcutId), IntPtr.Zero),
                        "Could not deliver the grid shortcut");
                    Pump(160);
                };
                Action open = delegate {
                    Check(Native.GetForegroundWindow() == receiver, "Focus did not return to the test window");
                    shortcut();
                    Check(warning == null && overlay.IsVisible && Native.GetForegroundWindow() == hwnd,
                        warning ?? "Grid did not open");
                };
                var view = (GridSurface)overlay.Content;
                Action testHover = delegate {
                    simulate = false;
                    saved = IdlePointer(receiver);
                    // Exclude any manual clicks used to focus the test before
                    // it became idle. Count every button event from here on.
                    left = right = middle = doubles = releases = 0;
                    Check(Native.GetForegroundWindow() == receiver && Native.WindowFromPoint(center) == receiver &&
                        !Native.LeftDown && Native.SetCursorPos(center.X, center.Y), "Cannot start hover test safely");
                    moved = true;
                    open();
                    Action<int> expect = x => {
                        Pixel actual;
                        var point = new Pixel(center.X + x, center.Y);
                        Check(Native.GetCursorPos(out actual), "Pointer unavailable");
                        Check(warning == null && overlay.IsVisible && Native.GetForegroundWindow() == hwnd &&
                            view.Grid.Aim == point && actual == point &&
                            expectedHover == point && receivedHover && target.IsMouseOver && left + middle + right == 0,
                            warning ?? String.Format("Expected {0}, aim {1}, cursor {2}, last hover {3}, mouse over {4}, target hit {5}, focused {6}, received {7}, buttons {8}",
                                point, view.Grid.Aim, actual, hovered, target.IsMouseOver,
                                Native.WindowFromPoint(point) == receiver, Native.GetForegroundWindow() == hwnd,
                                receivedHover, left + middle + right));
                    };
                    PressModified(hwnd, Key.Right, ModifierKeys.None);
                    expect(1);
                    PressModified(hwnd, Key.Right, ModifierKeys.Shift);
                    expect(11);
                    PressModified(hwnd, Key.Right, ModifierKeys.Control | ModifierKeys.Shift);
                    expect(111);
                    Press(hwnd, Key.Back);
                    expect(0);
                    PressHistory(hwnd, true);
                    expect(111);
                    Press(hwnd, Key.Escape);
                    Pixel restored;
                    Check(!overlay.IsVisible && Native.GetCursorPos(out restored) && restored == center &&
                        actions == 6 && left + middle + right == 0, "Cancel should restore the starting pointer");
                    Console.WriteLine("PASS  Underlying window received live 1, 10 and 100 px hover, undo and redo before finishing");
                    Console.WriteLine("PASS  Escape restored the opening pointer with no clicks");
                    actions = 0;
                };
                if (hoverOnly) { testHover(); return; }
                open();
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
                KeyEvent(hwnd, Key.Q, true);
                Pump(85);
                Check(view.Grid.PreviewCell == 0 && view.Grid.Depth == 0 && view.Grid.Aim == saved &&
                    simulated == 0, "Holding Q should preview only");
                KeyEvent(hwnd, Key.E, true);
                Pump(85);
                Check(overlay.IsVisible && !view.Grid.Previewing && view.Grid.Depth == 0 && simulated == 0 &&
                    Native.GetForegroundWindow() == hwnd, "Second key must clear both previews and keep focus");
                KeyEvent(hwnd, Key.Q, false);
                KeyEvent(hwnd, Key.E, false);
                Pump(85);
                Check(overlay.IsVisible && view.Grid.Aim == saved && view.Grid.Depth == 0 &&
                    !view.CanRecall && !view.Grid.Previewing && simulated == 0, "Key releases changed the turn");
                Console.WriteLine("PASS  Held Q then pressed E, no selection, pointer actions or grid dismissal");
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
                Check(simulated == 1, "Expected a live nudge before clicking");
                Box savedBounds = view.Grid.Bounds;
                Box savedArea = view.Grid.Area;
                Pixel savedAim = view.Grid.Aim;
                Press(hwnd, Key.Enter);
                Check(!overlay.IsVisible && simulated == 2, "Failed to complete the simulated turn");
                open();
                Check(view.CanRecall, "Previous turn missing on activation");
                KeyEvent(hwnd, Key.W, true);
                KeyEvent(hwnd, Key.A, true);
                KeyEvent(hwnd, Key.A, false);
                KeyEvent(hwnd, Key.W, false);
                Pump(85);
                Check(view.CanRecall && view.Grid.Aim == saved && !view.Grid.Previewing,
                    "Clearing a preview must preserve recall");
                PressHistory(hwnd, true);
                CheckBounds(hwnd, savedBounds);
                Check(overlay.IsVisible && view.Grid.Area == savedArea && view.Grid.Aim == savedAim &&
                    view.Grid.Depth == 2 && simulated == 2 && Native.GetCursorPos(out cursor) && cursor == saved,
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
                Check(view.Grid.Depth == 0 && simulated == 2, "Home must not re-enable last turn recall");
                Press(hwnd, Key.Escape);
                open();
                PressHistory(hwnd, true);
                Check(view.Grid.Aim == savedAim && simulated == 2, "Cancel overwrote the last completed turn");
                Press(hwnd, Key.Escape);
                Console.WriteLine("PASS  Replay across displays, cancel, editable history, no repeated clicks");
                testHover();
                open();
                Check(view.Pairs, "Pair preference didn't last");
                Press(hwnd, Key.G);
                Press(hwnd, Key.S);
                Press(hwnd, Key.Right);
                Check(Native.GetCursorPos(out cursor) && cursor == view.Grid.Aim && actions == 1,
                    "Nudging after a cell choice should immediately move to the adjusted aim");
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
                Check(actions == 8 && left == 4 && Native.GetCursorPos(out cursor) && cursor == clicked,
                    "Expected one real click inside the test window");
                int beforeRecall = actions;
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
                Check(Native.GetCursorPos(out cursor) && cursor == parked && actions == beforeRecall &&
                    left == 4 && right == 1 && middle == 1 && doubles == 1, "Recall changed the pointer or clicked");
                Console.WriteLine("PASS  Ctrl+Shift+Z restored a real clicked turn, zero extra clicks or moves");
                Console.WriteLine("PASS  Backspace and Ctrl+Z undid separate steps, Ctrl+Shift+Z redid both");
                bool help = false;
                overlay.HelpRequested += delegate { help = true; };
                open();
                Press(hwnd, Key.F1);
                Check(help && !overlay.IsVisible && actions == beforeRecall, "F1 didn't close the overlay safely");
                Console.WriteLine("PASS  Keyboard shortcut for help");

                open();
                Press(hwnd, Key.Enter, true);
                Check(view.WaitingForEnter && actions == beforeRecall, "First tap clicked immediately");
                Press(hwnd, Key.Escape);
                Pump(Overlay.DoubleTapMs);
                Check(!overlay.IsVisible && actions == beforeRecall && left == 4 && releases == 4, "Delayed click escaped cancellation");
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
                        !Native.LeftDown && actions == beforeRecall && left == 4, "Shortcut conflict must abort before mouse down");
                    warning = null;
                    Press(hwnd, Key.Escape);
                }
                finally { Native.UnregisterHotKey(receiver, busyId); }
                Console.WriteLine("PASS  Shortcut conflict prevents a drag without a stray press or click");

                testDrag = true;
                Action<DragSource> freshGrid = source => {
                    int down = left, up = releases, before = actions;
                    Pixel pointer = Pixel.Empty;
                    Check(holding && Native.LeftDown && target.IsMouseCaptured && Native.GetCursorPos(out pointer),
                        "Expected a drag before the grid shortcut");
                    shortcut();
                    Check(overlay.IsVisible && view.Drag == source && !view.CanRecall &&
                        Native.GetForegroundWindow() == receiver && target.IsMouseCaptured && Native.LeftDown &&
                        view.Grid.Depth == 0 && view.Grid.Area == screen && !view.Grid.Nudged && !view.Grid.Previewing &&
                        !view.Grid.CanRedo && view.Grid.Aim == pointer && Native.GetCursorPos(out cursor) && cursor == pointer &&
                        actions == before && down == left && up == releases && warning == null,
                        warning ?? "Shortcut moved, dropped, lost capture or failed to restore a full grid");
                };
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
                DragKey(hwnd, Key.Right, ModifierKeys.Control | ModifierKeys.Shift);
                Check(view.Grid.Aim == new Pixel(center.X + 100, center.Y) &&
                    Native.GetCursorPos(out cursor) && cursor == view.Grid.Aim && target.IsMouseCaptured,
                    "Ctrl+Shift+Right should drag the pointer 100 px");
                DragKey(hwnd, Key.G);
                freshGrid(DragSource.Keyboard);
                Check(view.Pairs, "Fresh grid lost pair mode");
                freshGrid(DragSource.Keyboard);
                DragKey(hwnd, Key.G);
                DragKey(hwnd, Key.S);
                Check(view.Grid.Depth == 1 && view.Grid.Aim == center && Native.GetCursorPos(out cursor) &&
                    cursor == center && target.IsMouseCaptured, "Cell selection after re-aiming failed");
                Console.WriteLine("PASS  Repeated grid shortcuts kept one button press and capture, then accepted a new cell");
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
                freshGrid(DragSource.Keyboard);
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

                // Start a separate press in the test target, outside Keycurse.
                // Only the test should generate its matching mouse-up.
                Check(Native.GetForegroundWindow() == receiver && Native.WindowFromPoint(parked) == receiver &&
                    !Native.LeftDown && Native.Perform(PointerAction.HoldLeft, parked) == null,
                    "Failed to start an independent drag on the test surface");
                holding = true;
                Pump(100);
                freshGrid(DragSource.Mouse);
                DragKey(hwnd, Key.S);
                DragKey(hwnd, Key.Right, ModifierKeys.Shift);
                Check(view.Grid.Aim == destination && Native.GetCursorPos(out cursor) && cursor == destination,
                    "A drag started outside Keycurse didn't receive the target");
                freshGrid(DragSource.Mouse);
                DragKey(hwnd, Key.Escape);
                Check(!overlay.IsVisible && Native.LeftDown && holding && target.IsMouseCaptured && releases == 7,
                    "Hiding the grid released a button Keycurse didn't press");
                freshGrid(DragSource.Mouse);
                Check(Native.Perform(PointerAction.ReleaseLeft, destination) == null, "Independent release failed");
                holding = false;
                Pump(100);
                Check(!overlay.IsVisible && !Native.LeftDown && !target.IsMouseCaptured &&
                    releases == 8 && left == 8 && dropped == destination, "External release wasn't respected");
                Console.WriteLine("PASS  Joined an existing mouse drag, re-aimed and hid the grid without a second press or release");

                startDrag();
                overlay.ReleaseShortcut();
                Pump(85);
                Check(!holding && !Native.LeftDown && !overlay.IsVisible && releases == 9, "Shutdown left the button down");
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
