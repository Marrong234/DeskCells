using System.Windows;
using System.Windows.Media;

namespace DeskCells;

/// <summary>A twig in the border color with ornaments in colors of their own.</summary>
internal abstract class SeasonStyle(string name) : BorderStyle(name)
{
    /// <summary>Ornaments grow with the border, but less than it does.</summary>
    protected static double Size(double thickness, double scale) => scale * (0.75 + thickness / 16);

    protected static double Twig(double thickness, double scale) => Math.Max(1, thickness * 0.4);

    public override double Inset(double thickness, double scale) => 6 * Size(thickness, scale);
    public override double LabelEdge(double thickness, double scale) => Twig(thickness, scale) / 2;

    public sealed override void Draw(BorderArt art)
    {
        art.Stroke(art.Area, art.Color, Twig(art.Thickness, art.Scale));
        // The same seed every time: nothing may jump around while a zone is dragged.
        Decorate(art, Size(art.Thickness, art.Scale), new Random(4));
    }

    protected abstract void Decorate(BorderArt art, double size, Random random);

    /// <summary>Calls draw about every so many units between the corners, with the place and the direction in degrees.</summary>
    protected static void Along(BorderArt art, double size, double every, double cornerSpace, Action<Point, double> draw)
    {
        foreach (var side in art.Sides)
        {
            var start = Math.Max(cornerSpace * size, art.Radius); // Ornaments would float beside a round corner.
            var room = side.Length - 2 * start;
            var count = (int)Math.Round(room / (every * size));
            for (var i = 0; i < count; i++)
                draw(side.At(start + room * (i + 0.5) / count), Angle(side.Along));
        }
    }

    /// <summary>A large ornament in the decorated corners, and smaller ones beside it.</summary>
    protected static void InCorners(BorderArt art, double size, Action<Point> large, Action<Point, bool> small)
    {
        var places = art.PointsAt(9.5 * size); // So that a large ornament stays inside the zone.
        for (var i = 0; i < art.Corners.Count; i++)
        {
            var corner = art.Corners[i];
            if (!corner.IsDecorated)
                continue;
            small(corner.Point + corner.Ahead * (17 * size), true);
            small(corner.Point + corner.Back * (17 * size), false);
            large(places[i]);
        }
    }

    protected static double Angle(Vector v) => Math.Atan2(v.Y, v.X) * 180 / Math.PI;

    protected static Color Hex(string color) => ZonePainter.Parse(color);

    protected static Geometry Shape(string path)
    {
        var geometry = Geometry.Parse(path);
        geometry.Freeze();
        return geometry;
    }
}

internal sealed class SpringStyle() : SeasonStyle("Spring")
{
    private static readonly Color Pink = Hex("#FFC4DA"), Pale = Hex("#FFE3EC"), Heart = Hex("#E0537F"), Green = Hex("#A9DB8F");

    protected override void Decorate(BorderArt art, double size, Random random)
    {
        Along(art, size, every: 36, cornerSpace: 24, (at, angle) =>
        {
            if (random.NextDouble() < 0.65)
                Blossom(art, at, random.Next(72), 4.2 * size, Pale);
            else
                art.Stamp(at, angle + 35, size, () => art.Fill(SummerStyle.Leaf, Green));
        });
        InCorners(art, size, at => Blossom(art, at, random.Next(72), 7.8 * size, Pink), (at, _) => Blossom(art, at, random.Next(72), 4.6 * size, Pale));
    }

    private static void Blossom(BorderArt art, Point at, double angle, double radius, Color color)
    {
        for (var i = 0; i < 5; i++)
            art.Stamp(at, angle + 72 * i, radius, () => art.Dc.DrawEllipse(BorderArt.Brush(color), null, new Point(0, -0.62), 0.4, 0.58));
        art.Stamp(at, 0, radius, () => art.Dc.DrawEllipse(BorderArt.Brush(Heart), null, new Point(), 0.24, 0.24));
    }
}

internal sealed class SummerStyle() : SeasonStyle("Summer")
{
    public static readonly Geometry Leaf = Shape("M0,0 Q3.8,-3.6 8.5,0 Q3.8,3.6 0,0Z");
    private static readonly Color[] Greens = [Hex("#B6EC73"), Hex("#5CCB6B"), Hex("#5CCB6B")];

    protected override void Decorate(BorderArt art, double size, Random random)
    {
        var count = 0;
        Along(art, size, every: 9.5, cornerSpace: 7, (at, angle) =>
        {
            var left = count % 2 == 0;
            var green = Greens[count++ % 3];
            art.Stamp(at, angle + (left ? -42 : 42), size, () => art.Fill(Leaf, green));
        });
    }
}

internal sealed class AutumnStyle() : SeasonStyle("Autumn")
{
    private static readonly Geometry Maple = Shape(
        "M0,-10 L2,-5 6,-7 5,-3 10,-3 7,1 8,4 3,4 0.7,5 0.7,10 -0.7,10 -0.7,5 -3,4 -8,4 -7,1 -10,-3 -5,-3 -6,-7 -2,-5Z");
    private static readonly Color Orange = Hex("#F2A03D"), Red = Hex("#E2572B"), Yellow = Hex("#F6C945");
    private static readonly Color[] Colors = [Orange, Red, Yellow];

    protected override void Decorate(BorderArt art, double size, Random random)
    {
        Along(art, size, every: 32, cornerSpace: 28, (at, _) => Leaf(at, 0.58, Colors[random.Next(3)]));
        InCorners(art, size, at => Leaf(at, 0.95, Red), (at, ahead) => Leaf(at, 0.62, ahead ? Yellow : Orange));

        void Leaf(Point at, double part, Color color) => art.Stamp(at, random.Next(-60, 60), size * part, () => art.Fill(Maple, color));
    }
}

/// <summary>Snow lies on top, icicles hang from the bottom, and flakes stick to the uprights.</summary>
internal sealed class WinterStyle() : SeasonStyle("Winter")
{
    private static readonly Color Ice = Hex("#E9F7FF");
    private static readonly Geometry Flake = Shape(string.Concat(Enumerable.Range(0, 6).Select(i =>
    {
        // One arm with two twigs, turned by 60 degrees each time.
        string P(double x, double y)
        {
            var (sin, cos) = Math.SinCos(i * Math.PI / 3);
            return FormattableString.Invariant($"{x * cos - y * sin:0.###},{x * sin + y * cos:0.###}");
        }

        return $"M{P(0, 0)}L{P(0, -1)}M{P(-0.26, -0.86)}L{P(0, -0.62)} {P(0.26, -0.86)}";
    })));

    protected override void Decorate(BorderArt art, double size, Random random)
    {
        foreach (var side in art.Sides)
        {
            if (side.IsTop)
                Snow(art, Shorten(side, art.Radius * 0.45), size, random); // It reaches a little into round corners.
            else if (side.IsBottom)
                Icicles(art, Shorten(side, art.Radius * 0.8), size, random);
            else if (side.Length > 40 * size)
            {
                Snowflake(side.At(side.Length * 0.38), 5.5);
                if (side.Length > 120 * size)
                    Snowflake(side.At(side.Length * 0.7), 4);
            }
        }

        static BorderArt.Side Shorten(BorderArt.Side side, double by)
        {
            by = Math.Min(by, side.Length / 3);
            return side with { From = side.At(by), To = side.At(side.Length - by), Length = side.Length - 2 * by };
        }

        void Snowflake(Point at, double radius) => art.Stamp(at, random.Next(60), radius * size, () => art.Stroke(Flake, System.Windows.Media.Colors.White, 0.2, round: true));
    }

    private static void Snow(BorderArt art, BorderArt.Side side, double size, Random random)
    {
        var waves = Math.Max(2, (int)Math.Round(side.Length / (12 * size)));
        var width = side.Length / waves;
        var snow = new StreamGeometry();
        using (var g = snow.Open())
        {
            g.BeginFigure(side.At(-size, -size), isFilled: true, isClosed: true);
            g.QuadraticBezierTo(side.At(-size, 4 * size), side.At(width / 2, 4 * size), true, true);
            for (var i = 1; i < waves; i++)
                g.QuadraticBezierTo(side.At(width * i, (i % 2 == 0 ? 5 : 3) * size), side.At(width * (i + 0.5), 4 * size), true, true);
            g.QuadraticBezierTo(side.At(side.Length + size, 4 * size), side.At(side.Length + size, -size), true, true);
            for (var i = waves - 1; i >= 0; i--) // Drips of different length.
                g.QuadraticBezierTo(side.At(width * (i + 0.5), -(2 + 6 * random.NextDouble()) * size), side.At(i == 0 ? -size : width * i, -size), true, true);
        }

        art.Fill(snow, System.Windows.Media.Colors.White);
        art.Stroke(snow, BorderArt.Mix(System.Windows.Media.Colors.White, art.Color, 0.5), Math.Max(1, 0.8 * size), round: true); // For light backgrounds.
    }

    private static void Icicles(BorderArt art, BorderArt.Side side, double size, Random random)
    {
        var count = (int)Math.Round(side.Length / (8 * size));
        for (var i = 0; i < count; i++)
        {
            double at = side.Length * (i + 0.5) / count, width = 2 * size;
            var length = (2.5 + 2.5 * random.NextDouble()) * size;
            art.Fill(BorderArt.Lines(true, side.At(at - width), side.At(at + width), side.At(at, length)), Ice);
        }
    }
}
