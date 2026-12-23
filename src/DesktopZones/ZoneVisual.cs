using System.Windows;
using System.Windows.Media;

namespace DesktopZones;

/// <summary>Draws one hardcoded closed shape. Coordinates are physical pixels.</summary>
internal sealed class ZoneVisual : FrameworkElement
{
    private static readonly Point[] Corners =
        [new(456, 200), new(836, 200), new(836, 500), new(684, 500), new(684, 400), new(456, 400)];

    private const double Thickness = 4;

    protected override void OnRender(DrawingContext dc)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(Corners[0], isFilled: true, isClosed: true);
            g.PolyLineTo(Corners[1..], isStroked: true, isSmoothJoin: false);
        }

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
