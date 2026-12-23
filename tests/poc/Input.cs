using System;
using System.Runtime.InteropServices;
using System.Threading;

public static class Mouse
{
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Poc.POINT p);
    [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, int d, UIntPtr e);
    [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, uint f, UIntPtr e);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);
    public static void Click(int x, int y, bool right)
    {
        SetCursorPos(x, y); Thread.Sleep(60);
        mouse_event(right ? 8u : 2u, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(30);
        mouse_event(right ? 16u : 4u, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(200);
    }
    // Times the cursor was not where the script had put it: someone else moved the mouse.
    public static int Interference;
    static void Expect(int x, int y) { Poc.POINT p; GetCursorPos(out p); if (Math.Abs(p.X - x) > 1 || Math.Abs(p.Y - y) > 1) Interference++; }
    public static void Down(int x, int y) { SetCursorPos(x, y); Thread.Sleep(60); Expect(x, y); mouse_event(2, 0, 0, 0, UIntPtr.Zero); }
    public static void DragTo(int x0, int y0, int x, int y)
    {
        for (int i = 1; i <= 20; i++) { int cx = x0 + (x - x0) * i / 20, cy = y0 + (y - y0) * i / 20; SetCursorPos(cx, cy); Thread.Sleep(15); Expect(cx, cy); }
        Thread.Sleep(150);
    }
    public static void Up() { mouse_event(4, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(150); }
    public static void Escape() { keybd_event(0x1B, 0, 0, UIntPtr.Zero); keybd_event(0x1B, 0, 2, UIntPtr.Zero); Thread.Sleep(300); }
    public static int Selected()
    {
        IntPtr r, view = Poc.FindWindowEx(Poc.FindWindow("Progman", null), IntPtr.Zero, "SHELLDLL_DefView", null);
        SendMessageTimeout(Poc.FindWindowEx(view, IntPtr.Zero, "SysListView32", null), 0x1032, IntPtr.Zero, IntPtr.Zero, 2, 1000, out r);
        return r.ToInt32();
    }
}
