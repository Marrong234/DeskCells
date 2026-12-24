using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace DeskCells;

/// <summary>Draws one zone in physical pixels.</summary>
internal static class ZonePainter
{
    // Icon images start 14 units from a cell's side, so an arc this size still clears them.
    private const double CornerRadius = 20;
    private const double LabelRadius = 8;

    public sealed record Label(FormattedText Text, LabelSpot Spot);

    public static Color Parse(string color) => (Color)ColorConverter.ConvertFromString(color);

    public static Color LabelBack(Zone zone) => Parse(zone.LabelColor ?? zone.Color);

    /// <summary>The label's text color: the chosen one, or black or white, whichever is easier to read.</summary>
    public static Color Ink(Zone zone)
    {
        return zone.FontColor is { } chosen ? Parse(chosen) : AutoInk(LabelBack(zone));
    }

    public static Color AutoInk(Color back) => back.R * 0.3 + back.G * 0.59 + back.B * 0.11 > 140 ? Colors.Black : Colors.White;

    /// <summary>The area of the zone, whatever the border looks like.</summary>
    public static Geometry Outline(Zone zone, Point[] points, double scale) =>
        ZoneOutline.Build(points, zone.Rounded ? CornerRadius * scale : 0);

    public static void Draw(DrawingContext dc, Zone zone, Point[] points, Point? anchor, double scale, Rect screen)
    {
        var color = Parse(zone.Color);
        var border = new SolidColorBrush(color) { Opacity = 1 - zone.BorderTransparency / 100.0 };
        var fill = new SolidColorBrush(color) { Opacity = 1 - zone.FillTransparency / 100.0 };
        var style = BorderStyle.Find(zone.Style);
        var radius = zone.Rounded ? CornerRadius * scale : 0;
        var (area, line) = Lines(style, points, radius, zone.Thickness, scale);
        // The fill reaches the middle of the border. Under a see-through border that would show as a second stripe.
        dc.DrawGeometry(fill, null, zone.BorderTransparency == 0 ? area
            : Geometry.Combine(area, line.GetWidenedPathGeometry(new Pen(border, zone.Thickness)), GeometryCombineMode.Exclude, null));
        DrawLine(dc, style, border, zone.Thickness, line, scale);

        if (LabelOf(zone, points, anchor, scale, screen) is not { } label)
            return;
        var box = label.Spot.Box;
        dc.PushTransform(new MatrixTransform(label.Spot.Transform));
        var back = zone.LabelColor is null ? border : new SolidColorBrush(LabelBack(zone));
        dc.DrawGeometry(back, null, LabelShape(label.Spot, zone.Rounded ? LabelRadius * scale : 0));
        dc.DrawText(label.Text, new Point(box.X + (box.Width - label.Text.Width) / 2, box.Y + (box.Height - label.Text.Height) / 2));
        dc.Pop();
    }

    /// <summary>Only the border, without fill and label.</summary>
    public static void DrawBorder(DrawingContext dc, BorderStyle style, SolidColorBrush brush, double thickness, Point[] points, double radius, double scale) =>
        DrawLine(dc, style, brush, thickness, Lines(style, points, radius, thickness, scale).Line, scale);

    /// <summary>What to fill, and the middle of the border.</summary>
    private static (Geometry Area, Geometry Line) Lines(BorderStyle style, Point[] points, double radius, double thickness, double scale)
    {
        points = ZoneOutline.Inset(points, style.Inset(thickness, scale));
        var area = ZoneOutline.Build(points, radius);
        if (style.Shape == LineShape.Plain)
            return (area, area);

        var path = new OutlinePath(points, radius);
        if (style.Shape == LineShape.Dashes)
            return (area, path.Dashes(3 * thickness + 4 * scale, 2 * thickness + 3 * scale));
        if (style.Shape == LineShape.Brackets)
            return (area, path.Brackets(2 * thickness + 10 * scale));
        var zigzag = path.Zigzag(BorderStyle.Amplitude(thickness, scale));
        return (zigzag, zigzag);
    }

    private static void DrawLine(DrawingContext dc, BorderStyle style, SolidColorBrush brush, double thickness, Geometry line, double scale)
    {
        if (!style.Glow)
        {
            // The limit cuts off the longer tips that a zigzag gets on the inside of a rounded corner.
            dc.DrawGeometry(null, new Pen(brush, thickness) { MiterLimit = style.Shape == LineShape.Zigzag ? 1.5 : 10 }, line);
            return;
        }

        // Stacked strokes instead of a blur effect, which would be computed for the whole screen.
        dc.PushOpacity(brush.Opacity);
        var glow = new SolidColorBrush(brush.Color) { Opacity = 0.13 };
        for (var i = BorderStyle.GlowSize; i > 0; i--)
            dc.DrawGeometry(null, new Pen(glow, thickness + 2 * i * scale) { LineJoin = PenLineJoin.Round }, line);
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(brush.Color), thickness), line);
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Colors.White) { Opacity = 0.75 }, thickness * 0.4), line);
        dc.Pop();
    }

    /// <summary>Rounds only the corners away from the line, so that the label stays joined to it.</summary>
    private static Geometry LabelShape(LabelSpot spot, double radius)
    {
        var box = spot.Box;
        radius = Math.Min(radius, Math.Min(box.Width / 2, box.Height));
        var (near, far) = spot.IsAbove ? (box.Bottom, box.Top) : (box.Top, box.Bottom);
        var inward = spot.IsAbove ? radius : -radius;
        var turn = spot.IsAbove ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        g.BeginFigure(new Point(box.Left, near), isFilled: true, isClosed: true);
        g.LineTo(new Point(box.Left, far + inward), false, false);
        g.ArcTo(new Point(box.Left + radius, far), new Size(radius, radius), 0, false, turn, false, false);
        g.LineTo(new Point(box.Right - radius, far), false, false);
        g.ArcTo(new Point(box.Right, far + inward), new Size(radius, radius), 0, false, turn, false, false);
        g.LineTo(new Point(box.Right, near), false, false);
        return geometry;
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
        // Up to the outer edge of the border, or for a zigzag to its middle, so that no holes show between the teeth.
        var style = BorderStyle.Find(zone.Style);
        double inset = style.Inset(zone.Thickness, scale), edge = style.Shape == LineShape.Zigzag ? 0 : zone.Thickness / 2.0;
        return new Label(text, ZoneOutline.PlaceLabel(points, anchor ?? ZoneOutline.DefaultAnchor(points), size, edge - inset, edge + inset,
            zone.Rounded ? CornerRadius * scale : inset - edge, screen));
    }
}
