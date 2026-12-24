using System.Windows;
using System.Windows.Media;

namespace DeskCells;

internal enum LineShape
{
    Plain,
    Zigzag,
    Dashes,
    Brackets, // Only the corners.
}

/// <summary>One line in one color.</summary>
internal sealed class LineStyle(string name, LineShape shape, bool glow = false) : BorderStyle(name)
{
    private const int GlowSize = 5; // How far it reaches beyond the line, in 96-DPI units.

    private static double Amplitude(double thickness, double scale) => 2.5 * scale + thickness / 4;

    public override double Inset(double thickness, double scale) => shape switch
    {
        _ when glow => thickness / 2 + GlowSize * scale,
        LineShape.Zigzag => Amplitude(thickness, scale) + thickness * 0.71 + 0.5 * scale, // Its tips are pointed.
        LineShape.Dashes => thickness / 2 + scale,
        LineShape.Brackets => thickness / 2 + 2 * scale,
        _ => 0,
    };

    // The label covers the outer half of a zigzag, so that no holes show between the teeth.
    public override double LabelEdge(double thickness, double scale) => shape == LineShape.Zigzag ? 0 : thickness / 2;

    public override Geometry Area(BorderArt art) => shape == LineShape.Zigzag ? Line(art) : art.Area;

    public override Geometry Line(BorderArt art) => shape switch
    {
        LineShape.Dashes => art.Path.Dashes(3 * art.Thickness + 4 * art.Scale, 2 * art.Thickness + 3 * art.Scale),
        LineShape.Brackets => art.Path.Brackets(2 * art.Thickness + 10 * art.Scale),
        LineShape.Zigzag => art.Path.Zigzag(Amplitude(art.Thickness, art.Scale)),
        _ => art.Area,
    };

    public override void Draw(BorderArt art)
    {
        var line = Line(art);
        if (glow)
        {
            // Stacked strokes instead of a blur effect, which would be computed for the whole screen.
            for (var i = GlowSize; i > 0; i--)
                art.Stroke(line, art.Color, art.Thickness + 2 * i * art.Scale, 0.13, round: true);
        }

        // The limit cuts off the longer tips that a zigzag gets on the inside of a rounded corner.
        art.Dc.DrawGeometry(null, new Pen(BorderArt.Brush(art.Color), art.Thickness) { MiterLimit = shape == LineShape.Zigzag ? 1.5 : 10 }, line);
        if (glow)
            art.Stroke(line, Colors.White, art.Thickness * 0.4, 0.75);
    }
}

/// <summary>The rules of a newspaper: thick over thin on top, hairlines elsewhere.</summary>
internal sealed class JournalStyle() : BorderStyle("Journal")
{
    public override bool CanRound => false;
    public override double Inset(double thickness, double scale) => thickness / 2 + scale;

    public override void Draw(BorderArt art)
    {
        double thin = Math.Max(1, art.Thickness / 4), step = art.Thickness / 2 + 2 * art.Scale + thin / 2, space = step + 5 * art.Scale;
        for (var i = 0; i < art.Sides.Count; i++)
        {
            var side = art.Sides[i];
            if (side.IsTop)
            {
                art.Stroke(BorderArt.Lines(false, side.From, side.To), art.Color, art.Thickness);
                art.Stroke(BorderArt.Lines(false, side.At(0, -step), side.At(side.Length, -step)), art.Color, thin);
                continue;
            }

            // Uprights stop short of the rules on top.
            var before = art.Sides[(i + art.Sides.Count - 1) % art.Sides.Count].IsTop ? space : 0;
            var after = art.Sides[(i + 1) % art.Sides.Count].IsTop ? space : 0;
            if (before + after < side.Length)
                art.Stroke(BorderArt.Lines(false, side.At(before), side.At(side.Length - after)), art.Color, thin, side.IsBottom ? 1 : 0.8);
        }
    }
}

/// <summary>Bricks with a shadow, like block letters in a terminal. Round corners become steps.</summary>
internal sealed class BlockStyle() : BorderStyle("Block")
{
    // Even, so that the edges fall on whole pixels. Thick ones would hide the icons.
    private static double Brick(double thickness) => 2 * Math.Round(1 + thickness * 0.4);

    public override double Inset(double thickness, double scale) => Brick(thickness); // Half for the brick, half for the shadow.
    public override double LabelEdge(double thickness, double scale) => Brick(thickness) / 2;

    public override Geometry Area(BorderArt art)
    {
        var size = Brick(art.Thickness);
        return art.Radius == 0 ? art.Area : BorderArt.Lines(true, [.. art.Corners.SelectMany(c =>
        {
            var step = Math.Min(size, c.Room / 3);
            return new[] { c.Point + c.Back * step, c.Point + (c.Back + c.Ahead) * step, c.Point + c.Ahead * step };
        })]);
    }

    public override void Draw(BorderArt art)
    {
        var size = Brick(art.Thickness);
        var dark = BorderArt.Mix(art.Color, Colors.Black, 0.55);
        var wall = Area(art);
        art.Dc.PushTransform(new TranslateTransform(size / 2, size / 2));
        art.Stroke(wall, dark, size);
        art.Dc.Pop();
        art.Stroke(wall, art.Color, size);

        foreach (var side in art.Sides)
        {
            var count = (int)Math.Round(side.Length / (2 * size));
            for (var i = 1; i < count; i++)
            {
                var at = side.Length * i / count;
                if (at > size * 1.6 && side.Length - at > size * 1.6)
                    art.Stroke(BorderArt.Lines(false, side.At(at, size / 2), side.At(at, -size / 2)), dark, art.Scale);
            }
        }
    }
}

/// <summary>Cut corners and broken lines in two colors. With round corners every corner is cut.</summary>
internal sealed class CyberStyle() : BorderStyle("Cyber")
{
    public override double Inset(double thickness, double scale) => thickness * 0.9 + scale;

    public override double CornerSize(double thickness, double scale) => Inset(thickness, scale) + CutSize * scale;

    private const int CutSize = 14;

    private static double Cut(BorderArt art, BorderArt.Corner corner) =>
        corner.IsDecorated || (corner.IsConvex && art.Radius > 0) ? Math.Min(CutSize * art.Scale, corner.Room * 0.35) : 0;

    public override Geometry Area(BorderArt art) => BorderArt.Lines(true, [.. art.Corners.SelectMany(c =>
    {
        var cut = Cut(art, c);
        return cut == 0 ? new[] { c.Point } : [c.Point + c.Back * cut, c.Point + c.Ahead * cut];
    })]);

    public override void Draw(BorderArt art)
    {
        var line = Area(art);
        var accent = BorderArt.Opposite(art.Color);
        art.Stroke(line, art.Color, art.Thickness * 1.8, 0.18);
        art.Stroke(line, art.Color, Math.Max(1, art.Thickness * 0.4));
        for (var i = 0; i < art.Corners.Count; i++)
        {
            var corner = art.Corners[i];
            var cut = Cut(art, corner);
            if (corner.IsDecorated)
            {
                var arm = cut + Math.Min(26 * art.Scale, corner.Room * 0.25);
                art.Stroke(BorderArt.Lines(false, corner.Point + corner.Back * arm, corner.Point + corner.Back * cut,
                    corner.Point + corner.Ahead * cut, corner.Point + corner.Ahead * arm), accent, art.Thickness);
            }
            else if (corner.IsConvex && art.Sides[i].Length > 70 * art.Scale)
            {
                // Four small marks beside the line.
                for (var k = 0; k < 4; k++)
                {
                    double at = (18 + 7 * k) * art.Scale, inwards = -art.Thickness * 0.2 - 3 * art.Scale;
                    art.Stroke(BorderArt.Lines(false, art.Sides[i].At(at, inwards), art.Sides[i].At(at + 4 * art.Scale, inwards)), art.Color, 2.5 * art.Scale);
                }
            }
        }
    }
}

/// <summary>Two rows of running stitches. As in sashiko, a stitch and the gap after it are 3 to 2.</summary>
internal sealed class StitchStyle() : BorderStyle("Stitch")
{
    private static double Thread(double thickness) => Math.Max(1, thickness * 0.6);

    public override double Inset(double thickness, double scale) => Thread(thickness) / 2 + 1.5 * scale;
    public override double LabelEdge(double thickness, double scale) => Thread(thickness) / 2;

    public override void Draw(BorderArt art)
    {
        var thread = Thread(art.Thickness);
        var outer = Stitches(art.Path, thread, art.Scale);
        art.Dc.PushTransform(new TranslateTransform(0.6 * art.Scale, art.Scale));
        art.Stroke(outer, Colors.Black, thread, 0.35, round: true);
        art.Dc.Pop();
        art.Stroke(outer, art.Color, thread, round: true);

        var step = thread + 3 * art.Scale;
        var inner = new OutlinePath(art.PointsAt(Inset(art.Thickness, art.Scale) + step), Math.Max(0, art.Radius - step));
        var isLight = ZonePainter.AutoInk(art.Color) == Colors.Black;
        art.Stroke(Stitches(inner, thread * 0.7, art.Scale), BorderArt.Mix(art.Color, isLight ? Colors.Black : Colors.White, isLight ? 0.3 : 0.5), thread * 0.7, round: true);
    }

    private static Geometry Stitches(OutlinePath path, double thread, double scale)
    {
        // The round ends add one thread width to each stitch and take it from the gap.
        var period = 4 * thread + 3 * scale;
        return path.Dashes(period * 0.6 - thread, period * 0.4 + thread);
    }
}
