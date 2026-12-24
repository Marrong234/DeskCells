// Helpers for the PoC check scripts. Compiled by Windows PowerShell's Add-Type, so C# 5 only.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

public static class Poc
{
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public uint Size, Time; }

    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc c, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT l);
    [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, uint f, UIntPtr e);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr c);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int s);

    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    public static int Pid(IntPtr h) { int p; GetWindowThreadProcessId(h, out p); return p; }
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    // One window without what lies on top of it.
    public static Bitmap Picture(IntPtr h)
    {
        RECT r; GetWindowRect(h, out r); var b = new Bitmap(r.R - r.L, r.B - r.T);
        using (var g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); }
        return b;
    }
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint f);
    public static IntPtr Overlay() { return FindWindow(null, "DeskCells Overlay"); }
    public static string Class(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static int IdleMs()
    {
        var l = new LASTINPUT(); l.Size = 8; GetLastInputInfo(ref l);
        return (int)unchecked((uint)Environment.TickCount - l.Time);
    }
    public static void WinD()
    {
        keybd_event(0x5B, 0, 0, UIntPtr.Zero); keybd_event(0x44, 0, 0, UIntPtr.Zero);
        keybd_event(0x44, 0, 2, UIntPtr.Zero); keybd_event(0x5B, 0, 2, UIntPtr.Zero);
    }
    public static string At(int x, int y) { var p = new POINT(); p.X = x; p.Y = y; return Class(WindowFromPoint(p)); }
    public static string Pixel(int x, int y)
    {
        using (var b = new Bitmap(1, 1))
        using (var g = Graphics.FromImage(b)) { g.CopyFromScreen(x, y, 0, 0, b.Size); return b.GetPixel(0, 0).ToArgb().ToString("X8"); }
    }
    // Visible, uncloaked top-level windows from front to back.
    public static string[] ZOrder()
    {
        var o = new List<string>();
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            int cloaked; DwmGetWindowAttribute(h, 14, out cloaked, 4);
            RECT r; GetWindowRect(h, out r);
            if (IsWindowVisible(h) && cloaked == 0 && r.R > r.L && r.B > r.T)
                o.Add(string.Format("{0:X} {1}{2}{3} [{4},{5},{6},{7}]", h.ToInt64(),
                    h == Overlay() ? "OVERLAY" : Class(h), IsIconic(h) ? " minimized" : "",
                    (GetWindowLong(h, -20) & 8) != 0 ? " topmost" : "", r.L, r.T, r.R, r.B));
            return true;
        }, IntPtr.Zero);
        return o.ToArray();
    }

    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c);
    static List<IntPtr> opened = new List<IntPtr>();
    public static void RememberOpenWindows()
    {
        opened.Clear();
        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            int cloaked; DwmGetWindowAttribute(h, 14, out cloaked, 4);
            string c = Class(h);
            if (IsWindowVisible(h) && cloaked == 0 && !IsIconic(h) && h != Overlay() && c != "Progman" && c != "WorkerW" && c != "Shell_TrayWnd")
                opened.Add(h);
            return true;
        }, IntPtr.Zero);
    }
    // Back to front, so the original stacking order comes back.
    public static int ReopenWindows()
    {
        int n = 0;
        for (int i = opened.Count - 1; i >= 0; i--)
            if (IsIconic(opened[i])) { ShowWindowAsync(opened[i], 9); System.Threading.Thread.Sleep(300); n++; }
        return n;
    }
    public static bool WaitForIdle(int idleMs, int timeoutMs)
    {
        var w = System.Diagnostics.Stopwatch.StartNew();
        while (IdleMs() < idleMs) { if (w.ElapsedMilliseconds > timeoutMs) return false; System.Threading.Thread.Sleep(200); }
        return true;
    }

    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SetScale(uint a, int steps, IntPtr p, uint f);
    // Undocumented (0x9F), test scripts only. Steps from the recommended scale; on this PC 0/1/2 = 100/125/150%.
    public static bool SetScaleSteps(int steps) { return SetScale(0x9F, steps, IntPtr.Zero, 1); }

    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint f);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int t, out uint x, out uint y);
    // The desktop window keeps reporting 96 after a scale change, so ask the monitor.
    public static uint MonitorDpi() { uint x, y; GetDpiForMonitor(MonitorFromPoint(new POINT(), 1), 0, out x, out y); return x; }
}
