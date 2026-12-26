using System.Windows;
using System.Windows.Media;

namespace DeskCells;

/// <summary>Everything a <see cref="BorderStyle"/> needs to draw one border, and the tools for it. In physical pixels.</summary>
internal sealed class BorderArt
{
    /// <summary>A straight side, clockwise around the zone. Out points away from it.</summary>
    public readonly record struct Side(Point From, Point To, Vector Along, Vector Out, double Length)
    {
        public bool IsTop => Out.Y < -0.7;
        public bool IsBottom => Out.Y > 0.7;

        /// <summary>A place on the side, moved outwards; negative moves inwards.</summary>
        public Point At(double distance, double outwards = 0) => From + Along * distance + Out * outwards;
    }

    /// <summary>Back and Ahead point along the two sides that meet here.</summary>
    public readonly record struct Corner(Point Point, Vector Back, Vector Ahead, double Room, bool IsConvex, bool IsDecorated);

    private readonly Point[] _grid;

    public BorderArt(DrawingContext dc, BorderStyle style, Color color, double thickness, Point[] points, double radius, double scale)
    {
        (Dc, Style, Color, Thickness, Scale, Radius) = (dc, style, color, thickness, scale, style.CanRound ? radius : 0);
        _grid = ZoneOutline.IsClockwise(points) ? points : [.. points.Reverse()];
        Points = ZoneOutline.Inset(_grid, style.Inset(thickness, scale));
        Area = ZoneOutline.Build(Points, Radius);
        Path = new OutlinePath(Points, Radius);

        var n = Points.Length;
        Sides = [.. Points.Select((p, i) =>
        {
            var line = Points[(i + 1) % n] - p;
            var length = Math.Max(line.Length, 1e-6);
            line /= length;
            return new Side(p, Points[(i + 1) % n], line, new Vector(line.Y, -line.X), length);
        })];
        Corners = [.. Points.Select((p, i) =>
        {
            Side before = Sides[(i + n - 1) % n], after = Sides[i];
            var convex = Vector.CrossProduct(before.Along, after.Along) > 0;
            var outwards = before.Out + after.Out;
            // Ornaments sit at the top left and the bottom right.
            return new Corner(p, -before.Along, after.Along, Math.Min(before.Length, after.Length), convex, convex && outwards.X * outwards.Y > 1e-6);
        })];
    }

    public DrawingContext Dc { get; }
    public BorderStyle Style { get; }
    public Color Color { get; }
    public double Thickness { get; }
    public double Scale { get; }

    /// <summary>Of the corners; 0 for square ones.</summary>
    public double Radius { get; }

    /// <summary>The corners of the border's middle line, clockwise.</summary>
    public Point[] Points { get; }
    public Geometry Area { get; }
    public OutlinePath Path { get; }
    public IReadOnlyList<Side> Sides { get; }
    public IReadOnlyList<Corner> Corners { get; }

    /// <summary>The same outline at another distance from the grid lines.</summary>
    public Point[] PointsAt(double inset) => ZoneOutline.Inset(_grid, inset);

    /// <summary>A line inside the border's middle line, the same distance away everywhere, also around the corners.</summary>
    public Geometry Outline(double step) =>
        ZoneOutline.Build(PointsAt(Style.Inset(Thickness, Scale) + step), Math.Max(0, Radius - step), Radius == 0 ? 0 : Radius + step);

    public void Stroke(Geometry line, Color color, double width, double opacity = 1, bool round = false)
    {
        var cap = round ? PenLineCap.Round : PenLineCap.Flat;
        Dc.DrawGeometry(null, new Pen(Brush(color, opacity), width)
        {
            StartLineCap = cap,
            EndLineCap = cap,
            LineJoin = round ? PenLineJoin.Round : PenLineJoin.Miter,
            MiterLimit = 3, // Sharp corners would stick out far.
        }, line);
    }

    public void Fill(Geometry shape, Color color, double opacity = 1) => Dc.DrawGeometry(Brush(color, opacity), null, shape);

    /// <summary>Draws a small shape, given around (0,0), somewhere else, turned and resized.</summary>
    public void Stamp(Point at, double angle, double size, Action draw)
    {
        var matrix = Matrix.Identity;
        matrix.Scale(size, size);
        matrix.Rotate(angle);
        matrix.Translate(at.X, at.Y);
        Dc.PushTransform(new MatrixTransform(matrix));
        draw();
        Dc.Pop();
    }

    public static Geometry Lines(bool close, params Point[] points)
    {
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        g.BeginFigure(points[0], isFilled: close, isClosed: close);
        g.PolyLineTo(points[1..], isStroked: true, isSmoothJoin: false);
        return geometry;
    }

    public static SolidColorBrush Brush(Color color, double opacity = 1) => new(color) { Opacity = opacity };

    public static Color Mix(Color a, Color b, double share)
    {
        byte One(byte x, byte y) => (byte)Math.Round(x + (y - x) * share);
        return Color.FromRgb(One(a.R, b.R), One(a.G, b.G), One(a.B, b.B));
    }

    /// <summary>A vivid color from the other side of the color wheel.</summary>
    public static Color Opposite(Color color) => FromHue((Hue(color) ?? 180) + 155, 0.82, 1); // Gray gives a pink.

    /// <summary>In degrees, from -60 to 300. Null for a gray, which has none.</summary>
    public static double? Hue(Color color)
    {
        double max = Math.Max(color.R, Math.Max(color.G, color.B)), min = Math.Min(color.R, Math.Min(color.G, color.B)), range = max - min;
        return range == 0 ? null
            : max == color.R ? 60 * ((color.G - color.B) / range)
            : max == color.G ? 60 * ((color.B - color.R) / range) + 120
            : 60 * ((color.R - color.G) / range) + 240;
    }

    /// <summary>Saturation and brightness go from 0 to 1.</summary>
    public static Color FromHue(double hue, double saturation, double brightness)
    {
        hue = (hue + 360) % 360;
        byte Channel(double n)
        {
            var k = (n + hue / 60) % 6;
            return (byte)Math.Round(255 * brightness * (1 - saturation * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1))));
        }

        return Color.FromRgb(Channel(5), Channel(3), Channel(1));
    }
}
