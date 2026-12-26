using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskCells.Tests;

public class ZoneOutlineTests
{
    private static readonly Rect Screen = new(0, 0, 1000, 1000);
    private static readonly Point[] Box = [new(100, 100), new(500, 100), new(500, 400), new(100, 400)];

    private static LabelSpot Place(Point[] points, Point anchor, double width = 80, double inset = -2) =>
        ZoneOutline.PlaceLabel(points, anchor, new Size(width, 20), 2, 2, inset, Screen);

    [Theory]
    [InlineData(300, 90, 260, 100, 1, 0, 0, -1)]    // top: above the line
    [InlineData(300, 700, 260, 400, 1, 0, 0, 1)]    // bottom: below it, text not upside down
    [InlineData(20, 250, 100, 290, 0, -1, -1, 0)]   // left: outside, reading upwards
    [InlineData(505, 250, 500, 290, 0, -1, 1, 0)]   // right: outside, reading upwards
    [InlineData(100, 100, 98, 100, 1, 0, 0, -1)]    // corner: the flatter line, flush with the border
    [InlineData(490, 100, 422, 100, 1, 0, 0, -1)]   // stops at the end of the line
    public void SticksToNearestLine(double x, double y, double startX, double startY, double alongX, double alongY, double outX, double outY)
    {
        foreach (var points in new[] { Box, [.. Box.Reverse()] })
        {
            var spot = Place(points, new(x, y));
            Assert.Equal((new Point(startX, startY), new Vector(alongX, alongY), new Vector(outX, outY)), (spot.Start, spot.Along, spot.Out));
        }
    }

    [Fact]
    public void GoesInsideAtTheScreenEdge()
    {
        Point[] atTop = [new(100, 0), new(500, 0), new(500, 400), new(100, 400)];
        Assert.Equal(new Vector(0, 1), Place(atTop, new(300, 0)).Out);
    }

    [Fact]
    public void StaysWherePlaced()
    {
        Point[] slanted = [new(100, 100), new(500, 300), new(100, 700)];
        foreach (var points in new[] { Box, slanted })
        {
            for (var x = 0; x <= 600; x += 25)
            {
                for (var y = 0; y <= 750; y += 25)
                {
                    var spot = Place(points, new(x, y));
                    var again = Place(points, spot.Anchor);
                    Assert.True((spot.Start - again.Start).Length < 0.01 && spot.Along == again.Along, $"{x},{y}");
                }
            }
        }
    }

    [Fact]
    public void UsesWholeStraightLineAndCentersWhatDoesNotFit()
    {
        Point[] split = [new(100, 100), new(150, 100), new(500, 100), new(500, 400), new(100, 400)];
        Assert.Equal(98, Place(split, new(100, 100)).Start.X);
        Assert.Equal(50, Place(Box, new(100, 100), width: 500).Start.X);
        Assert.Equal(120, Place(Box, new(100, 100), inset: 20).Start.X); // Clear of a rounded corner.
    }

    [Fact]
    public void ContainsMatchesTheDrawnBox()
    {
        var left = Place(Box, new(100, 250));
        Assert.True(left.Contains(new(90, 250)));
        Assert.False(left.Contains(new(110, 250)));
        Assert.Equal(new Point(78, 210), left.Handle);
    }

    [Fact]
    public void InsideLabelUsesItsOwnGap()
    {
        Point[] atTop = [new(100, 0), new(500, 0), new(500, 400), new(100, 400)];
        Assert.Equal(9, ZoneOutline.PlaceLabel(atTop, new(300, 0), new Size(80, 20), -5, 9, 0, Screen).Gap);
        Assert.Equal(-5, ZoneOutline.PlaceLabel(atTop, new(300, 400), new Size(80, 20), -5, 9, 0, Screen).Gap);
    }

    [Fact]
    public void InsetKeepsTheSameDistanceFromEveryEdge()
    {
        Point[] shape = [new(0, 0), new(200, 0), new(200, 200), new(100, 200), new(100, 100), new(0, 100)];
        Point[] want = [new(10, 10), new(190, 10), new(190, 190), new(110, 190), new(110, 90), new(10, 90)];
        Assert.Equal(want, ZoneOutline.Inset(shape, 10));
        Assert.Equal(want.Reverse(), ZoneOutline.Inset([.. shape.Reverse()], 10));
    }

    [Fact]
    public void InsetShrinksLessInANarrowShape()
    {
        Point[] narrow = [new(0, 0), new(12, 0), new(12, 100), new(0, 100)];
        Assert.Equal(new Point(5, 5), ZoneOutline.Inset(narrow, 10)[0]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    public void DecoratedLinesStayInsideTheZone(double radius)
    {
        Point[] shape = [new(0, 0), new(76, 0), new(76, 300), new(228, 300), new(228, 400), new(0, 400)];
        foreach (var scale in new[] { 1, 1.25, 1.5 })
        {
            foreach (var style in BorderStyle.All.Where(s => s.Name != BorderStyle.Default))
            {
                for (var thickness = 1; thickness <= Zone.MaxThickness; thickness++)
                {
                    var drawing = new DrawingVisual();
                    using (var dc = drawing.RenderOpen())
                        style.Draw(new BorderArt(dc, style, Colors.Red, thickness, shape, radius, scale));
                    var bounds = drawing.ContentBounds;
                    Assert.True(new Rect(-1, -1, 230, 402).Contains(bounds), $"{style.Name} {thickness} {scale}: {bounds}");
                    Assert.True(bounds is { Width: > 180, Height: > 350 }, $"{style.Name} {thickness} {scale}: {bounds}");
                }
            }
        }
    }

    [Theory]
    [InlineData("Solid", -2)] // Level with the outer edge of the border.
    [InlineData("Cyber", 18.6)] // After the cut corner.
    public void LabelBeginsWhereTheTopLineDoes(string style, double from)
    {
        var zone = new Zone { Name = "A", Style = style, Thickness = 4 };
        Point[] shape = [new(0, 0), new(300, 0), new(300, 200), new(0, 200)];
        var x = ZonePainter.LabelOf(zone, shape, null, 1, new Rect(-100, -100, 1000, 1000))!.Spot.Start.X;
        Assert.Equal(from, x, 6);
    }

    [Fact]
    public void EveryStyleDrawsSmallAndSlantedZones()
    {
        Point[][] shapes =
        [
            [new(0, 0), new(76, 0), new(76, 100), new(0, 100)],
            [new(0, 0), new(0, 100), new(76, 100), new(76, 0)], // Counterclockwise.
            [new(0, 0), new(76, 100), new(0, 100)],
            [new(0, 0), new(760, 100), new(0, 100)], // Sharper than any inset.
            [new(76, 0), new(152, 100), new(76, 200), new(0, 100)],
        ];
        foreach (var style in BorderStyle.All)
        {
            foreach (var shape in shapes)
            {
                foreach (var (thickness, radius, scale) in new[] { (1, 0, 1.0), (4, 20, 1.0), (12, 30, 1.5) })
                {
                    var drawing = new DrawingVisual();
                    using (var dc = drawing.RenderOpen())
                        style.Draw(new BorderArt(dc, style, Colors.Red, thickness, shape, radius, scale));
                    var bounds = drawing.ContentBounds;
                    var zone = new Rect(shape[0], shape[0]);
                    foreach (var p in shape)
                        zone.Union(p);
                    zone.Inflate(20, 20);
                    Assert.True(bounds.Width > 0 && zone.Contains(bounds), $"{style.Name} {thickness} {shape[1]}: {bounds}");
                }
            }
        }
    }

    [Theory]
    [InlineData("#00C8FF", "#FFFF2E58")]
    [InlineData("#808080", "#FFFF2E85")]
    [InlineData("#FF3366", "#FF2EFF74")]
    public void OppositeColorIsVividAndFarAway(string color, string opposite) =>
        Assert.Equal(opposite, BorderArt.Opposite(ZonePainter.Parse(color)).ToString());

    [Theory]
    [InlineData(300, true)]
    [InlineData(1200, false)]
    public void RidgeHasMoreToDrawInATallZone(double width, bool isTall)
    {
        int Count(double height)
        {
            var drawing = new DrawingVisual();
            using (var dc = drawing.RenderOpen())
                BorderStyle.Find("Ridge").Draw(new BorderArt(dc, BorderStyle.Find("Ridge"), Colors.Red, 4, [new(0, 0), new(width, 0), new(width, height), new(0, height)], 20, 1));
            int All(DrawingGroup group) => group.Children.Sum(d => d is DrawingGroup inner ? All(inner) : 1);
            return All(drawing.Drawing);
        }

        Assert.Equal(isTall, Count(800) > Count(200));
    }

    /// <summary>All but Glass, which has a sheen of its own.</summary>
    [Fact]
    public void WithoutAFillTheMiddleOfAZoneIsClear()
    {
        foreach (var style in BorderStyle.All.Where(s => s.Name != "Glass"))
        {
            Assert.Equal((0, 255), (Middle(100), Middle(0)));

            byte Middle(int transparency)
            {
                var zone = new Zone { Style = style.Name, Thickness = 4, FillTransparency = transparency };
                var drawing = new DrawingVisual();
                using (var dc = drawing.RenderOpen())
                    ZonePainter.Draw(dc, zone, [new(0, 0), new(200, 0), new(200, 400), new(0, 400)], null, 1, new Rect(0, 0, 200, 400));
                var bitmap = new RenderTargetBitmap(200, 400, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(drawing);
                var pixel = new byte[4];
                bitmap.CopyPixels(new Int32Rect(100, 200, 1, 1), pixel, 4, 0);
                return pixel[3];
            }
        }
    }

    [Fact]
    public void DashesAndBracketsCoverCornersButNotEverything()
    {
        var pen = new Pen(Brushes.Red, 2);
        foreach (var line in new[] { new OutlinePath(Box, 0).Dashes(10, 7), new OutlinePath(Box, 0).Brackets(14) })
        {
            Assert.All(Box, corner => Assert.True(line.StrokeContains(pen, corner)));
            Assert.True(line.StrokeContains(pen, new(105, 100)));
            Assert.Contains(Enumerable.Range(100, 400), x => !line.StrokeContains(pen, new(x, 100)));
        }
    }

    [Fact]
    public void RoundedPathFollowsTheDrawnOutline()
    {
        Point[] shape = [new(0, 0), new(200, 0), new(200, 200), new(100, 200), new(100, 100), new(0, 100)];
        var outline = ZoneOutline.Build(shape, 20);
        var dashes = PathGeometry.CreateFromGeometry(new OutlinePath(shape, 20).Dashes(10, 7));
        var points = dashes.Figures.SelectMany(f => f.Segments.SelectMany(s => s is PolyLineSegment many ? many.Points : [((LineSegment)s).Point]).Append(f.StartPoint)).ToList();
        Assert.True(points.Count > 60, $"{points.Count}");
        Assert.All(points, p => Assert.True(outline.StrokeContains(new Pen(Brushes.Red, 0.6), p, 0.01, ToleranceType.Absolute), $"{p}"));
    }

    [Fact]
    public void RoundsInnerAndOuterCorners()
    {
        Point[] shape = [new(0, 0), new(200, 0), new(200, 200), new(100, 200), new(100, 100), new(0, 100)];
        var square = ZoneOutline.Build(shape, 0);
        var round = ZoneOutline.Build(shape, 20);
        Assert.Equal(30000, square.GetArea(), 1);
        // Each right angle cuts off or fills in (1 - pi/4) r^2: five outer corners, one inner.
        Assert.Equal(30000 - 4 * (1 - Math.PI / 4) * 400, round.GetArea(0.001, System.Windows.Media.ToleranceType.Absolute), 0);
        Assert.False(round.FillContains(new Point(2, 2)));
        Assert.True(round.FillContains(new Point(150, 150)));
    }
}
