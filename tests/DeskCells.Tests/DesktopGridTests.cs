namespace DeskCells.Tests;

public class DesktopGridTests
{
    // Values measured on Windows 11 26H2: reported spacing, scale, real physical cell size, icon offset.
    [Theory]
    [InlineData(76, 1.0, 76, 14)]
    [InlineData(100, 1.0, 100, 2)]
    [InlineData(76, 1.25, 95, 17)]
    [InlineData(98, 1.25, 123, 2)]
    [InlineData(109, 1.25, 136, 8)]
    [InlineData(154, 1.25, 193, 2)]
    [InlineData(75, 1.5, 113, 20)]
    [InlineData(107, 1.5, 161, 2)]
    [InlineData(157, 1.5, 236, 2)]
    public void FitsMeasuredCellSizes(int spacing, double scale, int expected, int offset) =>
        Assert.Equal(expected, DesktopGrid.FitCellSize(spacing, scale, [offset, offset + 2 * expected, offset + 7 * expected]));

    [Fact]
    public void PositionsOverrideRounding() =>
        Assert.Equal(122, DesktopGrid.FitCellSize(98, 1.25, [2, 2 + 122, 2 + 5 * 122, 2 + 7 * 122]));

    [Fact]
    public void OneOffGridIconIsIgnored() =>
        Assert.Equal(76, DesktopGrid.FitCellSize(76, 1.0, [14, 90, 166, 200, 318]));

    [Fact]
    public void NoIconsUsesReportedSpacing() => Assert.Equal(123, DesktopGrid.FitCellSize(98, 1.25, []));

    [Theory]
    [InlineData(37, 49, 0, 0)]
    [InlineData(39, 51, 1, 1)]
    [InlineData(-50, 149, -1, 1)]
    public void SnapsToNearestCorner(double x, double y, int column, int row) =>
        Assert.Equal(new GridPoint(column, row), new DesktopGrid(0, 0, 76, 100).Snap(x, y));

    [Theory]
    [InlineData(5, 210, 220, 395, "0,2 3,2 3,4 0,4")]        // around the icons of 3 by 2 cells
    [InlineData(220, 395, 5, 210, "0,2 3,2 3,4 0,4")]        // the same, from the other corner
    [InlineData(60, 110, 100, 190, "1,1 2,1 2,2 1,2")]       // less than a cell
    [InlineData(80, 105, 95, 120, "1,1 2,1 2,2 1,2")]        // much less than a cell
    [InlineData(700, 950, 5000, 5000, "9,9 10,9 10,10 9,10")] // past the screen
    [InlineData(790, 1080, 799, 1099, "9,9 10,9 10,10 9,10")] // on the rest beyond the last cell
    [InlineData(-90, -90, -60, -60, "0,0 1,0 1,1 0,1")]
    public void DrawsARectangle(double x0, double y0, double x1, double y1, string expected)
    {
        var corners = new DesktopGrid(0, 0, 76, 100).Rectangle(x0, y0, x1, y1, new GridPoint(10, 10));
        Assert.Equal(ZoneTests.Parse(expected), corners);
        Assert.True(Zone.IsValidShape(corners));
    }

    [Fact]
    public void CornersSurviveRoundTripWithOrigin()
    {
        var grid = new DesktopGrid(60, 40, 95, 123);
        var (x, y) = grid.ToPixels(new GridPoint(6, 2));
        Assert.Equal((630, 286), (x, y));
        Assert.Equal(new GridPoint(6, 2), grid.Snap(x, y));
    }
}
