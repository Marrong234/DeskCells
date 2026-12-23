using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace DesktopZones;

/// <summary>One look of the settings window: colors, and where each part goes, in 96-DPI units from the top left of the window.</summary>
internal sealed record SettingsTheme(string Name, Size Size)
{
    public const string Auto = "Auto";

    // Background, line, card, text, muted text, accent, soft accent, text on accent.
    public required string[] Colors { get; init; }

    // Preview scenery: sky top and bottom, then the hills from back to front.
    public required string[] Scene { get; init; }

    public required double CardRadius { get; init; }
    public double ButtonRadius { get; init; } = 10;

    /// <summary>Zones as tabs in one row, or as a list in a card.</summary>
    public bool Tabs { get; init; }

    public required Rect Zones { get; init; }
    public required Rect Preview { get; init; }
    public required Rect Shape { get; init; }
    public required Rect Label { get; init; }
    public required Rect Edit { get; init; }
    public Rect? Summary { get; init; }
    public Rect? Sample { get; init; }
    public Rect? Note { get; init; }

    public static readonly IReadOnlyList<SettingsTheme> All =
    [
        new("Dock", new(784, 650))
        {
            Colors = ["#F3F6FC", "#DBE2EF", "#FFFFFF", "#152342", "#586987", "#3855E9", "#EAF0FF", "#FFFFFF"],
            Scene = ["#BDD9FF", "#FFF9EB", "#6383DC", "#344F91", "#232F5C"],
            CardRadius = 12,
            Zones = new(420, 62, 344, 250), Preview = new(20, 62, 386, 178), Shape = new(20, 252, 386, 320),
            Label = new(420, 326, 344, 182), Edit = new(420, 530, 344, 42),
        },
        new("Orbit", new(544, 782))
        {
            Colors = ["#101720", "#354456", "#1C2634", "#F6FAFF", "#ABBBCE", "#5EE1C6", "#203F42", "#101720"],
            Scene = ["#314269", "#B595AF", "#496888", "#344F91", "#232F5C"],
            CardRadius = 16, Tabs = true,
            Zones = new(20, 65, 504, 44), Preview = new(20, 116, 504, 192), Shape = new(20, 324, 244, 320),
            Label = new(276, 324, 248, 182), Edit = new(276, 522, 248, 42), Summary = new(276, 580, 248, 64), Note = new(22, 672, 500, 22),
        },
        new("Paper", new(424, 908))
        {
            Colors = ["#F7F3EB", "#DFD8CA", "#FFFDF8", "#2F302B", "#726C60", "#A44324", "#F9E7DA", "#FFFFFF"],
            Scene = ["#FFD4AB", "#FFF9EB", "#C88160", "#854939", "#543433"],
            CardRadius = 5, ButtonRadius = 5, Tabs = true,
            Zones = new(20, 63, 384, 44), Preview = new(20, 113, 384, 138), Shape = new(20, 265, 384, 320),
            Label = new(20, 599, 384, 182), Edit = new(20, 794, 384, 42),
        },
        new("Grove", new(764, 712))
        {
            Colors = ["#EDF5F1", "#D2E5DD", "#FFFFFF", "#123B35", "#526E68", "#00785F", "#D9F4E9", "#FFFFFF"],
            Scene = ["#A9E5DA", "#FFF9EB", "#388F86", "#186559", "#124F4D"],
            CardRadius = 20,
            Zones = new(18, 65, 206, 230), Preview = new(238, 65, 508, 230), Shape = new(18, 309, 358, 320),
            Label = new(390, 309, 356, 182), Edit = new(390, 587, 356, 42), Summary = new(390, 505, 356, 62),
        },
        new("Iris", new(724, 694))
        {
            Colors = ["#F4F1FE", "#E2DCF3", "#FFFFFF", "#2B2251", "#6B6186", "#6941D6", "#EEE8FF", "#FFFFFF"],
            Scene = ["#DBCAFF", "#FFF9EB", "#906BE0", "#6546AF", "#232F5C"],
            CardRadius = 14, Tabs = true,
            Zones = new(20, 64, 684, 44), Preview = new(364, 117, 340, 320), Shape = new(20, 117, 330, 320),
            Label = new(20, 451, 330, 182), Edit = new(386, 574, 296, 42), Sample = new(364, 451, 340, 182),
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

    /// <summary>Fills in the resources that the styles refer to.</summary>
    public void ApplyTo(ResourceDictionary resources)
    {
        string[] keys = ["Back", "Line", "Card", "Ink", "Muted", "Accent", "Soft", "OnAccent"];
        foreach (var (key, color) in keys.Zip(Colors))
            resources[key] = new SolidColorBrush(ZonePainter.Parse(color));
        resources["CardRadius"] = new CornerRadius(CardRadius);
        resources["ButtonRadius"] = new CornerRadius(ButtonRadius);
    }
}
