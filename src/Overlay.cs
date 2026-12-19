using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;
using Pixel = System.Drawing.Point;
using Box = System.Drawing.Rectangle;

namespace Keycurse
{
    internal sealed class Overlay : Window
    {
        internal const int DoubleTapMs = 300;
        private readonly DispatcherTimer clickTimer = new DispatcherTimer();
        private readonly DispatcherTimer dragTimer = new DispatcherTimer();
        private readonly DragKeys dragKeys;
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
        private bool secondEnter, ownsButton;
        private IntPtr dragForeground;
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
            dragKeys = new DragKeys(hwnd);
            clickTimer.Interval = TimeSpan.FromMilliseconds(DoubleTapMs);
            clickTimer.Tick += delegate {
                StopClick();
                if (active && !surface.Dragging && Keyboard.Modifiers == ModifierKeys.None &&
                    Native.GetForegroundWindow() == hwnd) Finish(PointerAction.Click);
            };
            dragTimer.Interval = TimeSpan.FromMilliseconds(25);
            dragTimer.Tick += delegate { CheckDrag(); };
            HwndSource.FromHwnd(hwnd).AddHook(Messages);
            foreach (char letter in "GKJ")
            {
                if (!Native.RegisterHotKey(hwnd, Native.ShortcutId, Native.CtrlAltNoRepeat, letter)) continue;
                Shortcut = "Ctrl + Alt + " + letter;
                surface.Shortcut = Shortcut.Replace(" ", "");
                break;
            }
            Deactivated += delegate { if (!surface.Dragging) Cancel(false); };
            PreviewMouseDown += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                Cancel(true);
            };
        }

        private IntPtr Messages(IntPtr window, int message, IntPtr id, IntPtr data, ref bool handled)
        {
            if (message == Native.HotKeyMessage)
            {
                Key key;
                ModifierKeys modifiers;
                if (id.ToInt32() == Native.ShortcutId)
                {
                    handled = true;
                    Toggle();
                }
                else if (surface.Dragging && dragKeys.Resolve(id.ToInt32(), out key, out modifiers))
                {
                    handled = true;
                    DragKey(key, modifiers);
                }
            }
            else if (message == Native.DisplayChangeMessage)
                Cancel(true);
            return IntPtr.Zero;
        }

        public void Toggle()
        {
            if (surface.Dragging)
            {
                // Re-aim on the pointer's current display. Keep capture, focus and
                // the existing button press intact, even after a physical move.
                if (pending == Key.None && UpdateDrag())
                {
                    openingCursor = surface.Grid.Aim;
                    surface.Grid = new AimGrid(surface.Grid.Bounds, openingCursor);
                    surface.Peek = false;
                    surface.InvalidateVisual();
                }
                return;
            }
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
            if (Native.LeftDown)
            {
                BeginDrag(DragSource.Mouse);
                return;
            }
            ShowActivated = true;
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

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (!active || surface.Dragging) return;
            if (clickTimer.IsEnabled)
            {
                secondEnter = e.Key == Key.Enter && !e.IsRepeat && Keyboard.Modifiers == ModifierKeys.None;
                StopClick();
            }
            if (e.Key == Key.System) return; // keep Alt+Tab and Alt+F4 available
            e.Handled = true;
            if (e.Key == Key.Escape)
            {
                pending = Key.Escape;
                return;
            }
            if (pending != Key.None) return;
            if (e.Key == Key.F1 && !e.IsRepeat) { pending = Key.F1; return; }
            if (Navigate(e.Key, Keyboard.Modifiers, e.IsRepeat)) return;
            if (!e.IsRepeat && Controls.ActionFor(e.Key) != PointerAction.None &&
                Keyboard.Modifiers == ModifierKeys.None)
                pending = e.Key;
        }

        private bool Navigate(Key key, ModifierKeys modifiers, bool repeated)
        {
            if (key == Key.G && modifiers == ModifierKeys.None && !repeated)
            {
                surface.Pairs = !surface.Pairs;
                surface.InvalidateVisual();
                return true;
            }
            if (key == Key.H) { surface.Peek = true; surface.InvalidateVisual(); return true; }
            if (key == Key.Tab && !repeated && monitors.Length > 1)
            {
                surface.CanRecall = false;
                monitor = (monitor + (modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1)
                    + monitors.Length) % monitors.Length;
                Position();
                return true;
            }
            if (surface.CanRecall && Controls.IsRedo(key, modifiers) && !repeated)
            {
                surface.CanRecall = false;
                int savedMonitor = LastMonitor();
                if (savedMonitor < 0) return true;
                monitor = savedMonitor;
                Position(lastTurn.CopyPath());
                return true;
            }
            Pixel before = surface.Grid.Aim;
            bool wasNudged = surface.Grid.Nudged;
            Navigation result = Controls.Navigate(surface.Grid, key, modifiers, repeated);
            if (result == Navigation.Ignored) return false;
            if (result == Navigation.Preview)
            {
                // Starting or clearing a preview doesn't consume last-turn recall.
                // Drag shortcuts have MOD_NOREPEAT and send no individual key-ups.
                if (surface.Dragging && !surface.Grid.Previewing) surface.Grid.ResetKeys();
                surface.InvalidateVisual();
                return true;
            }
            surface.CanRecall = false;
            // Undo and redo follow a live adjustment. Recalling a saved path
            // stays aim-only until the user actually presses an arrow.
            bool changedNudge = surface.HoverPosition.HasValue && before != surface.Grid.Aim &&
                (wasNudged || surface.Grid.Nudged);
            if (!surface.Dragging && (Controls.IsArrow(key) || changedNudge)) Hover();
            surface.InvalidateVisual();
            return true;
        }

        private void Hover()
        {
            // Keep keyboard focus here but let the underlying window receive
            // mouse movement, including when its target is under the crosshair.
            if (!surface.HoverPosition.HasValue && !Native.ClickThrough(hwnd, true))
            {
                Cancel(true);
                notify("Windows couldn't pass pointer movement through the grid.");
                return;
            }
            surface.HoverPosition = surface.Grid.Aim;
            string error = perform(PointerAction.Move, surface.Grid.Aim);
            if (error != null) { CloseGrid(true, false); notify(error); }
        }

        private void ReleaseChoice(Key key)
        {
            Pixel before = surface.Grid.Aim;
            if (!surface.Grid.Release(key)) return;
            surface.CanRecall = false;
            surface.InvalidateVisual();
            if (surface.Dragging) MoveDrag(before);
        }

        protected override void OnPreviewKeyUp(KeyEventArgs e)
        {
            if (!active || surface.Dragging) return;
            e.Handled = true;
            if (e.Key == Key.H) { surface.Peek = false; surface.InvalidateVisual(); }
            // Finish on release so holding Enter cannot type into the destination.
            Key released = e.Key == Key.System ? e.SystemKey : e.Key;
            if (pending != Key.Escape && pending != Key.F1) ReleaseChoice(released);
            if (pending == Key.None || released != pending) return;
            if (pending == Key.Escape) { Cancel(true); return; }
            if (pending == Key.F1)
            {
                Cancel(true);
                if (HelpRequested != null) HelpRequested();
                return;
            }
            bool drag = secondEnter;
            secondEnter = false;
            Key key = pending;
            pending = Key.None;
            if (surface.Grid.Previewing || Keyboard.Modifiers != ModifierKeys.None ||
                Native.GetForegroundWindow() != hwnd) return;
            if (key == Key.Enter)
            {
                if (drag) BeginDrag(DragSource.Keyboard);
                else
                {
                    surface.WaitingForEnter = true;
                    surface.InvalidateVisual();
                    clickTimer.Start();
                }
                return;
            }
            Finish(Controls.ActionFor(key));
        }

        private void StopClick()
        {
            clickTimer.Stop();
            surface.WaitingForEnter = false;
            surface.InvalidateVisual();
        }

        private void Finish(PointerAction action)
        {
            Pixel cursor;
            bool alreadyThere = action == PointerAction.Move && surface.HoverPosition == surface.Grid.Aim &&
                Native.GetCursorPos(out cursor) && cursor == surface.Grid.Aim;
            CloseGrid(true, false);
            string error = alreadyThere ? null : perform(action, surface.Grid.Aim);
            if (error != null) notify(error);
            else RememberAim();
        }

        private void RememberAim()
        {
            lastTurn = surface.Grid.CopyPath();
            lastDisplay = monitors[monitor].DeviceName;
        }

        private void BeginDrag(DragSource source)
        {
            string error = dragKeys.Register();
            if (error != null)
            {
                if (source == DragSource.Mouse) Cancel(false);
                notify(error);
                return;
            }
            openingCursor = surface.Grid.Aim;
            surface.Drag = source;
            surface.HoverPosition = null;
            surface.CanRecall = false;
            surface.Peek = false;
            // Keep the grid visible, but give the target the mouse and focus.
            if (!Native.ClickThrough(hwnd, true) || Native.WindowFromPoint(openingCursor) == hwnd)
            {
                Cancel(true);
                notify("Could not pass the drag through the grid.");
                return;
            }
            if (source == DragSource.Mouse)
            {
                // The user is already dragging. Never synthesize a press or a
                // release for a button that belongs to the physical mouse.
                dragForeground = previous;
                ShowActivated = false;
                Show();
                if (!UpdateDrag()) return;
            }
            else
            {
                if (previous != IntPtr.Zero) Native.SetForegroundWindow(previous);
                if (!Position()) return;
                error = perform(PointerAction.HoldLeft, openingCursor);
                if (error != null) { Cancel(false); notify(error); return; }
                ownsButton = true;
                dragForeground = IntPtr.Zero;
            }
            dragTimer.Start();
        }

        private void DragKey(Key key, ModifierKeys modifiers)
        {
            if (pending != Key.None) return;
            if (!UpdateDrag()) return;
            // A fast tap may finish between timer ticks, before the next key.
            CheckReleasedChoice();
            if (!surface.Dragging) return;
            if (key == Key.Enter || key == Key.Escape || key == Key.F1)
            {
                // Keep the temporary shortcuts until key-up so a held Enter
                // cannot auto-repeat into the application receiving the drop.
                pending = key;
                FinishDragKey();
                return;
            }
            Pixel before = surface.Grid.Aim;
            if (Navigate(key, modifiers, false) && surface.Dragging) MoveDrag(before);
        }

        private void MoveDrag(Pixel before)
        {
            if (before == surface.Grid.Aim) return;
            string error = perform(PointerAction.Move, surface.Grid.Aim);
            if (error != null) { Cancel(false); notify(error); }
        }

        private void CheckReleasedChoice()
        {
            Key key = surface.Grid.PreviewKey;
            if (key != Key.None && !DragKeys.IsDown(key)) ReleaseChoice(key);
        }

        private void CheckDrag()
        {
            if (!surface.Dragging || !UpdateDrag()) return;
            if (pending == Key.None) CheckReleasedChoice();
            else FinishDragKey();
        }

        private bool UpdateDrag()
        {
            Pixel cursor;
            IntPtr focus = Native.GetForegroundWindow();
            if (!Native.GetCursorPos(out cursor) ||
                (dragForeground != IntPtr.Zero && focus != dragForeground))
            {
                Cancel(false);
                return false;
            }
            if (!Native.LeftDown)
            {
                // A physical release already reached the target.
                ownsButton = false;
                if (surface.Drag == DragSource.Mouse && cursor == surface.Grid.Aim) RememberAim();
                Cancel(false);
                return false;
            }
            dragForeground = focus;
            if (surface.Peek && !DragKeys.IsDown(Key.H))
            {
                surface.Peek = false;
                surface.InvalidateVisual();
            }
            // Follow a physical mouse as well. Dropping never snaps it back.
            if (cursor != surface.Grid.Aim)
            {
                if (!surface.Grid.Bounds.Contains(cursor))
                {
                    monitor = Array.FindIndex(monitors, s => s.Bounds.Contains(cursor));
                    if (monitor < 0) { Cancel(false); return false; }
                    if (!Position(new AimGrid(monitors[monitor].Bounds, cursor))) return false;
                }
                else
                {
                    surface.Grid.Nudge(cursor.X - surface.Grid.Aim.X, cursor.Y - surface.Grid.Aim.Y);
                    surface.InvalidateVisual();
                }
            }
            return true;
        }

        private void FinishDragKey()
        {
            if (pending == Key.None || DragKeys.IsDown(pending)) return;
            Key key = pending;
            CloseGrid(false, key == Key.Enter);
            if (key == Key.F1 && HelpRequested != null) HelpRequested();
        }

        public void Cancel(bool restore)
        {
            // Only reverse movement we still own. Switching apps, physical
            // mouse movement and releasing a drag must not warp the pointer.
            Pixel cursor;
            bool returnPointer = active && restore && surface.HoverPosition.HasValue &&
                surface.HoverPosition != openingCursor && Native.GetForegroundWindow() == hwnd &&
                Native.GetCursorPos(out cursor) && cursor == surface.HoverPosition;
            CloseGrid(restore, false);
            if (returnPointer)
            {
                string error = perform(PointerAction.Move, openingCursor);
                if (error != null) notify(error);
            }
        }

        private void CloseGrid(bool restore, bool saveDrop)
        {
            if (!active) return;
            active = false;
            surface.Grid.ResetKeys();
            StopClick();
            secondEnter = false;
            pending = Key.None;
            dragTimer.Stop();
            restore = restore && Native.GetForegroundWindow() == hwnd;
            try
            {
                if (ownsButton)
                {
                    ownsButton = false;
                    string error = perform(PointerAction.ReleaseLeft, surface.Grid.Aim);
                    if (error != null) notify(error);
                    else if (saveDrop) RememberAim();
                }
            }
            finally
            {
                Hide();
                if (surface.Dragging || surface.HoverPosition.HasValue)
                {
                    if (surface.Dragging) dragKeys.Unregister();
                    Native.ClickThrough(hwnd, false);
                    surface.Drag = DragSource.None;
                    surface.HoverPosition = null;
                }
                if (restore && previous != IntPtr.Zero) Native.SetForegroundWindow(previous);
            }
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
            Cancel(false);
            if (Shortcut != null) Native.UnregisterHotKey(hwnd, Native.ShortcutId);
        }
    }
}
