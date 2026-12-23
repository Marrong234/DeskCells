using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace DesktopZones;

/// <summary>Draws the zones and, in edit mode, lets the mouse reshape the selected one.</summary>
internal sealed class ZoneVisual(List<Zone> zones) : FrameworkElement
{
    private const double HandleRadius = 7;

    private DesktopGrid? _grid;
    private Zone? _selected;
    private bool _editing;
    private Drag? _drag;

    /// <summary>One mouse drag. Corner is the index being moved, or null to move the whole zone.</summary>
    private sealed record Drag(IReadOnlyList<GridPoint> Before, IReadOnlyList<GridPoint> Start, int? Corner, Point From);

    /// <summary>The user finished changing a shape.</summary>
    public event Action? ShapeChanged;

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
                DrawHandles(dc, ToPixels(selected.Corners, grid));
        }

        dc.Pop();
    }

    private void DrawZone(DrawingContext dc, Zone zone, DesktopGrid grid)
    {
        var points = ToPixels(zone.Corners, grid);
        var color = (Color)ColorConverter.ConvertFromString(zone.Color);
        var fill = new SolidColorBrush(color) { Opacity = 0.125 };
        dc.DrawGeometry(fill, new Pen(new SolidColorBrush(color), zone.Thickness), Outline(points));

        if (string.IsNullOrWhiteSpace(zone.Name))
            return;

        // Name tab on the topmost, then leftmost corner: above the border, or below it at the screen edge.
        var text = new FormattedText(zone.Name, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 11 * Scale, color.R * 0.3 + color.G * 0.59 + color.B * 0.11 > 140 ? Brushes.Black : Brushes.White, 1)
        {
            MaxTextWidth = 200 * Scale, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis,
        };
        var corner = points.MinBy(p => (p.Y, p.X));
        var half = zone.Thickness / 2.0;
        var y = corner.Y - half - text.Height;
        var origin = new Point(corner.X - half, y >= 0 ? y : corner.Y + half);
        dc.DrawRectangle(new SolidColorBrush(color), null, new Rect(origin, new Size(text.Width + 8 * Scale, text.Height)));
        dc.DrawText(text, new Point(origin.X + 4 * Scale, origin.Y));
    }

    private void DrawHandles(DrawingContext dc, Point[] points)
    {
        var pen = new Pen(Brushes.Black, Scale);
        for (var i = 0; i < points.Length; i++)
        {
            dc.DrawEllipse(Brushes.LightGray, pen, Middle(points, i), 4 * Scale, 4 * Scale);
            dc.DrawEllipse(Brushes.White, pen, points[i], HandleRadius * Scale, HandleRadius * Scale);
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!Editing || Grid is not { } grid)
            return;

        var mouse = Mouse(e);
        if (Selected is { } zone)
        {
            var points = ToPixels(zone.Corners, grid);
            var corner = Array.FindIndex(points, p => IsNear(p, mouse));
            if (corner >= 0)
            {
                BeginDrag(zone.Corners, corner, mouse);
                return;
            }

            var edge = Enumerable.Range(0, points.Length).FirstOrDefault(i => IsNear(Middle(points, i), mouse), -1);
            if (edge >= 0)
            {
                // The new corner becomes part of the zone once it is dragged to a valid place.
                var withNew = zone.Corners.ToList();
                withNew.Insert(edge + 1, grid.Snap(mouse.X, mouse.Y));
                BeginDrag(withNew, edge + 1, mouse);
                return;
            }
        }

        // Prefer the selected zone when zones overlap, then the one drawn on top.
        var hit = zones.AsEnumerable().Reverse().OrderByDescending(z => z == Selected)
            .FirstOrDefault(z => Outline(ToPixels(z.Corners, grid)).FillContains(mouse));
        if (hit is not null)
        {
            Selected = hit;
            BeginDrag(hit.Corners, null, mouse);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_drag is not { } drag || Selected is not { } zone || Grid is not { } grid)
            return;

        var mouse = Mouse(e);
        GridPoint[] moved;
        if (drag.Corner is { } corner)
        {
            moved = [.. drag.Start];
            moved[corner] = grid.Snap(mouse.X, mouse.Y);
        }
        else
        {
            var columns = (int)Math.Round((mouse.X - drag.From.X) / grid.CellWidth);
            var rows = (int)Math.Round((mouse.Y - drag.From.Y) / grid.CellHeight);
            moved = [.. drag.Start.Select(p => new GridPoint(p.Column + columns, p.Row + rows))];
        }

        // Corners pushed off screen by a larger icon size may stay there, but none can be dragged there.
        var last = LastCorner(grid);
        bool OnScreen(GridPoint p) => p.Column >= 0 && p.Row >= 0 && p.Column <= last.Column && p.Row <= last.Row;
        var movedOnScreen = drag.Corner is { } i ? OnScreen(moved[i]) : moved.All(OnScreen);

        // An invalid shape is ignored, so the zone keeps its last valid one.
        if (movedOnScreen && Zone.IsValidShape(moved) && !moved.SequenceEqual(zone.Corners))
        {
            zone.Corners = moved;
            InvalidateVisual();
        }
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
        ShapeChanged?.Invoke();
    }

    /// <summary>The bottom right grid corner that is still on screen.</summary>
    public GridPoint LastCorner(DesktopGrid grid) => new(
        (int)((ActualWidth * Scale - grid.Left) / grid.CellWidth), (int)((ActualHeight * Scale - grid.Top) / grid.CellHeight));

    private void BeginDrag(IReadOnlyList<GridPoint> start, int? corner, Point from)
    {
        _drag = new Drag(Selected!.Corners, start, corner, from);
        CaptureMouse();
    }

    private void EndDrag()
    {
        if (_drag is not { } drag)
            return;

        _drag = null; // Before releasing: that raises LostMouseCapture, which comes back here.
        ReleaseMouseCapture();
        if (Selected is { } zone && !zone.Corners.SequenceEqual(drag.Before))
            ShapeChanged?.Invoke();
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

    private static StreamGeometry Outline(Point[] points)
    {
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        g.BeginFigure(points[0], isFilled: true, isClosed: true);
        g.PolyLineTo(points[1..], isStroked: true, isSmoothJoin: false);
        return geometry;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi) => InvalidateVisual();
}
