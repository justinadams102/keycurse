using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Input;

namespace Keycurse
{
    internal enum PointerAction { None, Move, Click, RightClick, DoubleClick, MiddleClick, HoldLeft, ReleaseLeft }

    internal enum Navigation { Ignored, Handled, Preview }

    // Rectangles are in physical desktop pixels, including negative monitor origins.
    // Right and bottom edges are exclusive, even at the last pixel of a display.
    internal sealed class AimGrid
    {
        public const string Letters = "QWEASDZXC";
        // Steps are immutable, so a finished turn can retain its entire path
        // while a new turn edits a copy with its own redo stack.
        private sealed class Step
        {
            public readonly Step Previous;
            public readonly Rectangle Area;
            public readonly Point Aim;
            public readonly int Depth;

            public Step(Step previous, Rectangle area, Point aim)
            {
                Previous = previous;
                Area = area;
                Aim = aim;
                if (previous != null) Depth = previous.Depth + (previous.Area == area ? 0 : 1);
            }
        }

        private Step current;
        private readonly HashSet<Key> heldSelections = new HashSet<Key>();
        public Key PreviewKey { get; private set; }
        public bool Previewing { get { return PreviewKey != Key.None; } }
        public int PreviewCell { get { return Controls.CellIndex(PreviewKey); } }
        private readonly Stack<Step> undone = new Stack<Step>();
        private readonly Point start;
        public readonly Rectangle Bounds;
        public Rectangle Area { get { return current.Area; } }
        public Point Aim { get { return current.Aim; } }
        public int Depth { get { return current.Depth; } }
        public bool CanRedo { get { return undone.Count != 0; } }
        // The opening pointer may be anywhere on the display. Only an arrow
        // adjustment produces a step with the same area as its predecessor.
        public bool Nudged { get { return current.Previous != null && current.Previous.Area == Area; } }

        public AimGrid(Rectangle bounds, Point? cursor = null)
        {
            if (bounds.Width < 1 || bounds.Height < 1)
                throw new ArgumentOutOfRangeException("bounds");
            Bounds = bounds;
            start = cursor.HasValue && bounds.Contains(cursor.Value) ? cursor.Value : Center(bounds);
            Reset();
        }

        public void Reset()
        {
            ClearPreview();
            undone.Clear();
            current = new Step(null, Bounds, start);
        }

        public AimGrid CopyPath()
        {
            return new AimGrid(Bounds, start) { current = this.current };
        }

        public static Point Center(Rectangle rect)
        {
            return new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2);
        }

        public static Rectangle Cell(Rectangle rect, int index)
        {
            if (index < 0 || index > 8) throw new ArgumentOutOfRangeException("index");
            int col = index % 3, row = index / 3;
            // Equal outer cells keep S centered, including on a 1600 px display.
            int x = Math.Min(rect.Right - 1, rect.Left + (col * rect.Width + 1) / 3);
            int y = Math.Min(rect.Bottom - 1, rect.Top + (row * rect.Height + 1) / 3);
            // When an axis is down to one or two pixels some keys share a pixel.
            return Rectangle.FromLTRB(x, y, Math.Max(x + 1, rect.Left + ((col + 1) * rect.Width + 1) / 3),
                Math.Max(y + 1, rect.Top + ((row + 1) * rect.Height + 1) / 3));
        }

        public void Select(int index)
        {
            ClearPreview();
            Rectangle next = Cell(Area, index);
            if (next == Area)
            {
                if (Nudged) { current = current.Previous; undone.Clear(); }
                return;
            }
            undone.Clear();
            current = new Step(current, next, Center(next));
        }

        public void ClearPreview() { PreviewKey = Key.None; }

        public void ResetKeys()
        {
            heldSelections.Clear();
            ClearPreview();
        }

        public void Preview(Key key)
        {
            // Two overlapping presses withdraw both choices. Keep each key
            // disarmed until its release, even across interleaved repeats.
            if (!heldSelections.Add(key)) return;
            PreviewKey = Previewing ? Key.None : key;
        }

        public bool Release(Key key)
        {
            heldSelections.Remove(key);
            if (!Previewing || key != PreviewKey) return false;
            Select(PreviewCell);
            return true;
        }

        public void Undo()
        {
            ClearPreview();
            if (current.Previous == null) return;
            undone.Push(current);
            current = current.Previous;
        }

        public void Redo()
        {
            ClearPreview();
            if (CanRedo) current = undone.Pop();
        }

        public void Nudge(int dx, int dy)
        {
            Point next = new Point(Math.Max(Bounds.Left, Math.Min(Bounds.Right - 1, Aim.X + dx)),
                Math.Max(Bounds.Top, Math.Min(Bounds.Bottom - 1, Aim.Y + dy)));
            if (next == Aim) return;
            undone.Clear();
            // A run of arrow keys is one adjustment, even when a key repeats.
            Step origin = Nudged ? current.Previous : current;
            current = next == origin.Aim ? origin : new Step(origin, Area, next);
        }
    }

    internal static class Controls
    {
        public const ModifierKeys UndoModifiers = ModifierKeys.Control;
        public const ModifierKeys RedoModifiers = ModifierKeys.Control | ModifierKeys.Shift;
        public const string UndoShortcut = "Ctrl+Z or Backspace";
        public const string RedoShortcut = "Ctrl+Shift+Z";

        public static bool IsRedo(Key key, ModifierKeys modifiers)
        {
            return key == Key.Z && modifiers == RedoModifiers;
        }

        public static bool IsArrow(Key key)
        {
            return key == Key.Left || key == Key.Right || key == Key.Up || key == Key.Down;
        }

        public static int NudgeSize(ModifierKeys modifiers)
        {
            switch (modifiers)
            {
                case ModifierKeys.None: return 1;
                case ModifierKeys.Shift: return 10;
                case ModifierKeys.Control | ModifierKeys.Shift: return 100;
                default: return 0;
            }
        }

        public static int CellIndex(Key key)
        {
            if (key >= Key.A && key <= Key.Z)
                return AimGrid.Letters.IndexOf((char)('A' + (int)key - (int)Key.A));
            if (key >= Key.NumPad1 && key <= Key.NumPad9)
            {
                int i = key - Key.NumPad1;
                return (2 - i / 3) * 3 + i % 3;
            }
            return -1;
        }

        public static PointerAction ActionFor(Key key)
        {
            switch (key)
            {
                case Key.Space: return PointerAction.Move;
                case Key.Enter: return PointerAction.Click;
                case Key.R: return PointerAction.RightClick;
                case Key.F: return PointerAction.DoubleClick;
                case Key.M: return PointerAction.MiddleClick;
                default: return PointerAction.None;
            }
        }

        public static Navigation Navigate(AimGrid grid, Key key, ModifierKeys modifiers, bool repeated)
        {
            // Resolve history shortcuts before treating Z as a cell choice.
            if ((key == Key.Z && modifiers == UndoModifiers) ||
                (key == Key.Back && modifiers == ModifierKeys.None))
            {
                if (!repeated) grid.Undo();
                return Navigation.Handled;
            }
            if (IsRedo(key, modifiers))
            {
                if (!repeated) grid.Redo();
                return Navigation.Handled;
            }
            int step = NudgeSize(modifiers);
            if (step == 0) return Navigation.Ignored;
            switch (key)
            {
                case Key.Left: grid.Nudge(-step, 0); return Navigation.Handled;
                case Key.Right: grid.Nudge(step, 0); return Navigation.Handled;
                case Key.Up: grid.Nudge(0, -step); return Navigation.Handled;
                case Key.Down: grid.Nudge(0, step); return Navigation.Handled;
            }
            // Only arrows should repeat. A held letter must never drill through levels.
            if (repeated || (modifiers & ~ModifierKeys.Shift) != 0) return Navigation.Ignored;
            if (key == Key.Home) { grid.Reset(); return Navigation.Handled; }
            if (CellIndex(key) < 0) return Navigation.Ignored;
            grid.Preview(key);
            return Navigation.Preview;
        }
    }
}
