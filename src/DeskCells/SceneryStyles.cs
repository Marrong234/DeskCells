using System.Windows;
using System.Windows.Media;

namespace DeskCells;

/// <summary>A pane of clear glass, for photos and the wallpapers that come with Windows. Light catches two of its corners.</summary>
internal sealed class GlassStyle() : BorderStyle("Glass")
{
    private static readonly Color Shade = ZonePainter.Parse("#04142E"), Cyan = ZonePainter.Parse("#7FE9FF"), Pink = ZonePainter.Parse("#FFB3DC");

    private static double Size(double thickness, double scale) => scale * (0.75 + thickness / 16);
    private static double Rim(double thickness, double scale) => 1.5 * Size(thickness, scale);

    public override double Inset(double thickness, double scale) => 5 * Size(thickness, scale);
    public override double LabelEdge(double thickness, double scale) => Rim(thickness, scale) / 2;

    public override void Draw(BorderArt art)
    {
        var size = Size(art.Thickness, art.Scale);
        // The shadow falls downwards. Stacked strokes, as in LineStyle.
        art.Dc.PushTransform(new TranslateTransform(0, size));
        for (var i = 4; i > 0; i--)
            art.Stroke(art.Area, Shade, 1.8 * i * size, 0.08, round: true);
        art.Dc.Pop();

        art.Dc.DrawGeometry(Sheen(art, Colors.White, (0, 0.3), (0.3, 0.08), (0.7, 0.03), (1, 0.14)), null, art.Area);
        art.Stroke(art.Outline(3 * size), art.Color, 5 * size, 0.2);
        Line(art.Outline(5.7 * size), Sheen(art, Shade, (0, 0.05), (0.5, 0.18), (1, 0.32)), 0.8);
        var rim = Sheen(art, BorderArt.Mix(art.Color, Colors.White, 0.35), (0, 1), (0.22, 0.9), (0.5, 0.5), (0.8, 0.75), (1, 1));
        Line(art.Outline(6.5 * size), rim, 0.45);
        Line(art.Area, rim, 1.5);

        for (var i = 0; i < art.Corners.Count; i++)
        {
            if (!art.Corners[i].IsDecorated)
                continue;
            // A trace of a rainbow on both sides of the light.
            Glint(i, 1.8 * size, Cyan, 0.09);
            Glint(i, 4.2 * size, Pink, 0.08);
            Glint(i, 3 * size, Colors.White, 0.22);
        }

        void Line(Geometry line, Brush brush, double width) => art.Dc.DrawGeometry(null, new Pen(brush, width * size), line);

        // Shorter and thicker strokes on top of each other, so that the ends run thin.
        void Glint(int corner, double step, Color color, double opacity)
        {
            var path = new OutlinePath(art.PointsAt(Inset(art.Thickness, art.Scale) + step), Math.Max(0, art.Radius - step));
            for (var i = 0; i < 9; i++)
                art.Stroke(path.Around(corner, (56 - 5.5 * i) * size), color, (0.4 + 0.28 * i) * size, opacity, round: true);
        }
    }

    /// <summary>One color that changes its opacity from the top left to the bottom right.</summary>
    private static LinearGradientBrush Sheen(BorderArt art, Color color, params (double At, double Opacity)[] stops)
    {
        var box = art.Area.Bounds;
        return new LinearGradientBrush(new GradientStopCollection(stops.Select(s =>
            new GradientStop(Color.FromArgb((byte)Math.Round(255 * s.Opacity), color.R, color.G, color.B), s.At))), box.TopLeft, box.BottomRight)
        {
            MappingMode = BrushMappingMode.Absolute,
        };
    }
}

/// <summary>
/// Mountains of cut paper along the bottom and a sun on the line. The scenery takes its hue from the border color,
/// so that a pale border still gets a colorful one. Tall zones also get tall pines at the sides and birds.
/// </summary>
internal sealed class RidgeStyle() : BorderStyle("Ridge")
{
    private const double Sun = 5.5;

    private static readonly Color Night = ZonePainter.Parse("#1B2250");

    private static double Size(double thickness, double scale) => scale * (0.75 + thickness / 16);
    private static double Wide(double thickness, double scale) => 1.7 * Size(thickness, scale);

    public override bool IsBestAtTheBottom => true;
    public override double Inset(double thickness, double scale) => (Sun + 0.5) * Size(thickness, scale);
    public override double LabelEdge(double thickness, double scale) => Wide(thickness, scale) / 2;

    public override void Draw(BorderArt art)
    {
        var size = Size(art.Thickness, art.Scale);
        var hue = BorderArt.Hue(art.Color) ?? 215;
        Color far = BorderArt.FromHue(hue, 0.28, 1), near = BorderArt.FromHue(hue - 22, 0.42, 0.91);
        Color[] colors = [far, near, BorderArt.Mix(near, Night, 0.55), BorderArt.Mix(near, Night, 0.88)];
        var box = art.Area.Bounds;
        bool isTall = box.Height > 1.2 * box.Width && box.Height > 240 * size, isSlim = box.Width < 110 * size;

        art.Fill(art.Area, colors[3], 0.15); // Dusk, so that the white icon names stay readable on a pale fill.

        // The same seed every time: nothing may jump around while a zone is dragged.
        var random = new Random(5);
        art.Dc.PushClip(art.Area);
        for (var i = 0; i < art.Sides.Count; i++)
        {
            if (!art.Sides[i].IsBottom)
                continue;
            Mountains(art, i, size, colors, random);
            if (isTall)
                Pines(art, i, size, colors, isSlim, random);
        }

        art.Dc.Pop();

        for (var i = 3; i > 0; i--)
            art.Stroke(art.Area, Night, (1.6 + 1.4 * i) * size, 0.09, round: true);
        art.Stroke(art.Area, art.Color, Wide(art.Thickness, art.Scale));
        DrawSun(art, size, colors, isSlim);
        if (isTall && !isSlim)
            Birds(art, size);
    }

    /// <summary>Four rows, the lowest in front. Bottom sides run from right to left.</summary>
    private static void Mountains(BorderArt art, int index, double size, Color[] colors, Random random)
    {
        var side = art.Sides[index];
        // Beside an inner corner the zone goes on below, so the mountains begin flat there.
        bool flatRight = !art.Corners[index].IsConvex, flatLeft = !art.Corners[(index + 1) % art.Corners.Count].IsConvex;
        double from = flatLeft ? art.Radius * 0.55 : 0, length = side.Length - from - (flatRight ? art.Radius * 0.55 : 0);
        if (length <= 0)
            return;
        Point At(double along, double height) => side.At(side.Length - from - along) - new Vector(0, height);
        double Rise(double along) => Math.Min(flatLeft ? Math.Min(1, along / (34 * size)) : 1, flatRight ? Math.Min(1, (length - along) / (34 * size)) : 1);

        foreach (var (row, height, width, opacity) in new[] { (0, 13.5, 46.0, 0.62), (1, 11, 35, 0.8), (2, 8.6, 27, 0.95), (3, 5.6, 40, 1) })
        {
            var count = Math.Max(3, (int)Math.Round(length / (width / 2 * size)));
            var tops = new List<Point>();
            for (var i = 0; i <= count; i++)
            {
                var along = length * (i + (i > 0 && i < count ? (random.NextDouble() - 0.5) * 0.55 : 0)) / count;
                var part = i % 2 == row % 2 ? 0.72 + random.NextDouble() * 0.34 : 0.34 + random.NextDouble() * 0.16;
                tops.Add(At(along, height * part * size * Rise(along)));
            }

            art.Fill(BorderArt.Lines(true, [At(0, -4 * size), .. tops, At(length, -4 * size)]), colors[row], opacity);
            if (row == 3)
                break;
            // The slopes on the right catch light.
            for (var i = 0; i < count; i++)
            {
                Point top = tops[i], foot = tops[i + 1];
                if (i % 2 == row % 2 && top.Y < foot.Y)
                    art.Fill(BorderArt.Lines(true, top, foot, new Point(top.X + (foot.X - top.X) * 0.35, foot.Y + 1.5 * size)), row == 0 ? Colors.White : colors[row - 1], 0.35);
            }
        }

        for (var along = 5 * size; along < length - 4 * size; along += (3.4 + random.NextDouble() * 9) * size)
        {
            var height = (5 + random.NextDouble() * 5.2) * size * Math.Max(0.35, Rise(along));
            Tree(art, At(along, 1.6 * size), height, height * 0.26, 3, colors[3], random);
        }
    }

    /// <summary>In the free strips beside the icons.</summary>
    private static void Pines(BorderArt art, int index, double size, Color[] colors, bool isSlim, Random random)
    {
        var n = art.Sides.Count;
        var side = art.Sides[index];
        foreach (var isLeft in new[] { true, false })
        {
            if (!art.Corners[isLeft ? (index + 1) % n : index].IsConvex)
                continue;
            var upright = art.Sides[isLeft ? (index + 1) % n : (index + n - 1) % n];
            var height = Math.Min(92 * size, upright.Length * 0.24) * (isLeft ? 1 : 0.74);
            Point At(double along, double up) => side.At(isLeft ? side.Length - along * size : along * size) - new Vector(0, up * size);
            if (isSlim)
            {
                Tree(art, At(9, 2), height * 0.3, 2.8 * size, 4, colors[2], random);
            }
            else
            {
                Tree(art, At(10, 3), height * 0.52, 4 * size, 6, colors[2], random);
                Tree(art, At(15, 1), height * 0.26, 3.2 * size, 4, colors[3], random);
            }

            Tree(art, At(4.4, 1), height, 4.8 * size, Math.Max(4, (int)Math.Round(height / (7 * size))), colors[3], random);
        }
    }

    /// <summary>Width is that of one half, at the bottom.</summary>
    private static void Tree(BorderArt art, Point foot, double height, double width, int tiers, Color color, Random random)
    {
        List<Point> left = [], right = [];
        double tier = height * 0.93 / tiers, trunk = width * 0.13;
        for (var i = 1; i <= tiers; i++)
        {
            double y = foot.Y - height + tier * i, half = width * Math.Pow((double)i / tiers, 0.75);
            foreach (var (points, turn) in new[] { (left, -1), (right, 1) })
            {
                points.Add(new Point(foot.X + turn * half * (0.9 + random.NextDouble() * 0.2), y + tier * 0.08));
                points.Add(new Point(foot.X + turn * (i == tiers ? trunk : half * 0.42), y - tier * 0.07));
            }
        }

        right.Reverse();
        art.Fill(BorderArt.Lines(true, [new Point(foot.X, foot.Y - height), .. left, new Point(foot.X - trunk, foot.Y), new Point(foot.X + trunk, foot.Y), .. right]), color);
    }

    /// <summary>On top near the right end, or on the right side of a slim zone, where the label would cover it.</summary>
    private static void DrawSun(BorderArt art, double size, Color[] colors, bool isSlim)
    {
        BorderArt.Side? found = null;
        foreach (var side in art.Sides)
        {
            if (isSlim ? side.Out.X > 0.7 && (found is not { } a || side.From.X > a.From.X) : side.IsTop && (found is not { } b || side.To.X > b.To.X))
                found = side;
        }

        if (found is not { } place)
            return;
        var at = place.At(isSlim ? Math.Min(34 * size, place.Length / 2) : Math.Max(place.Length - 30 * size, place.Length / 2));
        double radius = Sun * size, wide = Wide(art.Thickness, art.Scale);
        art.Dc.DrawEllipse(BorderArt.Brush(Night, 0.16), null, at, radius + 0.5 * size, radius + 0.5 * size);
        art.Dc.DrawEllipse(BorderArt.Brush(colors[0]), null, at, radius, radius);
        art.Dc.PushClip(new RectangleGeometry(new Rect(at.X - radius, at.Y, 2 * radius, radius)));
        art.Dc.DrawEllipse(BorderArt.Brush(colors[1]), null, at, radius, radius);
        art.Dc.Pop();
        // The line passes in front.
        art.Stroke(BorderArt.Lines(false, at - place.Along * (radius + size), at + place.Along * (radius + size)), art.Color, wide);
    }

    private static void Birds(BorderArt art, double size)
    {
        var top = art.Sides.Where(s => s.IsTop).MaxBy(s => s.To.X);
        if (top.Length < 110 * size)
            return;
        foreach (var (back, down, wing) in new[] { (52, 8.5, 3.0), (61, 6.0, 2.2), (66, 10.0, 1.8) })
        {
            var at = top.At(top.Length - back * size, -down * size);
            double w = wing * size;
            var bird = new StreamGeometry();
            using (var g = bird.Open())
            {
                g.BeginFigure(at + new Vector(-w, -0.35 * w), isFilled: false, isClosed: false);
                g.QuadraticBezierTo(at + new Vector(-0.45 * w, -0.75 * w), at, true, false);
                g.QuadraticBezierTo(at + new Vector(0.45 * w, -0.75 * w), at + new Vector(w, -0.35 * w), true, false);
            }

            art.Stroke(bird, art.Color, 0.9 * size, round: true);
        }
    }
}
