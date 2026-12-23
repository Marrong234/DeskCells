namespace DeskCells.Tests;

public class SettingsThemeTests
{
    [Fact]
    public void EveryThemeHasAllColors() => Assert.All(SettingsTheme.All, theme =>
    {
        Assert.Equal(9, theme.Colors.Length);
        Assert.All(theme.Colors, color => Assert.True(Zone.IsValidColor(color), color));
    });

    [Fact]
    public void UnknownNameFollowsWindows()
    {
        Assert.Equal("Iris", SettingsTheme.Find("Iris").Name);
        Assert.Contains(SettingsTheme.Find(null).Name, new[] { "Dock", "Orbit" });
        Assert.Equal(SettingsTheme.Find(null), SettingsTheme.Find("no such theme"));
    }
}
