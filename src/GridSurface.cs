using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Box = System.Drawing.Rectangle;
using Pixel = System.Drawing.Point;

namespace Keycurse
{
    internal enum DragSource { None, Keyboard, Mouse }

    // Both the desktop overlay and the isolated lesson use this same drawing surface.
    internal sealed class GridSurface : FrameworkElement
    {
        public AimGrid Grid;
        public Pixel? LessonTarget, HoverPosition;
        public bool Practice, Peek, Pairs, CanRecall, WaitingForEnter;
        public DragSource Drag;
        public bool Dragging { get { return Drag != DragSource.None; } }
        public string Shortcut;
        public int MonitorNumber, MonitorCount;

        private static readonly Brush Mint = ColorBrush(255, 109, 252, 205);
        private static readonly Brush Highlight = ColorBrush(58, 109, 252, 205);
        private static readonly Brush Ink = ColorBrush(244, 13, 22, 33);
        private static readonly Brush Shadow = ColorBrush(155, 4, 10, 18);
        private static readonly Brush Line = ColorBrush(192, 212, 244, 242);
        private static readonly Brush Dim = ColorBrush(77, 4, 10, 18);
        private static readonly Brush Soft = ColorBrush(255, 185, 202, 218);
        private static readonly Brush Gold = ColorBrush(255, 255, 187, 89);
        private static readonly Typeface Face = new Typeface("Segoe UI Semibold");
        private static readonly Typeface Code = new Typeface("Consolas");

        private static Brush ColorBrush(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private Point Map(double x, double y)
        {
            return new Point((x - Grid.Bounds.X) * ActualWidth / Grid.Bounds.Width,
                (y - Grid.Bounds.Y) * ActualHeight / Grid.Bounds.Height);
        }

        private Point MapPixel(Pixel p) { return Map(p.X + 0.5, p.Y + 0.5); }
        private Rect MapBox(Box b) { return new Rect(Map(b.Left, b.Top), Map(b.Right, b.Bottom)); }

        private FormattedText Text(string text, double size, Brush brush, Typeface face)
        {
            return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                face, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }

        private static void Badge(DrawingContext dc, Rect box, FormattedText label, bool selected = false)
        {
            dc.DrawRoundedRectangle(selected ? Mint : Ink, new Pen(selected ? Ink : Line, 1), box, 5, 5);
            dc.DrawText(label, new Point(box.X + (box.Width - label.Width) / 2, box.Y + (box.Height - label.Height) / 2));
        }

        private void Keycap(DrawingContext dc, double x, double y, double size, int index)
        {
            bool held = Grid.PreviewCell == index;
            Badge(dc, new Rect(x, y, size, size),
                Text(AimGrid.Letters[index].ToString(), size * 0.61, held ? Ink : Mint, Code), held);
        }

        private void HighlightPreview(DrawingContext dc)
        {
            var cell = MapBox(AimGrid.Cell(Grid.Area, Grid.PreviewCell));
            dc.DrawRectangle(Highlight, null, cell);
            if (Math.Min(cell.Width, cell.Height) < 10)
            {
                dc.DrawRectangle(null, new Pen(Mint, 1), cell);
                return;
            }
            cell.Inflate(-3, -3);
            dc.DrawRectangle(null, new Pen(Shadow, 5), cell);
            dc.DrawRectangle(null, new Pen(Mint, 3), cell);
        }

        private Point LabelOrigin(Rect cell, Size size, double inset, Point aim)
        {
            var corner = new Point(cell.Left + inset, cell.Top + inset);
            if (Grid.Depth != 0 || Practice) return corner;
            // On a fresh grid the pointer can be directly under any key label.
            var exclusion = new Rect(corner, size);
            exclusion.Inflate(24, 24);
            if (!exclusion.Contains(aim)) return corner;
            if (aim.X < cell.Left + cell.Width / 2) corner.X = cell.Right - size.Width - inset;
            if (aim.Y < cell.Top + cell.Height / 2) corner.Y = cell.Bottom - size.Height - inset;
            return corner;
        }

        private void Dividers(DrawingContext dc, Box box, bool minor)
        {
            Rect area = MapBox(box);
            // Light lines with a dark edge remain visible over both light and dark windows.
            foreach (Pen pen in new[] { new Pen(Shadow, minor ? 2 : 4), new Pen(Line, minor ? 0.8 : 1.4) })
            {
                for (int i = 1; i <= 2; ++i)
                {
                    double x = MapBox(AimGrid.Cell(box, i)).Left;
                    double y = MapBox(AimGrid.Cell(box, i * 3)).Top;
                    dc.DrawLine(pen, new Point(x, area.Top), new Point(x, area.Bottom));
                    dc.DrawLine(pen, new Point(area.Left, y), new Point(area.Right, y));
                }
            }
        }

        internal struct PairLayout
        {
            public Size BadgeSize;
            public double FontSize, Inset;
        }

        internal PairLayout? MeasurePairs()
        {
            if (!Pairs || (Grid.Nudged && !Grid.Previewing) || Peek) return null;

            // Each key advances the preview by one letter. Check the actual
            // rounded subdivisions in display units, including fractional DPI.
            double width = double.MaxValue, height = double.MaxValue;
            for (int i = 0; i < 9; ++i)
            {
                Box parent = AimGrid.Cell(Grid.Area, i);
                for (int j = 0; j < 9; ++j)
                {
                    Rect cell = MapBox(AimGrid.Cell(parent, j));
                    width = Math.Min(width, cell.Width);
                    height = Math.Min(height, cell.Height);
                }
            }

            // Consolas is monospaced. Shrink the padding and type together,
            // leaving at least two units for the grid lines on each side.
            foreach (double font in new[] { 17.0, 13.5, 11.0 })
            {
                var text = Text("WW", font, Mint, Code);
                bool compact = font == 11;
                var size = new Size(Math.Ceiling(text.Width) + (compact ? 4 : 12),
                    Math.Ceiling(text.Height) + (compact ? 1 : 6));
                if (!compact && (width < size.Width * 2 || height < size.Height * 2)) continue;
                double inset = Math.Min(width - size.Width, height - size.Height) / 2;
                if (inset >= 2)
                    return new PairLayout { BadgeSize = size, FontSize = font, Inset = compact ? 2 : Math.Min(9, Math.Floor(inset)) };
            }
            return null;
        }

        private void DrawPairs(DrawingContext dc, PairLayout layout, Point aim)
        {
            for (int i = 0; i < 9; ++i)
            {
                Box parent = AimGrid.Cell(Grid.Area, i);
                Dividers(dc, parent, true);
                for (int j = 0; j < 9; ++j)
                {
                    Rect cell = MapBox(AimGrid.Cell(parent, j));
                    Point origin = LabelOrigin(cell, layout.BadgeSize, layout.Inset, aim);
                    string keys = AimGrid.Letters[i].ToString() + AimGrid.Letters[j];
                    var badge = new Rect(origin, layout.BadgeSize);
                    if (Grid.Depth > 0 && i == 4 && j == 4 && aim.X - origin.X < layout.BadgeSize.Width + 3 &&
                        aim.Y - origin.Y < layout.BadgeSize.Height + 3)
                    {
                        // Leave a gap for the exact aim point between the two S keys.
                        keys = keys.Insert(1, " ");
                        badge.Width = Math.Min(cell.Width - 2, badge.Width + layout.FontSize * 0.55);
                        badge.X = cell.Left + (cell.Width - badge.Width) / 2;
                        badge.Y = cell.Top + (cell.Height - badge.Height) / 2;
                    }
                    bool held = Grid.PreviewCell == i;
                    var label = Text(keys, layout.FontSize, held ? Ink : Mint, Code);
                    if (!held) label.SetForegroundBrush(Brushes.White, keys.Length - 1, 1);
                    Badge(dc, badge, label, held);
                }
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (Grid == null || ActualHeight <= 0 || ActualWidth <= 0) return;
            Rect full = new Rect(RenderSize);
            Rect area = MapBox(Grid.Area);
            Point aim = MapPixel(Grid.Aim);
            bool compactAim = false;
            // Cover even clear pixels so a physical click can dismiss the overlay.
            dc.DrawRectangle(ColorBrush(1, 0, 0, 0), null, full);
            if (!Peek)
            {
                bool choosing = Grid.Previewing;
                if (choosing && (area.Width < 135 || area.Height < 135)) compactAim = true;
                bool showGrid = !Grid.Nudged || choosing;
                if (Grid.Depth > 0 && showGrid)
                    dc.DrawGeometry(Dim, null, new CombinedGeometry(GeometryCombineMode.Exclude,
                        new RectangleGeometry(full), new RectangleGeometry(area)));

                bool showLabels = area.Width >= 165 && area.Height >= 81;
                PairLayout? pairs = MeasurePairs();
                if (choosing) HighlightPreview(dc);
                if (showGrid && area.Width >= 18 && area.Height >= 15 && (!Practice || Grid.Depth < 2 || choosing))
                {
                    if (pairs.HasValue)
                    {
                        DrawPairs(dc, pairs.Value, aim);
                        Rect center = MapBox(AimGrid.Cell(AimGrid.Cell(Grid.Area, 4), 4));
                        compactAim |= Grid.Depth > 0 && aim.X - center.Left < pairs.Value.Inset + pairs.Value.BadgeSize.Width + 24 &&
                            aim.Y - center.Top < pairs.Value.Inset + pairs.Value.BadgeSize.Height + 24;
                        if (compactAim) dc.DrawRectangle(null, new Pen(Mint, 2), center);
                    }
                    Dividers(dc, Grid.Area, false);
                    dc.DrawRectangle(null, new Pen(Shadow, 4), area);
                    dc.DrawRectangle(null, new Pen(Mint, 2), area);
                    if (showLabels && !pairs.HasValue)
                    {
                        bool compact = area.Height < 141;
                        double size = compact ? 18 : Practice ? 21 : area.Height >= 430 ? 34 : area.Height >= 210 ? 26 : 20;
                        for (int i = 0; i < 9; ++i)
                        {
                            Rect cell = MapBox(AimGrid.Cell(Grid.Area, i));
                            double pad = compact ? 4 : Practice ? 5 : Math.Round(size * 0.4);
                            Point origin = LabelOrigin(cell, new Size(size, size), pad, aim);
                            Keycap(dc, origin.X, origin.Y, size, i);
                        }
                    }
                }
                if (!Practice)
                {
                    if (!showLabels && showGrid) DrawKeyMap(dc, area);
                    DrawHints(dc, aim, pairs);
                }
            }
            if (LessonTarget.HasValue)
            {
                Point target = MapPixel(LessonTarget.Value);
                double halo = Grid.Depth == 0 ? 19 : 13;
                dc.DrawEllipse(ColorBrush(44, 255, 187, 89), null, target, halo, halo);
                dc.DrawEllipse(null, new Pen(Gold, 2), target, 10, 10);
                dc.DrawEllipse(Gold, null, target, 5, 5);
            }
            DrawAim(dc, aim, compactAim, Dragging ? Gold : Mint);
        }

        private static void DrawAim(DrawingContext dc, Point aim, bool compact, Brush color)
        {
            dc.DrawEllipse(color, new Pen(Ink, 1), aim, 1.5, 1.5);
            if (compact) return;
            foreach (Pen pen in new[] { new Pen(Shadow, 4), new Pen(color, 2) })
            {
                dc.DrawEllipse(null, pen, aim, 14, 14);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    dc.DrawLine(pen, new Point(aim.X + sign * 8, aim.Y), new Point(aim.X + sign * 21, aim.Y));
                    dc.DrawLine(pen, new Point(aim.X, aim.Y + sign * 8), new Point(aim.X, aim.Y + sign * 21));
                }
            }
        }

        private void DrawKeyMap(DrawingContext dc, Rect area)
        {
            // Move the key legend off the target when keys no longer fit inside it.
            double x = area.Left + area.Width / 2;
            double y = area.Top + area.Height / 2;
            x += x < ActualWidth / 2 ? 92 : -180;
            y = Math.Max(12, Math.Min(ActualHeight - 100, y - 44));
            dc.DrawRoundedRectangle(Ink, null, new Rect(x, y, 88, 88), 9, 9);
            for (int i = 0; i < 9; ++i)
                Keycap(dc, x + 7 + (i % 3) * 26, y + 7 + (i / 3) * 26, 22, i);
        }

        private void DrawHints(DrawingContext dc, Point aim, PairLayout? pairs)
        {
            string stage = Grid.Nudged ? "Fine aim" : pairs.HasValue ? "Type a pair" : Grid.Depth == 0 ? "Pick a cell" : "Refine or finish";
            if (Dragging) stage = "Left held";
            else if (Grid.Previewing) stage = "Preview";
            else if (WaitingForEnter) stage = "Click pending";
            else if (HoverPosition == Grid.Aim) stage = "Live hover";
            var tag = Text(stage, 14, Dragging ? Gold : Mint, Face);
            string drop = Drag == DragSource.Mouse ? "Release mouse to drop" : "Enter  Drop";
            string head = Dragging ? drop : "Space  Move     Enter  Click     Enter twice  Drag";
            if (Dragging && Shortcut != null) head += "     " + Shortcut + "  Fresh grid";
            if (!Dragging && HoverPosition == Grid.Aim) head = "Space  Keep     Enter  Click     Enter twice  Drag";
            if (WaitingForEnter) head = "Enter again to drag";
            else if (Grid.CanRedo) head += "     " + Controls.RedoShortcut + "  Redo";
            else if (CanRecall) head += "     " + Controls.RedoShortcut + "  Last aim";
            string tail = Grid.Depth == 0 && !Grid.Nudged ? (Pairs ? "     G  Single keys" : "     G  Key pairs")
                : "     " + Controls.UndoShortcut + "  Undo";
            if (MonitorCount > 1) tail += "     Tab  Display " + MonitorNumber + "/" + MonitorCount;
            string escape = Drag == DragSource.Keyboard ? "     Esc  Release here" :
                Drag == DragSource.Mouse ? "     Esc  Hide grid" : "     Esc  Cancel";
            tail += "     Hold H  Peek     F1  Help" + escape;
            string actions = Dragging ? "     Grid or mouse  Move" : "     R  Right-click     F  Double-click";
            actions += "     Arrows  Nudge";
            bool showSteps = HoverPosition == Grid.Aim || (Dragging && Grid.Nudged);
            if (showSteps)
                actions = "     Arrows  1 px     Shift + arrows  10 px     Ctrl + Shift + arrows  100 px";
            var keys = Text(head + actions + tail, 14, Soft, Face);
            if (Grid.Previewing)
            {
                head = "Release to choose     Another grid key clears the preview";
                keys = Text(head + escape, 14, Soft, Face);
            }
            else if (showSteps && keys.Width + tag.Width + 80 > ActualWidth)
                keys = Text(head + actions + escape, 13, Soft, Face);
            if (keys.Width + tag.Width + 80 > ActualWidth) keys = Text(head + tail, 13, Soft, Face);
            if (keys.Width + tag.Width + 80 > ActualWidth) keys = Text(head + escape, 12, Soft, Face);
            if (keys.Width + tag.Width + 80 > ActualWidth)
                keys = Text(Grid.Previewing ? "Second key clears preview" : Dragging ? drop : "Enter twice  Drag", 12, Soft, Face);
            double w = keys.Width + tag.Width + 66;
            double x = (ActualWidth - w) / 2;
            bool above = aim.Y > ActualHeight * 0.6;
            double y = above ? 18 : ActualHeight - 62;
            if (pairs.HasValue && Grid.Depth == 0)
            {
                int edge = above ? 0 : 8;
                Rect row = MapBox(AimGrid.Cell(AimGrid.Cell(Grid.Area, edge), edge));
                y = Math.Max(y, row.Top + pairs.Value.Inset + pairs.Value.BadgeSize.Height + 2);
                if (y + 44 >= row.Bottom)
                {
                    // Keep a compact hold indicator below the pair labels on
                    // small displays, even if the full hint bar won't fit.
                    if (Dragging && row.Bottom - y >= 22)
                    {
                        var held = Text("Left held    " + drop, 12, Gold, Face);
                        Badge(dc, new Rect((ActualWidth - held.Width) / 2 - 9, y, held.Width + 18, 21), held);
                    }
                    return;
                }
            }
            dc.DrawRoundedRectangle(Ink, new Pen(Dragging ? Gold : Soft, 1), new Rect(x, y, w, 44), 12, 12);
            dc.DrawText(tag, new Point(x + 18, y + (44 - tag.Height) / 2));
            x += 33 + tag.Width;
            dc.DrawLine(new Pen(Soft, 1), new Point(x, y + 14), new Point(x, y + 30));
            dc.DrawText(keys, new Point(x + 15, y + (44 - keys.Height) / 2));
        }
    }
}
