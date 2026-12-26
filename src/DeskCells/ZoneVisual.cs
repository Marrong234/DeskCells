using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace DeskCells;

/// <summary>Draws the zones and, in edit mode, lets the mouse reshape the selected one.</summary>
internal sealed class ZoneVisual(List<Zone> zones) : FrameworkElement
{
    private const double HandleRadius = 7;
    private const double MinDrawing = 10;

    private DesktopGrid? _grid;
    private Zone? _selected;
    private bool _editing;
    private Drag? _drag;
    private Zone? _draft; // The zone being drawn. It has no shape until the mouse is dragged.
    private Point? _drawnFrom;
    private int? _corner; // The one the arrow keys move; null is the whole zone.

    /// <summary>What dragging can change about a zone.</summary>
    private sealed record Layout(IReadOnlyList<GridPoint> Corners, LabelPoint? LabelAt, double? LabelWidth, double? LabelHeight)
    {
        public static Layout Of(Zone z) => new(z.Corners, z.LabelAt, z.LabelWidth, z.LabelHeight);
    }

    /// <summary>One mouse drag. Move gets the mouse position and changes the selected zone.</summary>
    private sealed record Drag(Layout Before, Action<Point> Move);

    /// <summary>The user finished changing the shape or the label. Changes with the same key belong together.</summary>
    public event Action<string?>? LayoutChanged;

    /// <summary>The user double-clicked a name label.</summary>
    public event Action? NameEditRequested;
    public event Action? SelectionChanged;

    /// <summary>The user drew the zone given to <see cref="StartDrawing"/>. It is not in the list yet.</summary>
    public event Action<Zone>? Drawn;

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
            _corner = null;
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
            StopDrawing();
            _editing = value;
            _corner = null;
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
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0x50, 0, 0, 0)), null, Screen);

        if (Grid is { } grid)
        {
            foreach (var zone in zones)
                ZonePainter.Draw(dc, zone, ToPixels(zone.Corners, grid), AnchorOf(zone, grid), Scale, Screen);
            if (_draft is not null)
                DrawDraft(dc, _draft, grid);
            else if (Editing && Selected is { } selected)
                DrawHandles(dc, ToPixels(selected.Corners, grid), LabelOf(selected, grid));
        }
        dc.Pop();
    }

    private Rect Screen => new(0, 0, ActualWidth * Scale, ActualHeight * Scale);

    private ZonePainter.Label? LabelOf(Zone zone, DesktopGrid grid) =>
        ZonePainter.LabelOf(zone, ToPixels(zone.Corners, grid), AnchorOf(zone, grid), Scale, Screen);

    private static Point? AnchorOf(Zone zone, DesktopGrid grid) => zone.LabelAt is { } at
        ? new Point(grid.Left + at.Column * grid.CellWidth, grid.Top + at.Row * grid.CellHeight) : null;

    /// <summary>The new zone as it will be, or what to do as long as there is nothing of it.</summary>
    private void DrawDraft(DrawingContext dc, Zone draft, DesktopGrid grid)
    {
        if (draft.Corners.Count > 0)
        {
            ZonePainter.Draw(dc, draft, ToPixels(draft.Corners, grid), null, Scale, Screen);
            return;
        }

        var text = new FormattedText(Texts.Get("DrawOnDesktop"), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI, Malgun Gothic"), 20 * Scale, Brushes.White, 1);
        var box = new Rect((Screen.Width - text.Width) / 2 - 24 * Scale, 0.12 * Screen.Height, text.Width + 48 * Scale, text.Height + 24 * Scale);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0xD0, 0x10, 0x17, 0x20)), null, box, 12 * Scale, 12 * Scale);
        dc.DrawText(text, new Point(box.X + 24 * Scale, box.Y + 12 * Scale));
    }

    private void DrawHandles(DrawingContext dc, Point[] points, ZonePainter.Label? label)
    {
        var pen = new Pen(Brushes.Black, Scale);
        for (var i = 0; i < points.Length; i++)
        {
            dc.DrawEllipse(Brushes.LightGray, pen, Middle(points, i), 4 * Scale, 4 * Scale);
            var radius = (i == _corner ? HandleRadius + 3 : HandleRadius) * Scale;
            dc.DrawEllipse(i == _corner ? Brushes.Gold : Brushes.White, pen, points[i], radius, radius);
        }

        if (label is not null)
            dc.DrawRectangle(Brushes.White, pen, new Rect(label.Spot.Handle - new Vector(4, 4) * Scale, new Size(8 * Scale, 8 * Scale)));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!Editing || Grid is not { } grid)
            return;

        _corner = null;
        InvalidateVisual();
        var mouse = Mouse(e);
        if (_draft is not null)
        {
            _drawnFrom = mouse;
            CaptureMouse();
            return;
        }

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
        else if (front.Find(z => ZonePainter.Outline(z, ToPixels(z.Corners, grid), Scale).FillContains(mouse)) is { } hit)
        {
            Selected = hit;
            var start = Layout.Of(hit);
            BeginDrag(p => MoveZone(hit, grid, start, p - mouse));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_draft is not null && _drawnFrom is { } from && Grid is { } grid)
        {
            // A click, even with a shaky hand, is no zone. Going back to where the drag began takes it back.
            var to = Mouse(e);
            _draft.Corners = (to - from).Length < MinDrawing * Scale ? [] : grid.Rectangle(from.X, from.Y, to.X, to.Y, LastCorner(grid));
            InvalidateVisual();
            return;
        }

        if (_drag is not { } drag)
            return;
        drag.Move(Mouse(e));
        InvalidateVisual();
    }

    private void MoveCorner(Zone zone, DesktopGrid grid, IReadOnlyList<GridPoint> start, int corner, Point mouse) =>
        MoveCorner(zone, grid, start, corner, grid.Snap(mouse.X, mouse.Y));

    private void MoveCorner(Zone zone, DesktopGrid grid, IReadOnlyList<GridPoint> start, int corner, GridPoint to)
    {
        GridPoint[] moved = [.. start];
        moved[corner] = to;
        // An invalid shape is ignored, so the zone keeps its last valid one.
        if (IsOnScreen(moved[corner], grid) && Zone.IsValidShape(moved))
            zone.Corners = moved;
    }

    private void MoveZone(Zone zone, DesktopGrid grid, Layout start, Vector by) =>
        MoveZone(zone, grid, start, (int)Math.Round(by.X / grid.CellWidth), (int)Math.Round(by.Y / grid.CellHeight));

    private void MoveZone(Zone zone, DesktopGrid grid, Layout start, int columns, int rows)
    {
        var moved = new Zone { Corners = start.Corners, LabelAt = start.LabelAt };
        moved.Move(columns, rows);
        if (moved.Corners.All(p => IsOnScreen(p, grid)) && Zone.IsValidShape(moved.Corners))
            (zone.Corners, zone.LabelAt) = (moved.Corners, moved.LabelAt);
    }

    // Drawing a new zone

    /// <summary>The next drag draws the outline of this zone, wherever it begins. Only in edit mode.</summary>
    public void StartDrawing(Zone draft)
    {
        EndDrag();
        (_draft, _corner) = (draft, null);
        Cursor = Cursors.Cross;
        InvalidateVisual();
    }

    public void StopDrawing()
    {
        if (_draft is null)
            return;
        (_draft, _drawnFrom) = (null, null); // Before releasing, as in EndDrag.
        ReleaseMouseCapture();
        Cursor = null;
        InvalidateVisual();
    }

    private void EndDrawing()
    {
        if (_draft is not { } draft || _drawnFrom is null)
            return;
        _drawnFrom = null;
        ReleaseMouseCapture();
        if (draft.Corners.Count == 0)
            return; // Only a click: keep waiting.
        StopDrawing();
        Drawn?.Invoke(draft);
    }

    /// <summary>Something took the mouse away in the middle of a drag, so start over.</summary>
    private void ForgetDrawing()
    {
        if (_draft is null || _drawnFrom is null)
            return;
        _drawnFrom = null;
        _draft.Corners = [];
        InvalidateVisual();
    }

    // Editing with the keyboard

    /// <summary>Goes from the whole zone through its corners and back.</summary>
    public void PickNextCorner()
    {
        if (_draft is not null || Selected is not { } zone)
            return;
        _corner = _corner is not { } corner ? 0 : corner + 1 < zone.Corners.Count ? corner + 1 : null;
        InvalidateVisual();
    }

    /// <summary>Moves the picked corner, or else the zone, by grid cells.</summary>
    public void MovePicked(int columns, int rows) => ChangeByKey("arrows", (zone, grid) =>
    {
        if (_corner is { } corner)
            MoveCorner(zone, grid, zone.Corners, corner, new GridPoint(zone.Corners[corner].Column + columns, zone.Corners[corner].Row + rows));
        else
            MoveZone(zone, grid, Layout.Of(zone), columns, rows);
    });

    /// <summary>Adds a corner halfway to the next one and picks it. An edge of one cell has no room for it.</summary>
    public void AddCorner() => ChangeByKey(null, (zone, _) =>
    {
        if (_corner is not { } corner)
            return;
        GridPoint a = zone.Corners[corner], b = zone.Corners[(corner + 1) % zone.Corners.Count];
        var more = zone.Corners.ToList();
        more.Insert(corner + 1, new GridPoint((a.Column + b.Column) / 2, (a.Row + b.Row) / 2));
        if (Zone.IsValidShape(more))
            (zone.Corners, _corner) = (more, corner + 1);
    });

    public void RemoveCorner() => ChangeByKey(null, (zone, _) =>
    {
        if (_corner is not { } corner)
            return;
        GridPoint[] rest = [.. zone.Corners.Where((_, i) => i != corner)];
        if (Zone.IsValidShape(rest))
            (zone.Corners, _corner) = (rest, null);
    });

    private void ChangeByKey(string? key, Action<Zone, DesktopGrid> change)
    {
        if (!Editing || _draft is not null || _drag is not null || Selected is not { } zone || Grid is not { } grid)
            return;
        var before = zone.Corners;
        change(zone, grid);
        InvalidateVisual();
        if (zone.Corners != before)
            LayoutChanged?.Invoke(key);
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
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        EndDrawing();
        EndDrag();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        ForgetDrawing();
        EndDrag();
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        if (!Editing || _draft is not null || _drag is not null || Selected is not { } zone || Grid is not { } grid)
            return;

        var mouse = Mouse(e);
        var corner = Array.FindIndex(ToPixels(zone.Corners, grid), p => IsNear(p, mouse));
        var rest = zone.Corners.Where((_, i) => i != corner).ToArray();
        if (corner < 0 || !Zone.IsValidShape(rest))
            return;

        zone.Corners = rest;
        _corner = null;
        InvalidateVisual();
        LayoutChanged?.Invoke(null);
    }

    /// <summary>The bottom right grid corner that is still on screen.</summary>
    public GridPoint LastCorner(DesktopGrid grid) => new(
        (int)((ActualWidth * Scale - grid.Left) / grid.CellWidth), (int)((ActualHeight * Scale - grid.Top) / grid.CellHeight));

    private void BeginDrag(Action<Point> move)
    {
        _drag = new Drag(Layout.Of(Selected!), move);
        CaptureMouse();
    }

    public void EndDrag()
    {
        if (_drag is not { } drag)
            return;

        _drag = null; // Before releasing: that raises LostMouseCapture, which comes back here.
        ReleaseMouseCapture();
        if (Selected is { } zone && (Layout.Of(zone) with { Corners = drag.Before.Corners } != drag.Before || !zone.Corners.SequenceEqual(drag.Before.Corners)))
            LayoutChanged?.Invoke(null);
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

    private static LabelPoint ToGrid(Point p, DesktopGrid grid) =>
        new((p.X - grid.Left) / grid.CellWidth, (p.Y - grid.Top) / grid.CellHeight);

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi) => InvalidateVisual();
}
