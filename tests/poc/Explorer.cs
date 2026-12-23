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
[ComImport, Guid("cde725b0-ccc9-4519-917e-325d72fab4ce"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IFolderView
{
    void b1(); void b2(); void b3();
    [PreserveSig] int Item(int i, out IntPtr pidl);
    [PreserveSig] int ItemCount(uint f, out int c);
    void b6(); void b7(); void b8();
    [PreserveSig] int GetItemPosition(IntPtr pidl, out Poc.POINT p);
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
        var f = (IFolderView)v; int n; f.ItemCount(2, out n); var o = new string[n];
        for (int i = 0; i < n; i++)
        {
            IntPtr p; f.Item(i, out p); Poc.POINT q; f.GetItemPosition(p, out q); string name; SHGetNameFromIDList(p, 0x80028000, out name);
            Marshal.FreeCoTaskMem(p); o[i] = (name ?? "").GetHashCode().ToString("X8") + " " + q.X + "," + q.Y;
        }
        Array.Sort(o); return o;
    }
}
