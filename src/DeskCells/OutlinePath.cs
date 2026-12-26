using System.Windows;
using System.Windows.Media;

namespace DeskCells;

/// <summary>Walks along a zone's outline by distance, to draw lines that are not simply solid.</summary>
internal sealed class OutlinePath
{
    private const double ArcStep = 2; // Pixels between the points of an arc.

    /// <summary>A straight edge, or the arc of a rounded corner. At gives the point and the direction to its left or right.</summary>
    private sealed record Piece(double Start, double Length, bool IsArc, Func<double, (Point Point, Vector Side)> At);

    private readonly List<Piece> _pieces = [];
    private readonly double[] _corners; // The distance at the middle of each corner.
    private readonly double[] _arcs;    // The length of each corner's arc.
    private double _length; // Of all pieces so far; complete after the constructor.

    public double Length => _length;

    public OutlinePath(Point[] points, double radius)
    {
        points = ZoneOutline.Simplify(points);
        var n = points.Length;
        _corners = new double[n];
        _arcs = new double[n];
        var rounds = Enumerable.Range(0, n).Select(i => ZoneOutline.Round(points, i, radius)).ToArray();
        for (var i = 0; i < n; i++)
        {
            var round = rounds[i];
            var next = rounds[(i + 1) % n];
            if (round.Cut > 0)
            {
                // From the center the arc turns by whatever the corner is short of a straight line.
                var center = round.Corner + (round.Back + round.Ahead) * (round.Cut / (1 + round.Back * round.Ahead));
                var arm = round.From - center;
                var sweep = Vector.AngleBetween(arm, round.To - center) * Math.PI / 180;
                Add(Math.Abs(sweep) * arm.Length, isArc: true, t =>
                {
                    var (sin, cos) = Math.SinCos(sweep * t);
                    var turned = new Vector(arm.X * cos - arm.Y * sin, arm.X * sin + arm.Y * cos);
                    return (center + turned, turned / turned.Length * Math.Sign(sweep));
                });
                _arcs[i] = _length - _pieces[^1].Start;
            }

            _corners[i] = _length - _arcs[i] / 2;
            var line = next.From - round.To;
            if (line.Length > 1e-6)
            {
                var side = new Vector(line.Y, -line.X) / line.Length;
                Add(line.Length, isArc: false, t => (round.To + line * t, side));
            }
        }

        void Add(double length, bool isArc, Func<double, (Point, Vector)> at)
        {
            _pieces.Add(new(_length, length, isArc, at));
            _length += length;
        }
    }

    /// <summary>A closed line that swings around the outline, with whole teeth on every edge and arc.</summary>
    public Geometry Zigzag(double amplitude)
    {
        var points = new List<Point>();
        foreach (var piece in _pieces)
        {
            var teeth = Math.Max(1, (int)Math.Round(piece.Length / (4 * amplitude)));
            points.Add(piece.At(0).Point);
            for (var i = 0; i < teeth; i++)
            {
                foreach (var (part, swing) in new[] { (0.25, amplitude), (0.75, -amplitude) })
                {
                    var (point, side) = piece.At((i + part) / teeth);
                    points.Add(point + side * swing);
                }
            }
        }

        return Draw([points], close: true);
    }

    /// <summary>A closed, smooth line beside the outline. The swing gets the part of the outline walked so far, from 0 to 1.</summary>
    public Geometry Wave(Func<double, double> swing)
    {
        var points = new List<Point>();
        foreach (var piece in _pieces)
        {
            var steps = Math.Max(1, (int)Math.Round(piece.Length / 5));
            for (var i = 0; i < steps; i++)
            {
                var part = (i + 0.5) / steps;
                var (point, side) = piece.At(part);
                points.Add(point + side * swing((piece.Start + piece.Length * part) / _length));
            }
        }

        // Curves from middle to middle, pulled towards the points.
        Point Middle(int i) => points[i] + (points[(i + 1) % points.Count] - points[i]) / 2;
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        g.BeginFigure(Middle(points.Count - 1), isFilled: true, isClosed: true);
        for (var i = 0; i < points.Count; i++)
            g.QuadraticBezierTo(points[i], Middle(i), true, true);
        return geometry;
    }

    /// <summary>Dashes that are stretched a little so that every corner lies in the middle of one.</summary>
    public Geometry Dashes(double dash, double gap)
    {
        var dashes = new List<List<Point>>();
        for (var i = 0; i < _corners.Length; i++)
        {
            var from = _corners[i];
            var length = ToNextCorner(i);
            var count = Math.Max(1, (int)Math.Round(length / (dash + gap)));
            var half = length / count * dash / (dash + gap) / 2;
            for (var k = 0; k < count; k++)
                dashes.Add(Between(from + length * k / count - half, from + length * k / count + half));
        }

        return Draw(dashes, close: false);
    }

    /// <summary>Only the corners, with straight arms of the given length. Short edges keep a gap in the middle.</summary>
    public Geometry Brackets(double arm)
    {
        var n = _corners.Length;
        double Arm(int corner, int edge) => Math.Min(_arcs[corner] / 2 + arm, ToNextCorner(edge) * 0.35);
        return Draw(Enumerable.Range(0, n).Select(i => Between(_corners[i] - Arm(i, (i + n - 1) % n), _corners[i] + Arm(i, i))), close: false);
    }

    /// <summary>The line around one corner, up to the given distance to both sides, or a little less than half an edge.</summary>
    public Geometry Around(int corner, double reach)
    {
        var n = _corners.Length;
        double Arm(int edge) => Math.Min(reach, ToNextCorner(edge) * 0.45);
        return Draw([Between(_corners[corner] - Arm((corner + n - 1) % n), _corners[corner] + Arm(corner))], close: false);
    }

    private double ToNextCorner(int i) => i + 1 < _corners.Length ? _corners[i + 1] - _corners[i] : _corners[0] + _length - _corners[i];

    /// <summary>The points from one distance to another. Both may lie before the start or after the end of the outline.</summary>
    private List<Point> Between(double from, double to)
    {
        var points = new List<Point>();
        foreach (var lap in new[] { -_length, 0, _length })
        {
            foreach (var piece in _pieces)
            {
                double start = Math.Max(from, lap + piece.Start), end = Math.Min(to, lap + piece.Start + piece.Length);
                if (end - start < 1e-6)
                    continue;
                var steps = piece.IsArc ? (int)Math.Ceiling((end - start) / ArcStep) : 1;
                for (var i = points.Count == 0 ? 0 : 1; i <= steps; i++)
                    points.Add(piece.At((start + (end - start) * i / steps - lap - piece.Start) / piece.Length).Point);
            }
        }

        return points;
    }

    private static StreamGeometry Draw(IEnumerable<List<Point>> lines, bool close)
    {
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        foreach (var line in lines.Where(l => l.Count > 1))
        {
            g.BeginFigure(line[0], isFilled: close, isClosed: close);
            g.PolyLineTo(line[1..], isStroked: true, isSmoothJoin: false);
        }

        return geometry;
    }
}
