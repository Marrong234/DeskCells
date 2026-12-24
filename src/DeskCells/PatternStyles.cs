using System.Windows;
using System.Windows.Media;

namespace DeskCells;

/// <summary>Two lines with stepped corners and a fan of rays in each.</summary>
internal sealed class ArtDecoStyle() : BorderStyle("Art Deco")
{
    public override bool CanRound => false;
    public override double Inset(double thickness, double scale) => Wide(thickness) / 2 + scale;
    public override double LabelEdge(double thickness, double scale) => Wide(thickness) / 2;
    public override double CornerSize(double thickness, double scale) => Inset(thickness, scale) + 2 * Step(thickness, scale);

    private static double Wide(double thickness) => Math.Max(1, Math.Round(thickness * 0.6));
    private static double Step(double thickness, double scale) => 5 * scale + thickness / 4;

    public override Geometry Area(BorderArt art) => Stairs(art, art.Points);

    private static Geometry Stairs(BorderArt art, Point[] points) => BorderArt.Lines(true, [.. art.Corners.SelectMany((c, i) =>
    {
        if (!c.IsConvex)
            return new[] { points[i] };
        var step = StepOf(art, c);
        Vector back = c.Back * step, ahead = c.Ahead * step;
        return [points[i] + 2 * back, points[i] + 2 * back + ahead, points[i] + back + ahead, points[i] + back + 2 * ahead, points[i] + 2 * ahead];
    })]);

    private static double StepOf(BorderArt art, BorderArt.Corner corner) => Math.Min(Step(art.Thickness, art.Scale), corner.Room / 8);

    public override void Draw(BorderArt art)
    {
        double wide = Wide(art.Thickness), thin = Math.Max(1, art.Thickness / 4);
        art.Stroke(Area(art), art.Color, wide);
        art.Stroke(Stairs(art, art.PointsAt(Inset(art.Thickness, art.Scale) + wide / 2 + 2.5 * art.Scale + thin / 2)), art.Color, thin);
        foreach (var corner in art.Corners.Where(c => c.IsConvex))
        {
            // The rays fill the space that the steps leave free.
            var length = StepOf(art, corner) * 1.75 - wide / 2;
            for (var i = 0; i < 5; i++)
            {
                var ray = corner.Back * (4 - i) + corner.Ahead * i;
                ray.Normalize();
                // The outermost ones would touch the ends of the steps.
                art.Stroke(BorderArt.Lines(false, corner.Point, corner.Point + ray * (i is 0 or 4 ? length * 0.85 : i is 2 ? length * 0.75 : length)), art.Color, Math.Max(1, thin * 0.8));
            }
        }
    }
}

/// <summary>Traces that bend at 45 degrees and end in pads.</summary>
internal sealed class CircuitStyle() : BorderStyle("Circuit")
{
    private static readonly Color Gold = ZonePainter.Parse("#F3C969");

    private static double Size(double thickness, double scale) => scale * (0.75 + thickness / 16);
    private static double Trace(double thickness) => Math.Max(1, thickness * 0.45);

    public override bool CanRound => false;
    public override double Inset(double thickness, double scale) => 4.5 * Size(thickness, scale);
    public override double LabelEdge(double thickness, double scale) => Trace(thickness) / 2;
    public override double CornerSize(double thickness, double scale) => Inset(thickness, scale) + 30 * Size(thickness, scale);

    /// <summary>Where the main trace stops before a decorated corner.</summary>
    private static double Gap(BorderArt art, BorderArt.Corner corner) => Math.Min(26 * Size(art.Thickness, art.Scale), corner.Room * 0.3);

    private static double Cut(BorderArt art, BorderArt.Corner corner) => Gap(art, corner) * (corner.IsDecorated ? 0.54 : 0.35);

    public override Geometry Area(BorderArt art) => BorderArt.Lines(true, [.. art.Corners.SelectMany(c =>
        new[] { c.Point + c.Back * Cut(art, c), c.Point + c.Ahead * Cut(art, c) })]);

    public override void Draw(BorderArt art)
    {
        double size = Size(art.Thickness, art.Scale), trace = Trace(art.Thickness);
        var n = art.Corners.Count;
        var pads = new List<Point>();
        for (var i = 0; i < n; i++)
        {
            BorderArt.Corner corner = art.Corners[i], next = art.Corners[(i + 1) % n];
            var side = art.Sides[i];
            double from = corner.IsDecorated ? Gap(art, corner) : Cut(art, corner), to = side.Length - (next.IsDecorated ? Gap(art, next) : Cut(art, next));
            art.Stroke(BorderArt.Lines(false, side.At(from), side.At(to)), art.Color, trace, round: true);
            art.Stroke(BorderArt.Lines(false, corner.Point + corner.Back * Cut(art, corner), side.At(Cut(art, corner))), art.Color, trace, round: true);
            if (corner.IsDecorated)
                pads.AddRange([corner.Point + corner.Back * Gap(art, corner), side.At(from), corner.Point + corner.Back * Cut(art, corner), side.At(Cut(art, corner))]);
            else if (corner.IsConvex && side.Length > 130 * size)
            {
                // A second trace beside this one, that joins it further on.
                double begin = 44 * size, end = side.Length - 47 * size, inwards = -5.5 * size;
                art.Stroke(BorderArt.Lines(false, side.At(begin, inwards), side.At(end + inwards, inwards), side.At(end)), art.Color, trace * 0.75, round: true);
                pads.Add(side.At(begin, inwards));
            }
        }

        var pen = new Pen(BorderArt.Brush(Gold), 1.6 * size);
        foreach (var pad in pads)
            art.Dc.DrawEllipse(BorderArt.Brush(BorderArt.Mix(art.Color, Colors.Black, 0.75)), pen, pad, 2.8 * size, 2.8 * size);
    }
}

/// <summary>The height lines of a map.</summary>
internal sealed class ContourStyle() : BorderStyle("Contour")
{
    private const int Lines = 4;

    private static double Wide(double thickness) => Math.Max(1.5, thickness * 0.55);

    public override double Inset(double thickness, double scale) => Wide(thickness) / 2 + 2 * scale;
    public override double LabelEdge(double thickness, double scale) => 0; // No gaps between the label and the waves.

    public override Geometry Area(BorderArt art) => Wave(art, 0);

    private static Geometry Wave(BorderArt art, int line)
    {
        var step = line == 0 ? 0 : Wide(art.Thickness) / 2 + (3.6 * line - 0.3) * art.Scale;
        var path = line == 0 ? art.Path : new OutlinePath(art.PointsAt(art.Style.Inset(art.Thickness, art.Scale) + step), Math.Max(0, art.Radius - step));
        // Whole waves, counted on the outer line, so that the lines swing together.
        double waves = Math.Max(3, Math.Round(art.Path.Length / (75 * art.Scale))), size = (1.2 + 0.15 * line) * art.Scale;
        return path.Wave(part =>
        {
            var turn = 2 * Math.PI * waves * part + 0.35 * line;
            return size * (Math.Sin(turn) + 0.6 * Math.Sin(2 * turn + 1 + 2 * Math.PI * part));
        });
    }

    public override void Draw(BorderArt art)
    {
        for (var i = 0; i < Lines; i++)
            art.Stroke(Wave(art, i), art.Color, i == 0 ? Wide(art.Thickness) : Math.Max(1, art.Thickness * 0.2), i == 0 ? 1 : 0.95 - 0.18 * i, round: true);
    }
}

/// <summary>Pop shapes of the eighties: every side is different. Only the top is in the border color.</summary>
internal sealed class MemphisStyle() : BorderStyle("Memphis")
{
    private static readonly Color Pink = ZonePainter.Parse("#FF5FA2"), Yellow = ZonePainter.Parse("#FFD23F"), Teal = ZonePainter.Parse("#24D3C5"), Navy = ZonePainter.Parse("#14213D");

    private static double Size(double thickness, double scale) => scale * (0.7 + thickness / 16);

    public override bool CanRound => false;
    public override double Inset(double thickness, double scale) => 6 * Size(thickness, scale);
    public override double LabelEdge(double thickness, double scale) => 0;
    public override double CornerSize(double thickness, double scale) => 13 * Size(thickness, scale);

    public override void Draw(BorderArt art)
    {
        var size = Size(art.Thickness, art.Scale);
        foreach (var side in art.Sides)
        {
            double from = Math.Min(9 * size, side.Length / 4), length = side.Length - 2 * from;
            var bar = BorderArt.Lines(false, side.At(from), side.At(from + length));
            if (side.IsTop)
            {
                var waves = Math.Max(1, (int)Math.Round(length / (12 * size)));
                var line = new StreamGeometry();
                using (var g = line.Open())
                {
                    g.BeginFigure(side.At(from), isFilled: false, isClosed: false);
                    for (var i = 0; i < waves; i++)
                        g.QuadraticBezierTo(side.At(from + length * (i + 0.5) / waves, (i % 2 == 0 ? 7 : -7) * size), side.At(from + length * (i + 1) / waves), true, true);
                }

                art.Stroke(line, art.Color, 3.2 * size, round: true);
            }
            else if (side.IsBottom)
                art.Stroke(bar, Yellow, 4.5 * size);
            else if (side.Out.X > 0)
            {
                var dots = Math.Max(1, (int)Math.Round(length / (11 * size)));
                for (var i = 0; i < dots; i++)
                    art.Dc.DrawEllipse(BorderArt.Brush(i % 2 == 0 ? Colors.White : Yellow), null, side.At(from + length * (i + 0.5) / dots), 2.7 * size, 2.7 * size);
            }
            else
            {
                art.Stroke(bar, Teal, 5 * size);
                var stripes = Math.Max(1, (int)Math.Round(length / (12 * size)));
                for (var i = 0; i < stripes; i++)
                    art.Stroke(BorderArt.Lines(false, side.At(from + length * (i + 0.5) / stripes - 1.5 * size), side.At(from + length * (i + 0.5) / stripes + 1.5 * size)), Navy, 5 * size);
            }
        }

        foreach (var corner in art.Corners)
        {
            var inwards = (corner.Back + corner.Ahead) * (corner.IsConvex ? 1 : -1);
            art.Stamp(corner.Point, 0, size, () =>
            {
                if (inwards is { X: > 0, Y: > 0 })
                    art.Dc.DrawEllipse(BorderArt.Brush(Yellow), null, new Point(), 4.8, 4.8);
                else if (inwards.Y > 0)
                    art.Fill(BorderArt.Lines(true, new(-5.5, 4.5), new(0, -5.2), new(5.5, 4.5)), Teal);
                else if (inwards.X < 0)
                    art.Stroke(Geometry.Parse("M-4,-4L4,4M4,-4L-4,4"), Colors.White, 2.4);
                else
                    art.Fill(new RectangleGeometry(new Rect(-4, -4, 8, 8), 0, 0, new RotateTransform(18)), Pink);
            });
        }
    }
}

/// <summary>A band of square spirals, as around Goryeo celadon and roof tiles. All stand on one line, so the pattern never breaks.</summary>
internal sealed class FretStyle() : BorderStyle("Fret")
{
    private static readonly Point[] Hook = [new(0.14, 1), new(0.14, 0.24), new(0.86, 0.24), new(0.86, 0.76), new(0.42, 0.76), new(0.42, 0.5)];
    private static readonly Point[] Spiral = [new(0.2, 0.8), new(0.2, 0.2), new(0.8, 0.2), new(0.8, 0.8), new(0.47, 0.8), new(0.47, 0.5)];

    private static double Line(double thickness) => Math.Max(1, thickness * 0.35);
    private static double Band(double thickness, double scale) => Math.Round(scale * (8 + thickness * 0.75));

    public override bool CanRound => false;
    public override double Inset(double thickness, double scale) => Line(thickness) / 2 + scale;
    public override double LabelEdge(double thickness, double scale) => Line(thickness) / 2;

    public override void Draw(BorderArt art)
    {
        double line = Line(art.Thickness), band = Band(art.Thickness, art.Scale), thin = Math.Max(1, line * 0.75);
        var inner = art.PointsAt(Inset(art.Thickness, art.Scale) + band);
        art.Stroke(art.Area, art.Color, line);
        art.Stroke(BorderArt.Lines(true, inner), art.Color, thin);
        for (var i = 0; i < art.Sides.Count; i++)
        {
            // The band is as long as the shorter of its two edges; what is left at the corners gets a spiral of its own.
            var side = art.Sides[i];
            var from = Math.Max(0, (inner[i] - side.From) * side.Along);
            var length = Math.Min(side.Length, (inner[(i + 1) % inner.Length] - side.From) * side.Along) - from;
            var count = (int)Math.Round(length / (band * 1.1));
            for (var k = 0; k < count; k++)
                art.Stroke(BorderArt.Lines(false, [.. Hook.Select(p => side.At(from + length * (k + p.X) / count, -band * p.Y))]), art.Color, thin);

            var corner = art.Corners[i];
            if (Math.Abs(corner.Back * corner.Ahead) < 0.1)
            {
                var start = corner.IsConvex ? corner.Point : corner.Point - side.Along * band;
                art.Stroke(BorderArt.Lines(false, [.. Spiral.Select(p => start + side.Along * (band * p.X) - side.Out * (band * p.Y))]), art.Color, thin);
            }
        }
    }
}
