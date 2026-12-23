using System.IO;
using System.Windows;

namespace DesktopZones;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // --data <file> keeps the PoC check scripts away from the user's own zones.
        var data = Array.IndexOf(e.Args, "--data");
        var store = new ZoneStore(data >= 0 && data + 1 < e.Args.Length ? Path.GetFullPath(e.Args[data + 1]) : ZoneStore.DefaultPath);
        var zones = store.Load();

        var overlay = new OverlayWindow(zones);
        overlay.Show();

        if (store.BackupPath is { } backup)
            MessageBox.Show($"구역 파일에 읽을 수 없는 내용이 있습니다. 원본은 여기에 보관했습니다.\n{backup}", "Desktop Zones");

        // Until PoC 6 adds the shortcut, settings open with --settings or when there is nothing to show.
        if (zones.Count == 0 || e.Args.Contains("--settings"))
            new SettingsWindow(overlay, zones, () => store.Save(zones)).Show();
    }
}
