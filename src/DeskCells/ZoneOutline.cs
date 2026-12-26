using System.Windows;
using System.Windows.Media;

namespace DeskCells;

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

    /// <summary>One corner of the outline. Back and Ahead are directions along its edges; Cut is how much of each the arc replaces.</summary>
    public readonly record struct RoundCorner(Point Corner, Vector Back, Vector Ahead, double Cut, double Radius)
    {
        public Point From => Corner + Back * Cut;
        public Point To => Corner + Ahead * Cut;
    }

    public static RoundCorner Round(Point[] points, int i, double radius)
    {
        var n = points.Length;
        Vector back = points[(i + n - 1) % n] - points[i], ahead = points[(i + 1) % n] - points[i];
        // The arc may use at most half of each edge.
        var tan = Math.Tan(Math.Abs(Vector.AngleBetween(back, ahead)) * Math.PI / 360);
        var cut = Math.Min(radius / tan, Math.Min(back.Length, ahead.Length) / 2);
        back.Normalize();
        ahead.Normalize();
        return new(points[i], back, ahead, cut, cut * tan);
    }

    /// <summary>Moves every edge inwards by the same distance, or less if the shape is too narrow for that.</summary>
    public static Point[] Inset(Point[] points, double distance)
    {
        points = Simplify(points);
        for (; distance > 0.5; distance /= 2)
        {
            var moved = MoveEdges(points, distance);
            // An edge that turned around means that the sides have met.
            if (Enumerable.Range(0, points.Length).All(i => (Next(points, i) - points[i]) * (Next(moved, i) - moved[i]) > 0))
                return moved;
        }

        return points;
    }

    private static Point Next(Point[] points, int i) => points[(i + 1) % points.Length];

    private static Point[] MoveEdges(Point[] points, double distance)
    {
        var n = points.Length;
        var inward = IsClockwise(points) ? 1 : -1;
        return [.. points.Select((p, i) =>
        {
            Vector before = p - points[(i + n - 1) % n], after = Next(points, i) - p;
            before.Normalize();
            after.Normalize();
            Vector a = new Vector(-before.Y, before.X) * inward, b = new Vector(-after.Y, after.X) * inward;
            return p + (a + b) * (distance / Math.Max(0.1, 1 + a * b)); // Where the moved edges meet, unless that is far away.
        })];
    }

    public static bool IsClockwise(Point[] points) =>
        Enumerable.Range(0, points.Length).Sum(i => Vector.CrossProduct((Vector)points[i], (Vector)Next(points, i))) > 0;

    public static Geometry Build(Point[] points, double radius) => Build(points, radius, radius);

    /// <summary>With another radius for the inner corners. For clockwise points.</summary>
    public static Geometry Build(Point[] points, double radius, double innerRadius)
    {
        points = Simplify(points);
        var n = points.Length;
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        for (var i = 0; i < n; i++)
        {
            var isInner = Vector.CrossProduct(points[i] - points[(i + n - 1) % n], points[(i + 1) % n] - points[i]) < 0;
            var round = Round(points, i, isInner ? innerRadius : radius);
            var turn = Vector.CrossProduct(round.Back, round.Ahead) < 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;
            if (i == 0)
                g.BeginFigure(round.From, isFilled: true, isClosed: true);
            else
                g.LineTo(round.From, isStroked: true, isSmoothJoin: false);
            if (round.Cut > 0)
                g.ArcTo(round.To, new Size(round.Radius, round.Radius), 0, false, turn, isStroked: true, isSmoothJoin: true);
        }

        return geometry;
    }

    /// <summary>The topmost, then leftmost corner.</summary>
    public static Point DefaultAnchor(Point[] points) => points.MinBy(p => (p.Y, p.X));

    /// <summary>
    /// Puts a label on the line nearest to the anchor, outside the zone, or inside where the screen ends.
    /// Gap is the distance from the grid line, insideGap the one for a label that has to go inside; inset keeps the label off the corners (negative: may stick out).
    /// </summary>
    public static LabelSpot PlaceLabel(Point[] points, Point anchor, Size size, double gap, double insideGap, double inset, Rect screen)
    {
        points = Simplify(points);
        var n = points.Length;
        var clockwise = IsClockwise(points);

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
        return screen.Contains(spot.Anchor + outward * (gap + size.Height)) ? spot : spot with { Out = -outward, Gap = insideGap };
    }

    private static double Distance(Point p, Point a, Point b)
    {
        var line = b - a;
        var t = Math.Clamp((p - a) * line / line.LengthSquared, 0, 1);
        return (p - (a + line * t)).Length;
    }
}
