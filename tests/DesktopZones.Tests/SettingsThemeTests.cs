using System.Windows;

namespace DesktopZones.Tests;

public class SettingsThemeTests
{
    [Fact]
    public void PartsFitWithoutOverlapping()
    {
        foreach (var theme in SettingsTheme.All)
        {
            // Title bar above, footer below. The zone tabs keep 8 units spare for a scroll bar.
            var inside = new Rect(0, 52, theme.Size.Width, theme.Size.Height - 52 - 56);
            Rect?[] all = [theme.Zones, theme.Preview, theme.Shape, theme.Label, theme.Summary, theme.Note, theme.Sample ?? theme.Edit];
            var parts = all.OfType<Rect>().ToList();
            Assert.All(parts, p => Assert.True(inside.Contains(p), $"{theme.Name}: {p}"));
            for (var i = 0; i < parts.Count; i++)
                Assert.All(parts.Skip(i + 1), p => Assert.False(p.IntersectsWith(parts[i]), $"{theme.Name}: {parts[i]} and {p}"));
            Assert.True(theme.Sample is null || theme.Sample.Value.Contains(theme.Edit));
        }
    }

    [Fact]
    public void UnknownNameFollowsWindows()
    {
        Assert.Equal("Iris", SettingsTheme.Find("Iris").Name);
        Assert.Contains(SettingsTheme.Find(null).Name, new[] { "Dock", "Orbit" });
        Assert.Equal(SettingsTheme.Find(null), SettingsTheme.Find("no such theme"));
    }
}
