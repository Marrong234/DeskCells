using System.Windows;

namespace DesktopZones;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        new OverlayWindow().Show();
    }
}
