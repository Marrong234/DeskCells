using System.Windows;
using System.Windows.Media;

namespace DesktopZones;

/// <summary>The selected zone, shrunk to fit, on a made-up desktop.</summary>
internal sealed class ZonePreview : FrameworkElement
{
    private static readonly Geometry[] Hills =
    [
        Geometry.Parse("M0 94 Q65 36 170 102 T400 66 V180H0Z"),
        Geometry.Parse("M0 134 C130 200 225 26 400 116 V180H0Z"),
        Geometry.Parse("M0 146 Q120 105 220 145 T400 130 V180H0Z"),
    ];

    public Zone? Zone { get; set; }
    public SettingsTheme? Theme { get; set; }

    protected override void OnRender(DrawingContext dc)
    {
        if (Theme is not { } theme)
            return;

        var all = new Rect(RenderSize);
        dc.PushClip(new RectangleGeometry(all, theme.CardRadius, theme.CardRadius));
        var colors = theme.Scene.Select(ZonePainter.Parse).ToArray();
        dc.DrawRectangle(new LinearGradientBrush(colors[0], colors[1], 90), null, all);
        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xFF, 0xF4, 0xCD)), null, new Point(all.Width * 0.7 + 28.5, all.Height * 0.13 + 28.5), 28.5, 28.5);
        dc.PushTransform(new ScaleTransform(all.Width / 400, all.Height / 180));
        for (var i = 0; i < Hills.Length; i++)
            dc.DrawGeometry(new SolidColorBrush(colors[i + 2]), null, Hills[i]);
        dc.Pop();

        if (Zone is { } zone)
            DrawZone(dc, zone);
        dc.Pop();
    }

    private void DrawZone(DrawingContext dc, Zone zone)
    {
        // Border thickness is in physical pixels, so work in those, as on the desktop.
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double width = ActualWidth * scale, height = ActualHeight * scale, margin = 34 * scale;
        int left = zone.Corners.Min(c => c.Column), right = zone.Corners.Max(c => c.Column);
        int top = zone.Corners.Min(c => c.Row), bottom = zone.Corners.Max(c => c.Row);

        const double aspect = 0.76; // Of an icon cell.
        var cellWidth = Math.Min(76 * scale, Math.Min((width - 2 * margin) / (right - left), (height - 2 * margin) / (bottom - top) * aspect));
        var cellHeight = cellWidth / aspect;
        Point At(double column, double row) => new(
            Math.Round(width / 2 + (column - (left + right) / 2.0) * cellWidth), Math.Round(height / 2 + (row - (top + bottom) / 2.0) * cellHeight));

        Point[] points = [.. zone.Corners.Select(c => At(c.Column, c.Row))];
        Point? anchor = zone.LabelAt is { } at ? At(at.Column, at.Row) : null;

        dc.PushTransform(new ScaleTransform(1 / scale, 1 / scale));
        var outline = ZonePainter.Outline(zone, points, scale);
        if (cellWidth >= 8 * scale)
        {
            for (var row = top; row < bottom; row++)
            {
                for (var column = left; column < right; column++)
                {
                    var middle = At(column + 0.5, row + 0.5);
                    if (outline.FillContains(middle))
                        DrawIcon(dc, middle, Math.Min(25 * scale, cellWidth * 0.5), column + row);
                }
            }
        }

        ZonePainter.Draw(dc, zone, points, anchor, scale, new Rect(0, 0, width, height));
        dc.Pop();
    }

    private static void DrawIcon(DrawingContext dc, Point middle, double size, int index)
    {
        string[] colors = ["#FFCA50", "#F7FAFF", "#59DDCB"];
        var kind = Math.Abs(index) % colors.Length;
        var u = size / 25;
        var body = new Rect(middle.X - 12.5 * u, middle.Y - 11.5 * u, 25 * u, 23 * u);
        var brush = new SolidColorBrush(ZonePainter.Parse(colors[kind]));
        dc.DrawRoundedRectangle(brush, null, body, 5 * u, 5 * u);
        if (kind == 0) // A folder has a tab, the others a line of text.
            dc.DrawRoundedRectangle(brush, null, new Rect(body.X, body.Y - 3 * u, 12 * u, 6 * u), 2 * u, 2 * u);
        else
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0x55, 0x78, 0xBE)), null, new Rect(body.X + 5 * u, body.Y + 6 * u, 15 * u, 4 * u), 2 * u, 2 * u);
    }
}
