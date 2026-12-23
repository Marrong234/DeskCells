using System.Windows;

namespace DesktopZones.Tests;

public class ZoneOutlineTests
{
    private static readonly Rect Screen = new(0, 0, 1000, 1000);
    private static readonly Point[] Box = [new(100, 100), new(500, 100), new(500, 400), new(100, 400)];

    private static LabelSpot Place(Point[] points, Point anchor, double width = 80, double inset = -2) =>
        ZoneOutline.PlaceLabel(points, anchor, new Size(width, 20), 2, inset, Screen);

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
