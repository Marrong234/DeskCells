using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace DesktopZones;

/// <summary>Draws one zone in physical pixels. Shared by the desktop and the preview in the settings.</summary>
internal static class ZonePainter
{
    // Icon images start 14 units from a cell's side, so an arc this size still clears them.
    private const double CornerRadius = 20;

    public sealed record Label(FormattedText Text, LabelSpot Spot);

    public static Color Parse(string color) => (Color)ColorConverter.ConvertFromString(color);

    /// <summary>The label color: the chosen one, or black or white, whichever is easier to read on the zone's color.</summary>
    public static Color Ink(Zone zone)
    {
        var back = Parse(zone.Color);
        return zone.FontColor is { } chosen ? Parse(chosen)
            : back.R * 0.3 + back.G * 0.59 + back.B * 0.11 > 140 ? Colors.Black : Colors.White;
    }

    public static Geometry Outline(Zone zone, Point[] points, double scale) =>
        ZoneOutline.Build(points, zone.Rounded ? CornerRadius * scale : 0);

    public static void Draw(DrawingContext dc, Zone zone, Point[] points, Point? anchor, double scale, Rect screen)
    {
        var color = Parse(zone.Color);
        var border = new SolidColorBrush(color) { Opacity = 1 - zone.BorderTransparency / 100.0 };
        var fill = new SolidColorBrush(color) { Opacity = 1 - zone.FillTransparency / 100.0 };
        var pen = new Pen(border, zone.Thickness);
        var outline = Outline(zone, points, scale);
        // The fill reaches the middle of the border. Under a see-through border that would show as a second stripe.
        dc.DrawGeometry(fill, null, zone.BorderTransparency == 0 ? outline
            : Geometry.Combine(outline, outline.GetWidenedPathGeometry(pen), GeometryCombineMode.Exclude, null));
        dc.DrawGeometry(null, pen, outline);

        if (LabelOf(zone, points, anchor, scale, screen) is not { } label)
            return;
        var box = label.Spot.Box;
        dc.PushTransform(new MatrixTransform(label.Spot.Transform));
        dc.DrawRectangle(border, null, box);
        dc.DrawText(label.Text, new Point(box.X + (box.Width - label.Text.Width) / 2, box.Y + (box.Height - label.Text.Height) / 2));
        dc.Pop();
    }

    /// <summary>Null when the zone has no name. The anchor is where the user put the label, if anywhere.</summary>
    public static Label? LabelOf(Zone zone, Point[] points, Point? anchor, double scale, Rect screen)
    {
        if (string.IsNullOrWhiteSpace(zone.Name))
            return null;

        var padding = 8 * scale;
        var text = new FormattedText(zone.Name, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(zone.FontFamily), zone.FontSize * scale, new SolidColorBrush(Ink(zone)), 1)
        {
            MaxTextWidth = Math.Max(1, zone.LabelWidth * scale - padding ?? zone.FontSize * 18 * scale),
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };
        var size = new Size(Math.Ceiling(zone.LabelWidth * scale ?? text.Width + padding),
            Math.Ceiling(Math.Max(text.Height, zone.LabelHeight * scale ?? 0)));
        var gap = zone.Thickness / 2.0;
        return new Label(text, ZoneOutline.PlaceLabel(points, anchor ?? ZoneOutline.DefaultAnchor(points), size, gap,
            zone.Rounded ? CornerRadius * scale : -gap, screen));
    }
}
