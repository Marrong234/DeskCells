namespace DeskCells.Tests;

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
    [InlineData("#00c8ff", "#00C8FF")]
    [InlineData("00C8FF", "#00C8FF")]
    [InlineData(" #00C8FF ", "#00C8FF")]
    [InlineData("#00C8F", null)]
    [InlineData("##00C8FF", null)]
    [InlineData("Automatic", null)]
    [InlineData("", null)]
    public void ReadsTypedColor(string typed, string? expected) => Assert.Equal(expected, Zone.ToColor(typed));

    [Fact]
    public void MovingACopyLeavesTheOriginal()
    {
        var zone = new Zone { Name = "a", Corners = Parse("0,0 3,0 3,2"), LabelAt = new(1.5, 0) };
        var copy = zone.Copy();
        copy.Move(1, 2);
        Assert.Equal(Parse("0,0 3,0 3,2"), zone.Corners);
        Assert.Equal(new LabelPoint(1.5, 0), zone.LabelAt);
        Assert.Equal(Parse("1,2 4,2 4,4"), copy.Corners);
        Assert.Equal(new LabelPoint(2.5, 2), copy.LabelAt);
    }

    [Theory]
    [InlineData((int)Look.Border, "Neon 9 True 30 40 | #00C8FF   | Segoe UI 11")]
    [InlineData((int)Look.Colors, "Solid 4 False 0 88 | #112233 #445566 #778899 | Segoe UI 11")]
    [InlineData((int)Look.Text, "Solid 4 False 0 88 | #00C8FF   | Arial 20")]
    [InlineData((int)(Look.Border | Look.Colors | Look.Text), "Neon 9 True 30 40 | #112233 #445566 #778899 | Arial 20")]
    public void CopiesOnlyTheChosenPartsOfALook(int parts, string expected)
    {
        var from = new Zone
        {
            Name = "from", Style = "Neon", Thickness = 9, Rounded = true, BorderTransparency = 30, FillTransparency = 40,
            Color = "#112233", FontColor = "#445566", LabelColor = "#778899", FontFamily = "Arial", FontSize = 20,
            Corners = Parse("0,0 3,0 3,2"), LabelAt = new(1, 0), LabelWidth = 50, LabelHeight = 60,
        };
        var to = new Zone { Name = "to", Corners = Parse("5,5 6,5 6,6") };
        to.CopyLook(from, (Look)parts);
        Assert.Equal(expected, $"{to.Style} {to.Thickness} {to.Rounded} {to.BorderTransparency} {to.FillTransparency} | " +
            $"{to.Color} {to.FontColor} {to.LabelColor} | {to.FontFamily} {to.FontSize}");
        Assert.Equal(("to", null, null, null), (to.Name, to.LabelAt, to.LabelWidth, to.LabelHeight));
        Assert.Equal(Parse("5,5 6,5 6,6"), to.Corners);
    }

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

    [Fact]
    public void AutomaticTextContrastsWithTheLabelBackground()
    {
        var zone = new Zone { Color = "#FFC107" };
        Assert.Equal(System.Windows.Media.Colors.Black, ZonePainter.Ink(zone));
        zone.LabelColor = "#202943";
        Assert.Equal(System.Windows.Media.Colors.White, ZonePainter.Ink(zone));
        zone.LabelColor = "dark";
        zone.Corners = Parse("0,0 3,0 3,2");
        Assert.False(zone.IsValid());
    }

    internal static GridPoint[] Parse(string s) =>
        [.. s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split(',')).Select(p => new GridPoint(int.Parse(p[0]), int.Parse(p[1])))];
}
