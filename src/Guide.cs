using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Box = System.Drawing.Rectangle;
using Pixel = System.Drawing.Point;

namespace Keycurse
{
    // A practice session owns only coordinates in a virtual rectangle. It has no
    // reference to the desktop input API, even when a lesson ends with Enter.
    internal sealed class Lesson
    {
        public readonly AimGrid Grid = new AimGrid(new Box(0, 0, 720, 252));
        private static readonly string[] Paths = { "EA", "ZD" };
        private static readonly string[] Positions = { "top left", "top middle", "top right",
            "middle left", "center", "middle right", "bottom left", "bottom middle", "bottom right" };
        public int Step { get; private set; }
        public bool Complete { get { return Step == Paths.Length; } }

        public Pixel? Target
        {
            get
            {
                if (Complete) return null;
                Box box = Grid.Bounds;
                foreach (char key in Paths[Step])
                    box = AimGrid.Cell(box, AimGrid.Letters.IndexOf(key));
                return AimGrid.Center(box);
            }
        }

        private bool Aligned
        {
            get
            {
                if (!Target.HasValue) return false;
                Pixel target = Target.Value;
                int x = Grid.Aim.X - target.X, y = Grid.Aim.Y - target.Y;
                return x * x + y * y <= 36;
            }
        }

        public void TryAction(PointerAction action)
        {
            if (Aligned && action == (Step == 0 ? PointerAction.Move : PointerAction.Click))
            {
                ++Step;
                Grid.Reset();
            }
        }

        public string Hint(string shortcut)
        {
            if (Complete) return "You got both targets. Try " + (shortcut ?? "Open desktop grid") + " on the desktop.";
            if (Grid.Previewing) return "Release to choose. Press another grid key to clear the preview.";
            if (Aligned) return Step == 0 ? "On target! Press Space to move without clicking." :
                "On target! Press Enter to practice a left click.";
            if (Grid.Nudged || !Grid.Area.Contains(Target.Value))
                return "Press " + Controls.UndoShortcut + " to go back one step and try again.";
            for (int i = 0; i < 9; i++)
            {
                if (AimGrid.Cell(Grid.Area, i).Contains(Target.Value))
                    return "Hold " + AimGrid.Letters[i] + " to preview the " + Positions[i] + " cell. Release to choose it.";
            }
            return "Press Home to reset the grid.";
        }
    }

    internal sealed class Guide
    {
        private readonly Window window;
        internal Window Window { get { return window; } }
        private readonly GridSurface preview = new GridSurface { Practice = true, Focusable = true };
        private Lesson lesson = new Lesson();
        private readonly string shortcut;

        public Guide(string shortcut, Action startGrid, Action quit)
        {
            this.shortcut = shortcut;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Guide.xaml"))
                window = (Window)XamlReader.Load(stream);
            window.MaxHeight = SystemParameters.WorkArea.Height * 0.96;
            Find<Image>("Mark").Source = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                App.TrayIcon.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            Find<TextBlock>("Hotkey").Text = shortcut ?? "Shortcut busy";
            Find<System.Windows.Documents.Run>("DragShortcut").Text = shortcut ?? "the grid shortcut";
            Find<Button>("Quit").Click += delegate { quit(); };
            Find<Button>("Restart").Click += delegate { lesson = new Lesson(); Refresh(); preview.Focus(); };
            Find<Button>("Open").Click += delegate { startGrid(); };
            Find<Border>("Preview").Child = preview;
            preview.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                preview.Focus();
                Point pos = e.GetPosition(preview);
                var pixel = new Pixel((int)(pos.X * lesson.Grid.Bounds.Width / preview.ActualWidth),
                    (int)(pos.Y * lesson.Grid.Bounds.Height / preview.ActualHeight));
                for (int i = 0; i < 9; i++)
                    if (AimGrid.Cell(lesson.Grid.Area, i).Contains(pixel))
                    {
                        lesson.Grid.Select(i);
                        Refresh();
                        break;
                    }
            };
            window.PreviewKeyDown += KeyDown;
            window.PreviewKeyUp += delegate(object sender, KeyEventArgs e)
            {
                if (!lesson.Grid.Release(e.Key == Key.System ? e.SystemKey : e.Key)) return;
                e.Handled = true;
                Refresh();
            };
            window.Deactivated += delegate { lesson.Grid.ResetKeys(); Refresh(); };
            window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                e.Cancel = true;
                window.Hide();
            };

            AddReference("Space", "Move only");
            AddReference("Enter", "Left click");
            AddReference("R", "Right click");
            AddReference("F", "Double click");
            AddReference("M", "Middle click");
            AddReference("Tab", "Switch display");
            AddReference("Arrows", "Nudge 1 px");
            AddReference("Shift + arrows", "Nudge 10 px");
            AddReference("Ctrl + Shift + arrows", "Nudge 100 px");
            AddReference(Controls.UndoShortcut, "Undo");
            AddReference(Controls.RedoShortcut, "Redo");
            AddReference("Hold H", "Peek through");
            AddReference("Home", "Reset grid");
            AddReference("Esc", "Cancel");
            AddReference("G", "Toggle key pairs");
            Find<TextBlock>("RecallHint").Text = "Press " + Controls.RedoShortcut + " first on a new grid to restore your last aim.";
            Refresh();
        }

        private T Find<T>(string name) where T : class { return (T)window.FindName(name); }

        private void AddReference(string key, string meaning)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
            row.Children.Add(new Border {
                Background = new SolidColorBrush(Color.FromRgb(39, 53, 70)), CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 3, 8, 3), MinWidth = 28,
                Child = new TextBlock { Text = key, FontSize = 13, FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center }
            });
            row.Children.Add(new TextBlock { Text = meaning, Foreground = (Brush)window.Resources["Subtle"],
                Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            Find<Panel>("Reference").Children.Add(row);
        }

        public void Show()
        {
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Show();
            window.Activate();
            preview.Focus();
        }

        private void Refresh()
        {
            Find<TextBlock>("Stage").Text = lesson.Complete ? "Complete" : "Target " + (lesson.Step + 1) + " of 2";
            Find<TextBlock>("Prompt").Text = lesson.Hint(shortcut);
            preview.Grid = lesson.Grid;
            preview.LessonTarget = lesson.Target;
            preview.InvalidateVisual();
        }

        private void KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; window.Hide(); return; }
            if (Keyboard.FocusedElement is Button && (e.Key == Key.Space || e.Key == Key.Enter)) return;
            var result = Controls.Navigate(lesson.Grid, e.Key, Keyboard.Modifiers, e.IsRepeat);
            if (result != Navigation.Ignored)
                preview.Focus();
            else if (Keyboard.Modifiers == ModifierKeys.None && Controls.ActionFor(e.Key) != PointerAction.None)
            {
                if (!e.IsRepeat && !lesson.Grid.Previewing) lesson.TryAction(Controls.ActionFor(e.Key));
            }
            else return;
            Refresh();
            e.Handled = true;
        }
    }
}
