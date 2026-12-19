using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Box = System.Drawing.Rectangle;
using Pixel = System.Drawing.Point;

namespace Keycurse
{
    internal static partial class Tests
    {
        private static void Check(bool valid, string message)
        {
            if (!valid) throw new Exception(message);
        }

        private static void TestGeometry()
        {
            var random = new Random(42);
            for (int length = 1; length <= 8192; length++)
            {
                Box box = new Box(-100, 0, length, length);
                Check(AimGrid.Center(box) == AimGrid.Center(AimGrid.Cell(box, 4)), "Center drift");
                for (int i = 0; i < 9; i++) Check(box.Contains(AimGrid.Cell(box, i)), "Edge overflow");
            }
            foreach (Box screen in new[] { new Box(-1080, 0, 1080, 1920), new Box(0, 0, 3840, 1600),
                new Box(-919, -824, 1365, 767), new Box(0, 0, 2, 7), new Box(0, 0, 1, 1) })
            {
                var grid = new AimGrid(screen);
                for (int test = 0; test < 500; test++)
                {
                    Pixel target = new Pixel(random.Next(screen.Left, screen.Right), random.Next(screen.Top, screen.Bottom));
                    while (grid.Area.Width > 1 || grid.Area.Height > 1)
                    {
                        int key = Enumerable.Range(0, 9).First(i => AimGrid.Cell(grid.Area, i).Contains(target));
                        Box before = grid.Area;
                        grid.Select(key);
                        Check(before.Contains(grid.Area) && before != grid.Area, "Partitions must shrink");
                        Check(grid.Area.Contains(grid.Aim), "Center outside cell");
                    }
                    Check(grid.Aim == target, "Missing pixel " + target);
                    grid.Select(8);
                    while (grid.Depth != 0) grid.Undo();
                    Check(grid.Area == screen, "Undo didn't restore monitor");
                }
                grid.Nudge(-10000, -10000);
                Check(grid.Aim == screen.Location, "Top left edge");
                grid.Nudge(10000, 10000);
                Check(grid.Aim == new Pixel(screen.Right - 1, screen.Bottom - 1), "Bottom right edge");
                grid.Undo();
                Check(grid.Aim == AimGrid.Center(screen), "Undo nudge");
            }
            Console.WriteLine("PASS  2,500 paths to individual pixels, monitor edges, undo");
        }

        private static void TestKeys()
        {
            var grid = new AimGrid(new Box(0, 0, 3840, 1600));
            for (int i = 0; i < 9; ++i)
            {
                Check(Controls.CellIndex((Key)Enum.Parse(typeof(Key), AimGrid.Letters[i].ToString())) == i, "Letter");
                Check(Controls.CellIndex(Key.NumPad0 + ("789456123"[i] - '0')) == i, "Numpad");
            }
            Controls.Navigate(grid, Key.E, ModifierKeys.None, false);
            Check(grid.PreviewCell == 2 && grid.Depth == 0, "E must only preview on press");
            Controls.Navigate(grid, Key.E, ModifierKeys.None, true);
            Check(grid.Depth == 0 && grid.Release(Key.E) && grid.Depth == 1, "Repeated letter");
            Check(grid.Aim == new Pixel(3200, 266), "Top right");
            Controls.Navigate(grid, Key.Right, ModifierKeys.Shift, true);
            Controls.Navigate(grid, Key.Down, ModifierKeys.None, false);
            Check(grid.Aim == new Pixel(3210, 267), "Nudge sizes");
            Controls.Navigate(grid, Key.Z, Controls.UndoModifiers, false);
            Check(!grid.Nudged && grid.Depth == 1, "Undo nudge before cell");
            Controls.Navigate(grid, Key.Home, ModifierKeys.None, false);
            Check(grid.Depth == 0 && grid.Area == grid.Bounds, "Home");
            var lesson = new Lesson();
            lesson.Grid.Select(0);
            Check(lesson.Hint("").Contains(Controls.UndoShortcut), "Hint for wrong key");
            lesson.Grid.Undo();
            lesson.Grid.Select(2);
            lesson.Grid.Select(3);
            lesson.TryAction(PointerAction.Click);
            Check(lesson.Step == 0, "Click cannot complete move lesson");
            lesson.TryAction(PointerAction.Move);
            Check(lesson.Step == 1, "First target");
            lesson.Grid.Select(6);
            lesson.Grid.Select(5);
            lesson.TryAction(PointerAction.Click);
            Check(lesson.Complete, "Second target");
            Console.WriteLine("PASS  Keyboard layout, key repeat, precision movement, both practice targets");
        }

        private static void TestNudges()
        {
            var screen = new Box(-1080, -80, 1080, 1920);
            var start = new Pixel(-525, 500);
            const ModifierKeys fast = ModifierKeys.Control | ModifierKeys.Shift;
            foreach (var key in new[] { Key.Left, Key.Right, Key.Up, Key.Down })
            {
                int x = key == Key.Left ? -1 : key == Key.Right ? 1 : 0;
                int y = key == Key.Up ? -1 : key == Key.Down ? 1 : 0;
                var grid = new AimGrid(screen, start);
                Controls.Navigate(grid, key, ModifierKeys.None, false);
                Controls.Navigate(grid, key, ModifierKeys.Shift, false);
                Controls.Navigate(grid, key, fast, false);
                Controls.Navigate(grid, key, fast, true);
                var expected = new Pixel(start.X + 211 * x, start.Y + 211 * y);
                Check(grid.Aim == expected && grid.Nudged, "Incorrect nudge size for " + key);
                Check(Controls.Navigate(grid, key, ModifierKeys.Control, false) == Navigation.Ignored &&
                    Controls.Navigate(grid, key, fast | ModifierKeys.Alt, false) == Navigation.Ignored && grid.Aim == expected,
                    "Unsupported modifiers moved the pointer");
                grid.Undo();
                Check(grid.Aim == start && !grid.Nudged, "Mixed nudges should undo together");
                grid.Redo();
                Check(grid.Aim == expected, "Redo must restore the full nudge");
                for (int i = 0; i < 20; i++) Controls.Navigate(grid, key, fast, true);
                Check(grid.Aim.X == (x < 0 ? screen.Left : x > 0 ? screen.Right - 1 : start.X) &&
                    grid.Aim.Y == (y < 0 ? screen.Top : y > 0 ? screen.Bottom - 1 : start.Y),
                    "100 px steps must stop at the display edge");
                Check(Controls.Navigate(grid, Key.Home, fast, false) == Navigation.Ignored &&
                    Controls.Navigate(grid, Key.A, fast, false) == Navigation.Ignored, "Fast nudge modifiers leaked to other keys");
            }
            Console.WriteLine("PASS  1, 10 and 100 px nudges in all directions, repeat, edges and grouped history");
        }

        private static void TestChoices()
        {
            var bounds = new Box(-1080, 0, 1080, 1920);
            var start = new Pixel(-887, 311);
            var keys = Enum.GetValues(typeof(Key)).Cast<Key>().Where(k => Controls.CellIndex(k) >= 0).Distinct().ToArray();
            Check(keys.Length == 18, "Expected nine letters and nine number-pad keys");
            foreach (var first in keys)
            foreach (var second in keys.Where(k => k != first))
            foreach (bool reverse in new[] { false, true })
            {
                var grid = new AimGrid(bounds, start);
                grid.Select(1);
                grid.Nudge(3, 1);
                var initialAim = grid.Aim;
                var initialArea = grid.Area;
                grid.Select(5);
                grid.Undo();
                Check(Controls.Navigate(grid, first, ModifierKeys.None, false) == Navigation.Preview &&
                    grid.PreviewCell == Controls.CellIndex(first), "First key should preview its cell");
                Controls.Navigate(grid, first, ModifierKeys.None, true);
                Check(grid.Previewing && !grid.Release(Key.H) && grid.Aim == initialAim && grid.CanRedo &&
                    !grid.CopyPath().Previewing, "Repeat, unrelated release or copy changed the preview");
                Check(Controls.Navigate(grid, second, ModifierKeys.None, false) == Navigation.Preview &&
                    !grid.Previewing, "Second key must only clear the preview, including a numpad alias");
                var early = reverse ? second : first;
                var late = reverse ? first : second;
                Controls.Navigate(grid, early, ModifierKeys.None, true);
                Check(!grid.Release(early), "First release made a decision");
                Controls.Navigate(grid, late, ModifierKeys.None, false);
                Check(!grid.Previewing && !grid.Release(late) && grid.Aim == initialAim && grid.Area == initialArea &&
                    grid.Nudged && grid.Depth == 1 && grid.CanRedo, "Overlap changed the aim, level or history");
                grid.Redo();
                Check(grid.Area == AimGrid.Cell(initialArea, 5), "Overlap lost an undone step");
                grid.Undo();
                Controls.Navigate(grid, first, ModifierKeys.None, false);
                Check(grid.Release(first), "First independent tap failed");
                Controls.Navigate(grid, second, ModifierKeys.None, false);
                Check(grid.Release(second) && grid.Area == AimGrid.Cell(AimGrid.Cell(initialArea,
                    Controls.CellIndex(first)), Controls.CellIndex(second)), "Separate taps should still drill down");
            }
            var test = new AimGrid(bounds, start);
            Controls.Navigate(test, Key.E, ModifierKeys.Shift, false);
            Check(Controls.Navigate(test, Key.E, ModifierKeys.None, false) == Navigation.Preview &&
                test.Release(Key.E) && test.Depth == 1, "Same key should only select once");
            Controls.Navigate(test, Key.Q, ModifierKeys.None, false);
            Check(Controls.Navigate(test, Key.Z, Controls.UndoModifiers, false) == Navigation.Handled &&
                !test.Release(Key.Z) && !test.Release(Key.Q) && test.Depth == 0, "Undo should clear a preview");
            Controls.Navigate(test, Key.Z, Controls.RedoModifiers, false);
            Check(!test.Release(Key.Z) && test.Depth == 1, "Redo must never preview Z");
            Controls.Navigate(test, Key.C, ModifierKeys.None, false);
            Controls.Navigate(test, Key.Home, ModifierKeys.None, false);
            Check(!test.Release(Key.C) && test.Aim == start, "Reset left a pending choice");
            Console.WriteLine("PASS  612 overlapping key sequences leave aim, depth and history intact, ready for the next tap");
        }

        private static void TestRedo()
        {
            var grid = new AimGrid(new Box(-1080, 0, 1080, 1920));
            grid.Redo();
            Check(!grid.CanRedo && grid.Depth == 0, "Redo should be idle on an empty grid");
            grid.Select(2);
            Box topRight = grid.Area;
            grid.Select(3);
            Box selected = grid.Area;
            grid.Nudge(10, 0);
            grid.Nudge(0, -1);
            Pixel aim = grid.Aim;
            grid.Undo();
            Check(grid.CanRedo && !grid.Nudged && grid.Area == selected, "Undo the whole nudge");
            grid.Undo();
            grid.Undo();
            grid.Undo();
            Check(grid.Area == grid.Bounds, "Undo to the beginning");
            Controls.Navigate(grid, Key.Z, Controls.RedoModifiers, false);
            Controls.Navigate(grid, Key.Z, Controls.RedoModifiers, true);
            Check(grid.Area == topRight, "Held redo skipped a step");
            grid.Redo();
            Check(grid.Area == selected && !grid.Nudged, "Second redo skipped a cell");
            grid.Redo();
            Check(grid.Aim == aim && grid.Depth == 2 && !grid.CanRedo, "Redo lost the nudge");
            grid.Select(5);
            grid.Undo();
            Check(grid.Aim == aim, "Undo lost a previous adjustment");
            var saved = grid.CopyPath();
            Check(!saved.CanRedo, "A finished turn should exclude abandoned steps");
            grid.Undo();
            grid.Select(0);
            Check(!grid.CanRedo, "New cell should discard undone choices");
            grid.Undo();
            grid.Nudge(1, 0);
            Check(!grid.CanRedo, "New nudge should discard undone choices");
            grid.Undo();
            grid.Reset();
            Check(!grid.CanRedo && grid.Depth == 0, "Reset should clear both directions");
            var replay = saved.CopyPath();
            replay.Undo();
            replay.Undo();
            Check(replay.Area == topRight && saved.Area == selected && saved.Aim == aim,
                "Revising the replay changed the saved turn");
            replay.Redo();
            replay.Redo();
            Check(replay.Aim == aim, "Restored path lost its adjustment");
            Console.WriteLine("PASS  Undo, redo, grouped nudges, branching and independent turn replay");
        }

        private static void TestOpeningCursor()
        {
            var bounds = new Box(-1080, 0, 1080, 1920);
            var start = new Pixel(-842, 1243);
            var grid = new AimGrid(bounds, start);
            Check(grid.Aim == start && !grid.Nudged && grid.Depth == 0, "Open at pointer with full grid");
            Controls.Navigate(grid, Key.Right, ModifierKeys.None, false);
            Controls.Navigate(grid, Key.Up, ModifierKeys.Shift, false);
            var adjusted = new Pixel(start.X + 1, start.Y - 10);
            Check(grid.Nudged && grid.Aim == adjusted, "Arrow keys must start from current pointer");
            Controls.Navigate(grid, Key.Z, Controls.UndoModifiers, false);
            Check(grid.Aim == start && !grid.Nudged, "Undo first nudge should restore pointer");
            Controls.Navigate(grid, Key.Z, Controls.RedoModifiers, false);
            Check(grid.Aim == adjusted, "Redo first nudge");
            grid.Reset();
            Check(grid.Aim == start && !grid.CanRedo, "Home should reset to the original pointer");
            Controls.Navigate(grid, Key.Z, ModifierKeys.None, false);
            grid.Release(Key.Z);
            Check(grid.Area == AimGrid.Cell(bounds, 6), "Bare Z should still choose bottom left");
            grid.Undo();
            Check(grid.Aim == start && !grid.Nudged, "Undo cell should restore the initial aim");
            Check(Controls.Navigate(grid, Key.Y, ModifierKeys.None, false) == Navigation.Ignored, "Y should not redo");
            grid.Select(4);
            Check(grid.Aim == AimGrid.Center(bounds), "S should still pick the center");
            var edge = new AimGrid(bounds, bounds.Location);
            edge.Nudge(-10, -1);
            Check(!edge.Nudged && edge.Aim == bounds.Location, "Nudge at the screen edge");
            var other = new AimGrid(new Box(0, 0, 3840, 1600), start);
            Check(other.Aim == AimGrid.Center(other.Bounds), "Tab to another display should choose its center");
            Console.WriteLine("PASS  Start at current pointer, fine aim, reset, screen edges and plain Z");
        }

        private static void TestUndoShortcuts()
        {
            const ModifierKeys ctrl = ModifierKeys.Control;
            const ModifierKeys redo = ctrl | ModifierKeys.Shift;
            var grid = new AimGrid(new Box(0, 0, 3840, 1600), new Pixel(50, 200));
            Controls.Navigate(grid, Key.E, ModifierKeys.None, false);
            grid.Release(Key.E);
            Box first = grid.Area;
            Controls.Navigate(grid, Key.A, ModifierKeys.None, false);
            grid.Release(Key.A);
            Box second = grid.Area;
            Controls.Navigate(grid, Key.Right, ModifierKeys.Shift, false);
            Pixel aim = grid.Aim;
            Controls.Navigate(grid, Key.Back, ModifierKeys.None, false);
            Controls.Navigate(grid, Key.Back, ModifierKeys.None, true);
            Check(grid.Area == second && !grid.Nudged, "Backspace should undo just the nudge");
            Controls.Navigate(grid, Key.Z, ctrl, false);
            Controls.Navigate(grid, Key.Z, ctrl, true);
            Check(grid.Area == first, "Ctrl+Z should undo just one cell");
            Controls.Navigate(grid, Key.Z, redo, false);
            Check(grid.Area == second && !grid.Nudged, "Ctrl+Shift+Z should redo the cell");
            Controls.Navigate(grid, Key.Z, redo, false);
            Check(grid.Aim == aim && !grid.CanRedo, "Ctrl+Shift+Z should redo the nudge");
            Controls.Navigate(grid, Key.Z, ctrl, false);
            Controls.Navigate(grid, Key.Back, ModifierKeys.None, false);
            Check(grid.Area == first, "Backspace and Ctrl+Z should share history");
            Check(Controls.Navigate(grid, Key.Back, ctrl, false) == Navigation.Ignored && grid.Area == first,
                "Modified Backspace should not undo another step");
            Controls.Navigate(grid, Key.Z, ModifierKeys.None, false);
            grid.Release(Key.Z);
            Check(!grid.CanRedo && grid.Area == AimGrid.Cell(first, 6), "Plain Z must start a new branch");
            Console.WriteLine("PASS  Ctrl+Z, Backspace and Ctrl+Shift+Z share one history, one action per press");
        }

        private static void Render(FrameworkElement view, string name, int width, int height)
        {
            view.Measure(new Size(width, height));
            view.Arrange(new Rect(0, 0, width, height));
            view.UpdateLayout();
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(view);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var output = File.Create("build/" + name + ".png")) encoder.Save(output);
        }

        private static void TestPairLabels(Box bounds, int lastDepth, double scale)
        {
            var grid = new AimGrid(bounds);
            var surface = new GridSurface { Grid = grid, Pairs = true };
            Size size = new Size(bounds.Width / scale, bounds.Height / scale);
            surface.Measure(size);
            surface.Arrange(new Rect(size));
            for (int depth = 0; depth <= lastDepth + 1; ++depth)
            {
                var layout = surface.MeasurePairs();
                Check(layout.HasValue == (depth <= lastDepth),
                    "Unexpected pair visibility at " + grid.Area + " (depth " + depth + ", scale " + scale + ")");
                if (!layout.HasValue) break;
                for (int i = 0; i < 9; ++i)
                for (int j = 0; j < 9; ++j)
                {
                    Box cell = AimGrid.Cell(AimGrid.Cell(grid.Area, i), j);
                    Check(layout.Value.BadgeSize.Width + 2 * layout.Value.Inset <= cell.Width / scale &&
                        layout.Value.BadgeSize.Height + 2 * layout.Value.Inset <= cell.Height / scale,
                        "Pair label overflow in " + cell);
                }
                grid.Select(depth % 2 == 0 ? 2 : 3);
            }
            grid.Undo();
            Check(surface.MeasurePairs().HasValue, "Undo should restore pairs");
            surface.Pairs = false;
            Check(!surface.MeasurePairs().HasValue, "Single-key mode should stay single");
        }

        private static void RenderViews()
        {
            var guide = new Guide("Ctrl + Alt + G", delegate { }, delegate { });
            var content = (FrameworkElement)guide.Window.Content;
            ((System.Windows.Controls.ScrollViewer)content).Background = guide.Window.Background;
            content.Measure(new Size(772, double.PositiveInfinity));
            Render(content, "practice", 772, (int)Math.Ceiling(content.DesiredSize.Height));
            var view = (GridSurface)((System.Windows.Controls.Border)guide.Window.FindName("Preview")).Child;
            // Send routed events only to the hidden lesson, with no system input.
            var hwnd = new WindowInteropHelper(guide.Window).EnsureHandle();
            var source = HwndSource.FromHwnd(hwnd);
            Action<Key, RoutedEvent> send = (key, kind) => guide.Window.RaiseEvent(
                new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = kind });
            send(Key.E, Keyboard.PreviewKeyDownEvent);
            Check(view.Grid.PreviewCell == 2 && view.Grid.Depth == 0, "Practice should preview E");
            Render(content, "preview", 772, (int)Math.Ceiling(content.DesiredSize.Height));
            send(Key.Q, Keyboard.PreviewKeyDownEvent);
            Check(!view.Grid.Previewing, "Practice should clear the preview before either key is released");
            send(Key.Q, Keyboard.PreviewKeyUpEvent);
            send(Key.E, Keyboard.PreviewKeyUpEvent);
            Check(view.Grid.Depth == 0, "Overlapping keys selected a practice cell");
            send(Key.E, Keyboard.PreviewKeyDownEvent);
            send(Key.E, Keyboard.PreviewKeyUpEvent);
            Check(view.Grid.Area == AimGrid.Cell(view.Grid.Bounds, 2), "Single tap in practice");
            view.InvalidateVisual();
            Render(view, "practice-next", 716, 252);
            var surface = new GridSurface { Grid = new AimGrid(new Box(0, 0, 1440, 810), new Pixel(655, 757)),
                MonitorCount = 2, MonitorNumber = 1, CanRecall = true };
            Render(surface, "overlay", 1440, 810);
            surface.Pairs = true;
            surface.InvalidateVisual();
            Render(surface, "pairs", 1440, 810);
            surface.Grid.Preview(Key.NumPad9);
            surface.InvalidateVisual();
            Render(surface, "pair-choices", 1440, 810);
            surface.Grid.ResetKeys();
            surface.CanRecall = false;
            surface.Shortcut = "Ctrl+Alt+G";
            surface.Drag = DragSource.Keyboard;
            surface.InvalidateVisual();
            Render(surface, "drag", 1440, 810);
            Render(new GridSurface { Grid = new AimGrid(new Box(0, 0, 960, 540)), Pairs = true, Drag = DragSource.Keyboard },
                "compact-drag", 960, 540);
            surface.Drag = DragSource.Mouse;
            surface.InvalidateVisual();
            Render(surface, "mouse-drag", 1440, 810);
            surface.Drag = DragSource.None;
            surface.Grid.Select(2);
            surface.InvalidateVisual();
            Render(surface, "refine", 1440, 810);
            surface.Grid.Select(3);
            surface.InvalidateVisual();
            Render(surface, "precision", 1440, 810);
            surface.Grid.Select(1);
            surface.Grid.Nudge(1, 0);
            surface.HoverPosition = surface.Grid.Aim;
            surface.InvalidateVisual();
            Render(surface, "hover", 1440, 810);
            surface.HoverPosition = null;
            surface.Grid.Preview(Key.D);
            surface.InvalidateVisual();
            Render(surface, "small-choices", 1440, 810);
            Render(new GridSurface { Grid = new AimGrid(new Box(0, 0, 427, 178)), Pairs = true }, "compact-pairs", 427, 178);
            Render(new GridSurface { Grid = new AimGrid(new Box(0, 0, 360, 640)), Pairs = true }, "portrait-pairs", 360, 640);
            Console.WriteLine("PASS  Loaded and rendered the guide and overlay at three depths");
        }

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                using (App.TrayIcon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location))
                {
                    TestGeometry();
                    TestKeys();
                    TestNudges();
                    TestChoices();
                    TestRedo();
                    TestOpeningCursor();
                    TestUndoShortcuts();
                    TestPairLabels(new Box(0, 0, 3840, 1600), 2, 1);
                    TestPairLabels(new Box(-1080, 0, 1080, 1920), 1, 1);
                    TestPairLabels(new Box(0, 0, 1440, 810), 1, 1);
                    TestPairLabels(new Box(0, 0, 3840, 1600), 1, 1.5);
                    Console.WriteLine("PASS  Key pairs at every fitting depth, scaled layouts, fallback and undo");
                    RenderViews();
                    if (args.Contains("--desktop") || args.Contains("--hover")) Desktop(args.Contains("--hover"));
                }
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }

    }
}
