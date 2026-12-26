using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace DeskCells;

/// <summary>Loads and saves zones as JSON. A file that cannot be understood is copied aside, never discarded.</summary>
internal sealed class ZoneStore(string path)
{
    private const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Keeps Korean names readable; never embedded in HTML.
    };

    private sealed record ZoneFile(int Version, List<Zone?>? Zones, string? Theme = null, string? Language = null);

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskCells", "zones.json");

    /// <summary>Where the unreadable original was copied by the last <see cref="Load"/>, if any.</summary>
    public string? BackupPath { get; private set; }

    /// <summary>The chosen look of the settings window; null means automatic.</summary>
    public string? Theme { get; set; }

    /// <summary>The chosen language; null follows Windows.</summary>
    public string? Language { get; set; }

    public List<Zone> Load()
    {
        BackupPath = null;
        if (!File.Exists(path))
            return [];

        ZoneFile? file = null;
        try
        {
            file = JsonSerializer.Deserialize<ZoneFile>(File.ReadAllText(path), Options);
        }
        catch (JsonException)
        {
        }

        (Theme, Language) = (file?.Theme, file?.Language);
        var zones = file is { Version: CurrentVersion, Zones: { } all } ? all : null;
        var valid = zones?.OfType<Zone>().Where(z => z.IsValid()).ToList() ?? [];
        if (zones is null || valid.Count != zones.Count)
        {
            BackupPath = $"{path}.{DateTime.Now:yyyyMMdd-HHmmss-fff}.bak";
            File.Copy(path, BackupPath);
        }

        // Saved by an earlier version. The file itself changes with the next save.
        foreach (var zone in valid.Where(z => !LabelFonts.IsAllowed(z.FontFamily)))
            zone.FontFamily = LabelFonts.Default;

        return valid;
    }

    public void Save(IEnumerable<Zone> zones)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Write beside the target and swap, so a crash cannot leave a half-written file.
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new ZoneFile(CurrentVersion, [.. zones], Theme, Language), Options));
        File.Move(temp, path, overwrite: true);
    }
}
