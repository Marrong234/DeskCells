using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace DeskCells;

/// <summary>Colors of the settings window. The layout is the same for all of them.</summary>
internal sealed record SettingsTheme(string Name)
{
    public const string Auto = "Auto";

    // Background, line, card, text, muted text, accent, soft accent, text on accent, edge of input fields.
    public required string[] Colors { get; init; }

    public static readonly IReadOnlyList<SettingsTheme> All =
    [
        new("Dock")
        {
            Colors = ["#F3F6FC", "#DBE2EF", "#FFFFFF", "#152342", "#586987", "#3855E9", "#EAF0FF", "#FFFFFF", "#7E8CA4"],
        },
        new("Orbit")
        {
            Colors = ["#101720", "#354456", "#1C2634", "#F6FAFF", "#ABBBCE", "#5EE1C6", "#203F42", "#101720", "#667281"],
        },
        new("Paper")
        {
            Colors = ["#F7F3EB", "#DFD8CA", "#FFFDF8", "#2F302B", "#726C60", "#A44324", "#F9E7DA", "#FFFFFF", "#8F897E"],
        },
        new("Grove")
        {
            Colors = ["#EDF5F1", "#D2E5DD", "#FFFFFF", "#123B35", "#526E68", "#00785F", "#D9F4E9", "#FFFFFF", "#788F8A"],
        },
        new("Iris")
        {
            Colors = ["#F4F1FE", "#E2DCF3", "#FFFFFF", "#2B2251", "#6B6186", "#6941D6", "#EEE8FF", "#FFFFFF", "#8D84A3"],
        },
    ];

    /// <summary>Automatic, or a name this version does not know, follows the Windows light or dark setting.</summary>
    public static SettingsTheme Find(string? name) =>
        All.FirstOrDefault(t => t.Name == name) ?? All.First(t => t.Name == (WindowsIsDark() ? "Orbit" : "Dock"));

    private static bool WindowsIsDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is 0;
    }

    /// <summary>Fills in the brushes that the styles refer to.</summary>
    public void ApplyTo(ResourceDictionary resources)
    {
        string[] keys = ["Back", "Line", "Card", "Ink", "Muted", "Accent", "Soft", "OnAccent", "Edge"];
        foreach (var (key, color) in keys.Zip(Colors))
            resources[key] = new SolidColorBrush(ZonePainter.Parse(color));
    }
}
