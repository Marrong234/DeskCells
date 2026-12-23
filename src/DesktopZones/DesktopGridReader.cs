using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.Com;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.Shell.Common;

namespace DesktopZones;

/// <summary>Reads the icon grid of the primary monitor from the shell. Never changes anything.</summary>
internal sealed class DesktopGridReader
{
    private static readonly Guid SidTopLevelBrowser = new("4C96BE40-915C-11CF-99D3-00AA004AE837");

    // Reading every icon position is the expensive part. Do it while Windows settles after a change, then only now and then.
    private const int SettlingReads = 5, RefreshInterval = 10;

    private (System.Drawing.Point Spacing, uint Dpi, RECT WorkArea) _layout;
    private DesktopGrid _grid;
    private int _readsSinceChange;

    /// <summary>Returns null while the shell cannot be read, for example during an Explorer restart.</summary>
    public DesktopGrid? TryRead()
    {
        // Release every shell object after each read. Holding the view keeps Explorer from exiting and,
        // after a restart, would keep answering for the old desktop.
        var held = new List<object>();
        try
        {
            return OpenDesktopView(held) is { } view ? Read(view) : null;
        }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            return null;
        }
        finally
        {
            held.Reverse();
            held.ForEach(o => Marshal.FinalReleaseComObject(o));
        }
    }

    private unsafe DesktopGrid? Read(IFolderView2 view)
    {
        var monitor = PInvoke.MonitorFromPoint(default, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
        var info = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        if (!PInvoke.GetMonitorInfo(monitor, ref info) ||
            PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpi, out _).Failed)
            return null;

        System.Drawing.Point spacing = default;
        view.GetSpacing(&spacing);
        if (spacing.X <= 0 || spacing.Y <= 0)
            return null;

        var layout = (spacing, dpi, info.rcWork);
        _readsSinceChange = layout.Equals(_layout) ? _readsSinceChange + 1 : 0;
        if (_readsSinceChange > SettlingReads && _readsSinceChange % RefreshInterval != 0)
            return _grid;

        view.ItemCount(_SVGIO.SVGIO_ALLVIEW, out var count);
        var xs = new List<int>(count);
        var ys = new List<int>(count);
        for (var i = 0; i < count; i++)
        {
            ITEMIDLIST* item = null;
            try
            {
                view.Item(i, &item);
                System.Drawing.Point position;
                view.GetItemPosition(item, &position);
                xs.Add(position.X);
                ys.Add(position.Y);
            }
            finally
            {
                Marshal.FreeCoTaskMem((nint)item);
            }
        }

        _layout = layout; // Only after every read succeeded, so a failed attempt is repeated in full.
        var scale = dpi / 96.0;
        return _grid = new DesktopGrid(info.rcWork.left, info.rcWork.top,
            DesktopGrid.FitCellSize(spacing.X, scale, xs), DesktopGrid.FitCellSize(spacing.Y, scale, ys));
    }

    private static unsafe IFolderView2? OpenDesktopView(List<object> held)
    {
        T Hold<T>(T o) where T : class
        {
            held.Add(o);
            return o;
        }

        var windows = Hold((IShellWindows)new ShellWindows());
        object location = 0, root = null!;
        var desktop = windows.FindWindowSW(in location, in root, ShellWindowTypeConstants.SWC_DESKTOP, out _,
            ShellWindowFindWindowOptions.SWFO_NEEDDISPATCH);
        if (desktop is null)
            return null; // Explorer is starting: success is reported without a desktop.
        Hold(desktop);

        Guid service = SidTopLevelBrowser, iid = typeof(IShellBrowser).GUID;
        ((Windows.Win32.System.Com.IServiceProvider)desktop).QueryService(&service, &iid, out var pointer);
        object browser;
        try
        {
            browser = Hold(Marshal.GetObjectForIUnknown((nint)pointer));
        }
        finally
        {
            Marshal.Release((nint)pointer);
        }

        ((IShellBrowser)browser).QueryActiveShellView(out var view);
        return view is null ? null : (IFolderView2)Hold(view);
    }
}
