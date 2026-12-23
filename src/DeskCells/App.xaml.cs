using System.IO;
using System.Windows;
using Windows.Win32;

namespace DeskCells;

public partial class App : Application
{
    // Exists as long as the first process runs. Setting it asks that process to show its settings.
    private EventWaitHandle? _showSettings;
    private SettingsWindow? _settings;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\DeskCells.ShowSettings", out var first);
        if (!first)
        {
            // Only the process the user just started may take the foreground, so pass that right on.
            PInvoke.AllowSetForegroundWindow(uint.MaxValue); // ASFW_ANY
            _showSettings.Set();
            Shutdown();
            return;
        }

        // --data <file> keeps the PoC check scripts away from the user's own zones.
        var data = Array.IndexOf(e.Args, "--data");
        var store = new ZoneStore(data >= 0 && data + 1 < e.Args.Length ? Path.GetFullPath(e.Args[data + 1]) : ZoneStore.DefaultPath);
        var zones = store.Load();

        var overlay = new OverlayWindow(zones);
        overlay.Show();

        if (store.BackupPath is { } backup)
            MessageBox.Show($"Part of the zone file could not be read. The original was kept here:\n{backup}", "DeskCells");

        void ShowSettings()
        {
            if (_settings is null)
            {
                _settings = new SettingsWindow(overlay, zones, store);
                _settings.Closed += (_, _) => _settings = null;
                _settings.Show();
            }

            if (_settings.WindowState == WindowState.Minimized)
                _settings.WindowState = WindowState.Normal;
            _settings.Activate();
        }

        // --background starts with the borders only.
        if (!e.Args.Contains("--background"))
            ShowSettings();
        ThreadPool.RegisterWaitForSingleObject(_showSettings, (_, _) => Dispatcher.BeginInvoke(ShowSettings), null, Timeout.Infinite, executeOnlyOnce: false);
    }
}
