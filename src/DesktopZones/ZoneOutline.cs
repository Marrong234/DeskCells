using System.Windows;
using System.Windows.Media;

namespace DesktopZones;

/// <summary>Where a name label sits: Start is on the zone's line, Along is the reading direction, Out points away from the line.</summary>
internal readonly record struct LabelSpot(Point Start, Vector Along, Vector Out, double Width, double Height, double Gap)
{
    /// <summary>Text upright on a horizontal line; the box is on the side Out points to.</summary>
    public Matrix Transform => new(Along.X, Along.Y, -Along.Y, Along.X, Start.X, Start.Y);

    /// <summary>The box in the coordinates of <see cref="Transform"/>.</summary>
    public Rect Box => new(0, IsAbove ? -Gap - Height : Gap, Width, Height);

    public bool IsAbove => Out * new Vector(-Along.Y, Along.X) < 0;

    /// <summary>A point on the line under the middle of the label. Placing a label there gives the same spot again.</summary>
    public Point Anchor => Start + Along * (Width / 2);

    /// <summary>The corner to drag for resizing: at the end of the text, away from the line.</summary>
    public Point Handle => Start + Along * Width + Out * (Gap + Height);

    public bool Contains(Point p)
    {
        var inverse = Transform;
        inverse.Invert();
        return Box.Contains(inverse.Transform(p));
    }
}

/// <summary>Geometry of a zone's outline, in pixels.</summary>
internal static class ZoneOutline
{
    /// <summary>Leaves out corners in the middle of a straight line.</summary>
    public static Point[] Simplify(Point[] points)
    {
        var n = points.Length;
        return [.. points.Where((p, i) => Math.Abs(Vector.CrossProduct(p - points[(i + n - 1) % n], points[(i + 1) % n] - p)) > 1e-6)];
    }

    public static Geometry Build(Point[] points, double radius)
    {
        points = Simplify(points);
        var n = points.Length;
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        for (var i = 0; i < n; i++)
        {
            Point corner = points[i];
            Vector back = points[(i + n - 1) % n] - corner, ahead = points[(i + 1) % n] - corner;
            // The arc starts this far from the corner, and may use at most half of each edge.
            var tan = Math.Tan(Math.Abs(Vector.AngleBetween(back, ahead)) * Math.PI / 360);
            var cut = Math.Min(radius / tan, Math.Min(back.Length, ahead.Length) / 2);
            var turn = Vector.CrossProduct(back, ahead) < 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;
            back.Normalize();
            ahead.Normalize();

            var from = corner + back * cut;
            if (i == 0)
                g.BeginFigure(from, isFilled: true, isClosed: true);
            else
                g.LineTo(from, isStroked: true, isSmoothJoin: false);
            if (cut > 0)
                g.ArcTo(corner + ahead * cut, new Size(cut * tan, cut * tan), 0, false, turn, isStroked: true, isSmoothJoin: true);
        }

        return geometry;
    }

    /// <summary>The topmost, then leftmost corner.</summary>
    public static Point DefaultAnchor(Point[] points) => points.MinBy(p => (p.Y, p.X));

    /// <summary>
    /// Puts a label on the line nearest to the anchor, outside the zone, or inside where the screen ends.
    /// Gap is the distance from the line's center; inset keeps the label off the corners (negative: may stick out).
    /// </summary>
    public static LabelSpot PlaceLabel(Point[] points, Point anchor, Size size, double gap, double inset, Rect screen)
    {
        points = Simplify(points);
        var n = points.Length;
        var clockwise = Enumerable.Range(0, n).Sum(i => Vector.CrossProduct((Vector)points[i], (Vector)points[(i + 1) % n])) > 0;

        // At a corner both lines are equally near; prefer the flatter one, which is easier to read.
        var (a, b) = Enumerable.Range(0, n).Select(i => (A: points[i], B: points[(i + 1) % n]))
            .OrderBy(e => Math.Round(Distance(anchor, e.A, e.B), 1))
            .ThenBy(e => Math.Abs((e.B - e.A).Y) / (e.B - e.A).Length).First();

        var along = b - a;
        var length = along.Length;
        along.Normalize();
        var outward = clockwise ? new Vector(along.Y, -along.X) : new Vector(-along.Y, along.X);

        // Never upside down; vertical lines read upwards.
        if (along.X < -1e-9 || (Math.Abs(along.X) <= 1e-9 && along.Y > 0))
            (a, along) = (b, -along);

        var room = length - 2 * inset - size.Width;
        var start = room <= 0 ? (length - size.Width) / 2 : Math.Clamp((anchor - a) * along - size.Width / 2, inset, inset + room);
        var spot = new LabelSpot(a + along * start, along, outward, size.Width, size.Height, gap);
        return screen.Contains(spot.Anchor + outward * (gap + size.Height)) ? spot : spot with { Out = -outward };
    }

    private static double Distance(Point p, Point a, Point b)
    {
        var line = b - a;
        var t = Math.Clamp((p - a) * line / line.LengthSquared, 0, 1);
        return (p - (a + line * t)).Length;
    }
}
