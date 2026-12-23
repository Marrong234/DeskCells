using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopZones;

/// <summary>Transparent, click-through window kept directly above the desktop window in the Z order.</summary>
internal sealed class OverlayWindow : Window
{
    private static readonly uint TaskbarCreated = PInvoke.RegisterWindowMessage("TaskbarCreated");

    private readonly WINEVENTPROC _onWinEvent; // Keeps the callback alive while the hooks exist.
    private readonly List<UnhookWinEventSafeHandle> _hooks = [];

    private readonly CancellationTokenSource _closed = new();
    private HWND _hwnd;

    public OverlayWindow(List<Zone> zones)
    {
        _onWinEvent = (_, _, _, _, _, _, _) => KeepAboveDesktop();
        Title = "Desktop Zones Overlay";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowActivated = false;
        Focusable = false;
        Content = Zones = new ZoneVisual(zones);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var source = (HwndSource)PresentationSource.FromVisual(this);
        _hwnd = new HWND(source.Handle);

        // TOOLWINDOW keeps it out of the taskbar and Alt+Tab; TRANSPARENT passes mouse input through.
        var style = PInvoke.GetWindowLong(_hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        style |= (int)(WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT |
                       WINDOW_EX_STYLE.WS_EX_NOACTIVATE | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW);
        style &= ~(int)WINDOW_EX_STYLE.WS_EX_APPWINDOW; // Set by WPF; would force a taskbar button.
        PInvoke.SetWindowLong(_hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, style);

        source.AddHook(WndProc);
        CoverPrimaryMonitor();

        // Win+D raises the desktop window above everything else, so follow it when the order changes.
        foreach (var id in new[] { PInvoke.EVENT_SYSTEM_FOREGROUND, PInvoke.EVENT_OBJECT_REORDER })
        {
            _hooks.Add(PInvoke.SetWinEventHook(id, id, null, _onWinEvent, 0, 0,
                PInvoke.WINEVENT_OUTOFCONTEXT | PInvoke.WINEVENT_SKIPOWNPROCESS));
        }

        FollowGrid();
    }

    /// <summary>Polls because the shell has no notification for icon spacing. Off the UI thread in case Explorer hangs.</summary>
    private async void FollowGrid() // async void: an unexpected error must crash visibly, not end the loop silently.
    {
        var reader = new DesktopGridReader();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            do
            {
                // Keep the last known grid while the shell is unavailable.
                if (await Task.Run(reader.TryRead) is { } grid)
                    Zones.Grid = grid;
            }
            while (await timer.WaitForNextTickAsync(_closed.Token));
        }
        catch (OperationCanceledException)
        {
        }
    }

    public ZoneVisual Zones { get; }

    /// <summary>Edit mode takes the mouse; otherwise all input passes through to the desktop.</summary>
    public void SetEditing(bool editing)
    {
        var style = PInvoke.GetWindowLong(_hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        const int transparent = (int)WINDOW_EX_STYLE.WS_EX_TRANSPARENT;
        PInvoke.SetWindowLong(_hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, editing ? style & ~transparent : style | transparent);
        Zones.Editing = editing;
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed.Cancel();
        _hooks.ForEach(h => h.Dispose());
        base.OnClosed(e);
    }

    private void CoverPrimaryMonitor() =>
        PInvoke.SetWindowPos(_hwnd, DesktopInsertAfter(), 0, 0,
            PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CXSCREEN),
            PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_CYSCREEN),
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);

    private void KeepAboveDesktop()
    {
        if (WindowAboveDesktop() == _hwnd)
            return;

        PInvoke.SetWindowPos(_hwnd, DesktopInsertAfter(), 0, 0, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE);
    }

    private static HWND WindowAboveDesktop()
    {
        var desktop = PInvoke.GetShellWindow();
        return desktop.IsNull ? HWND.Null : PInvoke.GetWindow(desktop, GET_WINDOW_CMD.GW_HWNDPREV);
    }

    /// <summary>The insert-after handle that puts this window directly above the desktop, never topmost.</summary>
    private static HWND DesktopInsertAfter()
    {
        if (PInvoke.GetShellWindow().IsNull)
            return HWND.HWND_BOTTOM; // Explorer is not running.

        var above = WindowAboveDesktop();
        var isTopmost = !above.IsNull &&
            (PInvoke.GetWindowLong(above, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE) & (int)WINDOW_EX_STYLE.WS_EX_TOPMOST) != 0;
        return above.IsNull || isTopmost ? HWND.HWND_TOP : above;
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == PInvoke.WM_WINDOWPOSCHANGING)
        {
            var pos = Marshal.PtrToStructure<WINDOWPOS>(lParam);
            if ((pos.flags & SET_WINDOW_POS_FLAGS.SWP_NOZORDER) == 0)
            {
                // Whoever asks for a Z order change, stay directly above the desktop.
                if (WindowAboveDesktop() == _hwnd)
                    pos.flags |= SET_WINDOW_POS_FLAGS.SWP_NOZORDER;
                else
                    pos.hwndInsertAfter = DesktopInsertAfter();
                Marshal.StructureToPtr(pos, lParam, false);
            }
        }
        else if (msg == PInvoke.WM_DPICHANGED)
        {
            Dispatcher.BeginInvoke(CoverPrimaryMonitor); // After WPF has applied its own resize.
        }
        else if (msg == PInvoke.WM_DISPLAYCHANGE || (uint)msg == TaskbarCreated)
        {
            CoverPrimaryMonitor();
        }

        return 0;
    }
}
