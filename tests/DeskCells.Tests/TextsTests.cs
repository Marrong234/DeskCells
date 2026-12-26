using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;

namespace DeskCells.Tests;

public class TextsTests
{
    [Fact]
    public void EveryTextIsTranslated() => Assert.All(Texts.All, text =>
    {
        var (english, korean) = text.Value;
        Assert.False(string.IsNullOrWhiteSpace(english) || string.IsNullOrWhiteSpace(korean));
        Assert.Equal(Placeholders(english), Placeholders(korean));
        Assert.Equal(english.Count(c => c == '\n'), korean.Count(c => c == '\n'));
    });

    /// <summary>A misspelled key would only show as an empty control.</summary>
    [Fact]
    public void EveryTextInTheWindowExists()
    {
        var used = Directory.GetFiles(SourceFolder(), "*.xaml").Concat(Directory.GetFiles(SourceFolder(), "*.xaml.cs"))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"(?<=DynamicResource |"")T\.(\w+)")).Select(m => m.Groups[1].Value).ToHashSet();
        Assert.NotEmpty(used);
        Assert.Empty(used.Except(Texts.All.Keys));
    }

    [Fact]
    public void EveryBorderStyleHasAName() => Assert.All(BorderStyle.All, s => Assert.Contains("Style." + s.Name, Texts.All.Keys));

    [Fact]
    public void ChangesTheLanguage()
    {
        var resources = new ResourceDictionary();
        Texts.Use(Texts.Korean, resources);
        Assert.Equal(("새 구역", "구역 3"), ((string)resources["T.NewZone"], Texts.Get("NewName", 3)));
        Texts.Use(Texts.English, resources);
        Assert.Equal(("New zone", "Zone 3"), ((string)resources["T.NewZone"], Texts.Get("NewName", 3)));
        Assert.Contains(Texts.Find("from a newer version"), Texts.Languages.Select(l => l.Key));
    }

    private static List<string> Placeholders(string text) => [.. Regex.Matches(text, @"\{\d\}").Select(m => m.Value).Order()];

    private static string SourceFolder([CallerFilePath] string path = "") =>
        Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "src", "DeskCells");
}
