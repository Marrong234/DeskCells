using System;
using System.Runtime.InteropServices;
using System.Text;

[ComImport, Guid("6d5140c1-7436-11ce-8034-00aa006009fa"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ISvc { [PreserveSig] int QueryService(ref Guid s, ref Guid r, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IBrowser
{
    void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12();
    [PreserveSig] int QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object v);
}
[ComImport, Guid("1af3a467-214f-4298-908e-06b03e0b39f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IFolderView2
{
    void b1(); void b2(); void b3();
    [PreserveSig] int Item(int i, out IntPtr pidl);
    [PreserveSig] int ItemCount(uint f, out int c);
    void b6(); void b7(); void b8();
    [PreserveSig] int GetItemPosition(IntPtr pidl, out Poc.POINT p);
    [PreserveSig] int GetSpacing(ref Poc.POINT p);
    void b11();
    [PreserveSig] int GetAutoArrange();
    void b13();
    [PreserveSig] int SelectAndPositionItems(uint n, [In, MarshalAs(UnmanagedType.LPArray)] IntPtr[] pidls, [In, MarshalAs(UnmanagedType.LPArray)] Poc.POINT[] p, uint flags);
    void c1(); void c2(); void c3(); void c4(); void c5(); void c6(); void c7(); void c8();
    [PreserveSig] int GetCurrentFolderFlags(out uint f);
    void c10(); void c11(); void c12(); void c13(); void c14(); void c15(); void c16(); void c17(); void c18();
    [PreserveSig] int SetViewModeAndIconSize(int mode, int size);
    [PreserveSig] int GetViewModeAndIconSize(out int mode, out int size);
}

public static class Explorer
{
    [StructLayout(LayoutKind.Sequential)] struct UNIQUE { public int Pid; public System.Runtime.InteropServices.ComTypes.FILETIME Start; }
    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmStartSession(out uint h, int f, StringBuilder key);
    [DllImport("rstrtmgr.dll")] static extern int RmRegisterResources(uint h, uint nf, IntPtr f, uint na, [In] UNIQUE[] a, uint ns, IntPtr s);
    [DllImport("rstrtmgr.dll")] static extern int RmShutdown(uint h, uint f, IntPtr cb);
    [DllImport("rstrtmgr.dll")] static extern int RmRestart(uint h, int f, IntPtr cb);
    [DllImport("rstrtmgr.dll")] static extern int RmEndSession(uint h);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetNameFromIDList(IntPtr p, uint n, [MarshalAs(UnmanagedType.LPWStr)] out string s);

    // Graceful: Explorer saves its state before exiting. Never forces.
    public static string Restart(int pid, long start)
    {
        uint s; var r = new StringBuilder(); r.Append("start=" + RmStartSession(out s, 0, new StringBuilder(64)));
        var u = new UNIQUE[1]; u[0].Pid = pid; u[0].Start.dwLowDateTime = (int)(start & 0xFFFFFFFF); u[0].Start.dwHighDateTime = (int)(start >> 32);
        r.Append(" register=" + RmRegisterResources(s, 0, IntPtr.Zero, 1, u, 0, IntPtr.Zero));
        r.Append(" shutdown=" + RmShutdown(s, 0, IntPtr.Zero));
        r.Append(" restart=" + RmRestart(s, 0, IntPtr.Zero));
        RmEndSession(s); return r.ToString();
    }
    // Item identity and position, hashed so no icon names are printed.
    public static string[] Icons()
    {
        dynamic sw = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
        object loc = 0, root = null; int hwnd = 0; object d = sw.FindWindowSW(ref loc, ref root, 8, ref hwnd, 1);
        Guid sid = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), iid = typeof(IBrowser).GUID; object b, v;
        ((ISvc)d).QueryService(ref sid, ref iid, out b); ((IBrowser)b).QueryActiveShellView(out v);
        var f = (IFolderView2)v; int n; f.ItemCount(2, out n); var o = new string[n];
        for (int i = 0; i < n; i++)
        {
            IntPtr p; f.Item(i, out p); Poc.POINT q; f.GetItemPosition(p, out q); string name; SHGetNameFromIDList(p, 0x80028000, out name);
            Marshal.FreeCoTaskMem(p); o[i] = (name ?? "").GetHashCode().ToString("X8") + " " + q.X + "," + q.Y;
        }
        Array.Sort(o); return o;
    }

    // Explorer itself starts the file, like a double click on the desktop.
    public static void Open(string path)
    {
        dynamic sw = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
        object loc = 0, root = null; int hwnd = 0; dynamic d = sw.FindWindowSW(ref loc, ref root, 8, ref hwnd, 1);
        d.Document.Application.ShellExecute(path);
    }
    static IFolderView2 View()
    {
        dynamic sw = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
        object loc = 0, root = null; int hwnd = 0; object d = sw.FindWindowSW(ref loc, ref root, 8, ref hwnd, 1);
        Guid sid = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), iid = typeof(IBrowser).GUID; object b, v;
        ((ISvc)d).QueryService(ref sid, ref iid, out b); ((IBrowser)b).QueryActiveShellView(out v);
        return (IFolderView2)v;
    }
    static string Name(IntPtr p) { string s; SHGetNameFromIDList(p, 0x80028000, out s); return s ?? ""; }
    public static int IconSize() { int m, s; View().GetViewModeAndIconSize(out m, out s); return s; }
    public static int SetIconSize(int size) { return View().SetViewModeAndIconSize(1, size); }
    public static Poc.POINT Spacing() { var p = new Poc.POINT(); View().GetSpacing(ref p); return p; }
    public static uint Flags() { uint f; View().GetCurrentFolderFlags(out f); return f; }
    // "x|y|parsing name" per icon. Contains real file names: keep it out of the repository.
    public static string[] Backup()
    {
        var f = View(); int n; f.ItemCount(2, out n); var o = new string[n];
        for (int i = 0; i < n; i++) { IntPtr p; f.Item(i, out p); Poc.POINT q; f.GetItemPosition(p, out q); o[i] = q.X + "|" + q.Y + "|" + Name(p); Marshal.FreeCoTaskMem(p); }
        return o;
    }
    public static int RestorePositions(string[] saved)
    {
        var want = new System.Collections.Generic.Dictionary<string, Poc.POINT>();
        foreach (var line in saved) { var a = line.Split(new[] { '|' }, 3); var q = new Poc.POINT(); q.X = int.Parse(a[0]); q.Y = int.Parse(a[1]); want[a[2]] = q; }
        var f = View(); int n; f.ItemCount(2, out n);
        var ids = new System.Collections.Generic.List<IntPtr>(); var pts = new System.Collections.Generic.List<Poc.POINT>();
        for (int i = 0; i < n; i++) { IntPtr p; f.Item(i, out p); Poc.POINT q; if (want.TryGetValue(Name(p), out q)) { ids.Add(p); pts.Add(q); } else Marshal.FreeCoTaskMem(p); }
        int hr = f.SelectAndPositionItems((uint)ids.Count, ids.ToArray(), pts.ToArray(), 0x80);
        foreach (var p in ids) Marshal.FreeCoTaskMem(p);
        return hr;
    }
}
