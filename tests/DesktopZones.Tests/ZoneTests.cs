namespace DesktopZones.Tests;

public class ZoneTests
{
    [Theory]
    [InlineData(true, "0,0 3,0 3,2 0,2")]                 // rectangle
    [InlineData(true, "6,2 11,2 11,5 9,5 9,4 6,4")]       // L shape
    [InlineData(true, "0,0 4,1 1,3")]                     // triangle with diagonals
    [InlineData(true, "0,0 1,0 3,0 3,2 0,2")]             // extra corner on a straight edge
    [InlineData(true, "0,2 3,2 3,0 0,0")]                 // other direction
    [InlineData(false, "")]
    [InlineData(false, "0,0 3,0")]
    [InlineData(false, "0,0 1,0 3,0")]                    // no area
    [InlineData(false, "0,0 3,2 3,0 0,2")]                // bow tie
    [InlineData(false, "0,0 0,0 3,0 3,2")]                // repeated corner
    [InlineData(false, "0,0 4,0 4,3 2,0 0,3")]            // corner touches another edge
    [InlineData(false, "0,0 4,0 2,0 2,3")]                // folds back on itself
    [InlineData(false, "0,0 2,2 4,0 4,4 2,2 0,4")]        // outline meets itself in one corner
    [InlineData(false, "0,0 100000,0 100000,100000")]     // out of range
    public void ValidatesShape(bool expected, string corners) =>
        Assert.Equal(expected, Zone.IsValidShape(Parse(corners)));

    [Theory]
    [InlineData("red", 4)]
    [InlineData("#12345", 4)]
    [InlineData("#123456", 0)]
    [InlineData("#123456", 13)]
    public void RejectsBadStyle(string color, int thickness) =>
        Assert.False(new Zone { Color = color, Thickness = thickness, Corners = Parse("0,0 3,0 3,2") }.IsValid());

    [Theory]
    [InlineData(true, 0, 0)]
    [InlineData(true, 90, 100)]
    [InlineData(false, 91, 0)]
    [InlineData(false, -1, 0)]
    [InlineData(false, 0, 101)]
    public void ValidatesTransparency(bool expected, int border, int fill) =>
        Assert.Equal(expected, new Zone { BorderTransparency = border, FillTransparency = fill, Corners = Parse("0,0 3,0 3,2") }.IsValid());

    internal static GridPoint[] Parse(string s) =>
        [.. s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split(',')).Select(p => new GridPoint(int.Parse(p[0]), int.Parse(p[1])))];
}
