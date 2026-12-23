using System.Windows;
using System.Windows.Media;

namespace DesktopZones;

/// <summary>Draws one hardcoded closed shape whose corners sit on the icon grid.</summary>
internal sealed class ZoneVisual : FrameworkElement
{
    private static readonly GridPoint[] Corners = [new(6, 2), new(11, 2), new(11, 5), new(9, 5), new(9, 4), new(6, 4)];

    private const double Thickness = 4;

    private DesktopGrid? _grid;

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

    protected override void OnRender(DrawingContext dc)
    {
        if (Grid is not { } grid)
            return;

        var points = Array.ConvertAll(Corners, c => { var (x, y) = grid.ToPixels(c); return new Point(x, y); });
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(points[0], isFilled: true, isClosed: true);
            g.PolyLineTo(points[1..], isStroked: true, isSmoothJoin: false);
        }

        // The grid is in physical pixels; undo WPF's scaling. Assumes the window starts at (0,0).
        var dpi = VisualTreeHelper.GetDpi(this);
        dc.PushTransform(new ScaleTransform(1 / dpi.DpiScaleX, 1 / dpi.DpiScaleY));
        dc.DrawGeometry(
            new SolidColorBrush(Color.FromArgb(0x20, 0x00, 0xC8, 0xFF)),
            new Pen(new SolidColorBrush(Color.FromRgb(0x00, 0xC8, 0xFF)), Thickness),
            geometry);
        dc.Pop();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi) => InvalidateVisual();
}
