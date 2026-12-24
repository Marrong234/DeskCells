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
        double opacity = 1 - zone.BorderTransparency / 100.0, radius = zone.Rounded ? CornerRadius * scale : 0;
        var border = new SolidColorBrush(color) { Opacity = opacity };
        var fill = new SolidColorBrush(color) { Opacity = 1 - zone.FillTransparency / 100.0 };
        var style = BorderStyle.Find(zone.Style);
        var art = new BorderArt(dc, style, color, zone.Thickness, points, radius, scale);
        // The fill reaches the middle of the border. Under a see-through border that would show as a second stripe.
        var area = style.Area(art);
        dc.DrawGeometry(fill, null, opacity == 1 || style.Line(art) is not { } line ? area
            : Geometry.Combine(area, line.GetWidenedPathGeometry(new Pen(border, zone.Thickness)), GeometryCombineMode.Exclude, null));
        dc.PushOpacity(opacity);
        style.Draw(art);
        dc.Pop();

        if (LabelOf(zone, points, anchor, scale, screen) is not { } label)
            return;
        var box = label.Spot.Box;
        dc.PushTransform(new MatrixTransform(label.Spot.Transform));
        var back = zone.LabelColor is null ? border : new SolidColorBrush(LabelBack(zone));
        dc.DrawGeometry(back, null, LabelShape(label.Spot, zone.Rounded ? LabelRadius * scale : 0));
        dc.DrawText(label.Text, new Point(box.X + (box.Width - label.Text.Width) / 2, box.Y + (box.Height - label.Text.Height) / 2));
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
        var style = BorderStyle.Find(zone.Style);
        double inset = style.Inset(zone.Thickness, scale), edge = style.LabelEdge(zone.Thickness, scale);
        return new Label(text, ZoneOutline.PlaceLabel(points, anchor ?? ZoneOutline.DefaultAnchor(points), size, edge - inset, edge + inset,
            Math.Max(style.CornerSize(zone.Thickness, scale), zone.Rounded && style.CanRound ? CornerRadius * scale : double.MinValue), screen));
    }
}
