using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace DesktopZones;

/// <summary>Draws the zones and, in edit mode, lets the mouse reshape the selected one.</summary>
internal sealed class ZoneVisual(List<Zone> zones) : FrameworkElement
{
    private const double HandleRadius = 7;

    // Icon images start 14 units from a cell's side, so an arc this size still clears them.
    private const double CornerRadius = 20;
    private DesktopGrid? _grid;
    private Zone? _selected;
    private bool _editing;
    private Drag? _drag;

    /// <summary>What dragging can change about a zone.</summary>
    private sealed record Layout(IReadOnlyList<GridPoint> Corners, LabelPoint? LabelAt, double? LabelWidth, double? LabelHeight)
    {
        public static Layout Of(Zone z) => new(z.Corners, z.LabelAt, z.LabelWidth, z.LabelHeight);
    }

    /// <summary>One mouse drag. Move gets the mouse position and changes the selected zone.</summary>
    private sealed record Drag(Layout Before, Action<Point> Move);

    private sealed record Label(FormattedText Text, LabelSpot Spot);

    /// <summary>The user finished dragging or removed a corner.</summary>
    public event Action? LayoutChanged;

    /// <summary>The user double-clicked a name label.</summary>
    public event Action? NameEditRequested;
    public event Action? SelectionChanged;

    /// <summary>Nothing is drawn until the grid is known.</summary>
    public DesktopGrid? Grid
    {
        get => _grid;
        set
        {
            if (_grid == value)
                return;
            _grid = value;
            InvalidateVisual();
        }
    }

    public Zone? Selected
    {
        get => _selected;
        set
        {
            if (_selected == value)
                return;
            EndDrag();
            _selected = value;
            InvalidateVisual();
            SelectionChanged?.Invoke();
        }
    }

    public bool Editing
    {
        get => _editing;
        set
        {
            EndDrag();
            _editing = value;
            InvalidateVisual();
        }
    }

    private double Scale => VisualTreeHelper.GetDpi(this).DpiScaleX;

    protected override void OnRender(DrawingContext dc)
    {
        // Shapes are in physical pixels; undo WPF's scaling. Assumes the window starts at (0,0).
        dc.PushTransform(new ScaleTransform(1 / Scale, 1 / Scale));

        // Dims the desktop, and makes every pixel solid enough to receive the mouse.
        if (Editing)
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0x50, 0, 0, 0)), null, new Rect(0, 0, ActualWidth * Scale, ActualHeight * Scale));

        if (Grid is { } grid)
        {
            foreach (var zone in zones)
                DrawZone(dc, zone, grid);
            if (Editing && Selected is { } selected)
                DrawHandles(dc, ToPixels(selected.Corners, grid), LabelOf(selected, grid));
        }
        dc.Pop();
    }

    private void DrawZone(DrawingContext dc, Zone zone, DesktopGrid grid)
    {
        var color = ParseColor(zone.Color);
        var fill = new SolidColorBrush(color) { Opacity = 0.125 };
        dc.DrawGeometry(fill, new Pen(new SolidColorBrush(color), zone.Thickness), Outline(zone, grid));

        if (LabelOf(zone, grid) is not { } label)
            return;
        var box = label.Spot.Box;
        dc.PushTransform(new MatrixTransform(label.Spot.Transform));
        dc.DrawRectangle(new SolidColorBrush(color), null, box);
        dc.DrawText(label.Text, new Point(box.X + (box.Width - label.Text.Width) / 2, box.Y + (box.Height - label.Text.Height) / 2));
        dc.Pop();
    }

    private Label? LabelOf(Zone zone, DesktopGrid grid)
    {
        if (string.IsNullOrWhiteSpace(zone.Name))
            return null;

        var color = ParseColor(zone.Color);
        var ink = zone.FontColor is { } chosen ? new SolidColorBrush(ParseColor(chosen))
            : color.R * 0.3 + color.G * 0.59 + color.B * 0.11 > 140 ? Brushes.Black : Brushes.White;
        var padding = 8 * Scale;
        var text = new FormattedText(zone.Name, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(zone.FontFamily), zone.FontSize * Scale, ink, 1)
        {
            MaxTextWidth = Math.Max(1, zone.LabelWidth * Scale - padding ?? zone.FontSize * 18 * Scale),
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };
        var size = new Size(Math.Ceiling(zone.LabelWidth * Scale ?? text.Width + padding),
            Math.Ceiling(Math.Max(text.Height, zone.LabelHeight * Scale ?? 0)));

        var points = ToPixels(zone.Corners, grid);
        var anchor = zone.LabelAt is { } at
            ? new Point(grid.Left + at.Column * grid.CellWidth, grid.Top + at.Row * grid.CellHeight)
            : ZoneOutline.DefaultAnchor(points);
        var gap = zone.Thickness / 2.0;
        return new Label(text, ZoneOutline.PlaceLabel(points, anchor, size, gap, zone.Rounded ? CornerRadius * Scale : -gap,
            new Rect(0, 0, ActualWidth * Scale, ActualHeight * Scale)));
    }
    private void DrawHandles(DrawingContext dc, Point[] points, Label? label)
    {
        var pen = new Pen(Brushes.Black, Scale);
        for (var i = 0; i < points.Length; i++)
        {
            dc.DrawEllipse(Brushes.LightGray, pen, Middle(points, i), 4 * Scale, 4 * Scale);
            dc.DrawEllipse(Brushes.White, pen, points[i], HandleRadius * Scale, HandleRadius * Scale);
        }

        if (label is not null)
            dc.DrawRectangle(Brushes.White, pen, new Rect(label.Spot.Handle - new Vector(4, 4) * Scale, new Size(8 * Scale, 8 * Scale)));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!Editing || Grid is not { } grid)
            return;

        var mouse = Mouse(e);
        if (Selected is { } zone)
        {
            if (LabelOf(zone, grid) is { } own && IsNear(own.Spot.Handle, mouse))
            {
                BeginDrag(p => ResizeLabel(zone, grid, own.Spot, p));
                return;
            }

            var points = ToPixels(zone.Corners, grid);
            var corner = Array.FindIndex(points, p => IsNear(p, mouse));
            if (corner >= 0)
            {
                BeginDrag(p => MoveCorner(zone, grid, zone.Corners, corner, p));
                return;
            }

            var edge = Enumerable.Range(0, points.Length).FirstOrDefault(i => IsNear(Middle(points, i), mouse), -1);
            if (edge >= 0)
            {
                // The new corner becomes part of the zone once it is dragged to a valid place.
                var withNew = zone.Corners.ToList();
                withNew.Insert(edge + 1, grid.Snap(mouse.X, mouse.Y));
                BeginDrag(p => MoveCorner(zone, grid, withNew, edge + 1, p));
                return;
            }
        }

        // Prefer the selected zone when zones overlap, then the one drawn on top. Labels lie above all insides.
        var front = zones.AsEnumerable().Reverse().OrderByDescending(z => z == Selected).ToList();
        if (front.Find(z => LabelOf(z, grid)?.Spot.Contains(mouse) == true) is { } named)
        {
            Selected = named;
            if (e.ClickCount == 2)
            {
                NameEditRequested?.Invoke();
                return;
            }

            var grabbed = LabelOf(named, grid)!.Spot.Anchor;
            BeginDrag(p => MoveLabel(named, grid, grabbed + (p - mouse)));
        }
        else if (front.Find(z => Outline(z, grid).FillContains(mouse)) is { } hit)
        {
            Selected = hit;
            var start = Layout.Of(hit);
            BeginDrag(p => MoveZone(hit, grid, start, p - mouse));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_drag is not { } drag)
            return;
        drag.Move(Mouse(e));
        InvalidateVisual();
    }

    private void MoveCorner(Zone zone, DesktopGrid grid, IReadOnlyList<GridPoint> start, int corner, Point mouse)
    {
        GridPoint[] moved = [.. start];
        moved[corner] = grid.Snap(mouse.X, mouse.Y);
        // An invalid shape is ignored, so the zone keeps its last valid one.
        if (IsOnScreen(moved[corner], grid) && Zone.IsValidShape(moved))
            zone.Corners = moved;
    }

    private void MoveZone(Zone zone, DesktopGrid grid, Layout start, Vector by)
    {
        var columns = (int)Math.Round(by.X / grid.CellWidth);
        var rows = (int)Math.Round(by.Y / grid.CellHeight);
        GridPoint[] moved = [.. start.Corners.Select(p => new GridPoint(p.Column + columns, p.Row + rows))];
        if (!moved.All(p => IsOnScreen(p, grid)) || !Zone.IsValidShape(moved))
            return;
        zone.Corners = moved;
        zone.LabelAt = start.LabelAt is { } at ? new LabelPoint(at.Column + columns, at.Row + rows) : null;
    }

    private void MoveLabel(Zone zone, DesktopGrid grid, Point anchor)
    {
        zone.LabelAt = ToGrid(anchor, grid);
        if (LabelOf(zone, grid) is { } label)
            zone.LabelAt = ToGrid(label.Spot.Anchor, grid); // Where it stuck, not where the mouse went.
    }

    private void ResizeLabel(Zone zone, DesktopGrid grid, LabelSpot from, Point mouse)
    {
        // The start of the text stays in place.
        var size = mouse - from.Start;
        var width = Math.Clamp(size * from.Along, 16 * Scale, Zone.MaxLabelSize);
        zone.LabelWidth = width / Scale;
        zone.LabelHeight = Math.Clamp(size * from.Out - from.Gap, 8 * Scale, Zone.MaxLabelSize) / Scale;
        zone.LabelAt = ToGrid(from.Start + from.Along * (width / 2), grid);
    }

    /// <summary>Corners pushed off screen by a larger icon size may stay there, but none can be dragged there.</summary>
    private bool IsOnScreen(GridPoint p, DesktopGrid grid)
    {
        var last = LastCorner(grid);
        return p.Column >= 0 && p.Row >= 0 && p.Column <= last.Column && p.Row <= last.Row;
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => EndDrag();

    protected override void OnLostMouseCapture(MouseEventArgs e) => EndDrag();

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        if (!Editing || _drag is not null || Selected is not { } zone || Grid is not { } grid)
            return;

        var mouse = Mouse(e);
        var corner = Array.FindIndex(ToPixels(zone.Corners, grid), p => IsNear(p, mouse));
        var rest = zone.Corners.Where((_, i) => i != corner).ToArray();
        if (corner < 0 || !Zone.IsValidShape(rest))
            return;

        zone.Corners = rest;
        InvalidateVisual();
        LayoutChanged?.Invoke();
    }

    /// <summary>The bottom right grid corner that is still on screen.</summary>
    public GridPoint LastCorner(DesktopGrid grid) => new(
        (int)((ActualWidth * Scale - grid.Left) / grid.CellWidth), (int)((ActualHeight * Scale - grid.Top) / grid.CellHeight));

    private void BeginDrag(Action<Point> move)
    {
        _drag = new Drag(Layout.Of(Selected!), move);
        CaptureMouse();
    }
    private void EndDrag()
    {
        if (_drag is not { } drag)
            return;

        _drag = null; // Before releasing: that raises LostMouseCapture, which comes back here.
        ReleaseMouseCapture();
        if (Selected is { } zone && (Layout.Of(zone) with { Corners = drag.Before.Corners } != drag.Before || !zone.Corners.SequenceEqual(drag.Before.Corners)))
            LayoutChanged?.Invoke();
    }

    private Point Mouse(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        return new Point(p.X * Scale, p.Y * Scale);
    }

    private bool IsNear(Point handle, Point mouse) => (handle - mouse).Length <= (HandleRadius + 3) * Scale;

    private static Point Middle(Point[] points, int edge)
    {
        var next = points[(edge + 1) % points.Length];
        return new Point((points[edge].X + next.X) / 2, (points[edge].Y + next.Y) / 2);
    }

    private static Point[] ToPixels(IReadOnlyList<GridPoint> corners, DesktopGrid grid) =>
        [.. corners.Select(c => { var (x, y) = grid.ToPixels(c); return new Point(x, y); })];

    private Geometry Outline(Zone zone, DesktopGrid grid) =>
        ZoneOutline.Build(ToPixels(zone.Corners, grid), zone.Rounded ? CornerRadius * Scale : 0);

    private static LabelPoint ToGrid(Point p, DesktopGrid grid) =>
        new((p.X - grid.Left) / grid.CellWidth, (p.Y - grid.Top) / grid.CellHeight);

    private static Color ParseColor(string color) => (Color)ColorConverter.ConvertFromString(color);
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi) => InvalidateVisual();
}
