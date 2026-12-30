// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Moonbar
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left, Top, Right, Bottom;
        public int W { get { return Right - Left; } }
        public int H { get { return Bottom - Top; } }
        public RECT(int l, int t, int r, int b) { Left = l; Top = t; Right = r; Bottom = b; }
    }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA
    {
        public int cbSize; public IntPtr hWnd; public int uCallbackMessage; public int uEdge; public RECT rc; public IntPtr lParam;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX
    {
        public int cbSize; public RECT rcMonitor; public RECT rcWork; public int dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFO
    {
        public int biSize, biWidth, biHeight; public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        public int c0, c1, c2, c3;
    }

    [StructLayout(LayoutKind.Sequential)] public struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }
    [StructLayout(LayoutKind.Sequential)] public struct KBDLL { public int vkCode, scanCode, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential, Pack = 4)] public struct PROPERTYKEY { public Guid fmtid; public int pid; }
    [StructLayout(LayoutKind.Sequential)] public struct PROPVARIANT { public ushort vt; public ushort r1, r2, r3; public IntPtr p; public IntPtr p2; }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(out int c);
        void GetAt(int i, out PROPERTYKEY k);
        [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
        void SetValue(ref PROPERTYKEY k, ref PROPVARIANT v);
        void Commit();
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr hbm); }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string path);
        [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, out IntPtr path);
        void GetMonitorDevicePathAt(uint i, out IntPtr id);
        void GetMonitorDevicePathCount(out uint count);
        [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out RECT r);
        void SetBackgroundColor(uint color);
        void GetBackgroundColor(out uint color);
        void SetPosition(int position);
        void GetPosition(out int position);
    }
    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class DesktopWallpaperClass { }

    static class N
    {
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        public delegate bool MonProc(IntPtr m, IntPtr dc, ref RECT r, IntPtr l);
        public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
        public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

        [DllImport("user32")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonProc p, IntPtr l);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFOEX i);
        [DllImport("user32")] public static extern IntPtr MonitorFromWindow(IntPtr h, int f);
        [DllImport("shcore")] public static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32")] public static extern bool ShowWindow(IntPtr h, int c);
        [DllImport("user32")] public static extern bool ShowWindowAsync(IntPtr h, int c);
        [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] public static extern IntPtr GetWindow(IntPtr h, int c);
        [DllImport("user32")] public static extern IntPtr GetLastActivePopup(IntPtr h);
        [DllImport("user32")] public static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint f);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, ref COPYDATASTRUCT l);
        [DllImport("user32")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, string l, int f, int t, out IntPtr r);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
        [DllImport("user32")] public static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, WinEventProc p, uint pid, uint tid, uint f);
        [DllImport("user32")] public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr m, uint t);
        [DllImport("user32")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32")] public static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
        [DllImport("user32")] public static extern void keybd_event(byte vk, byte scan, uint f, IntPtr extra);
        [DllImport("user32")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32")] public static extern bool LockWorkStation();
        [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);
        [DllImport("kernel32")] public static extern IntPtr OpenProcess(int a, bool i, uint pid);
        [DllImport("kernel32")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder s, ref int n);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr h, ref int n, StringBuilder s);
        [DllImport("shell32")] public static extern IntPtr SHAppBarMessage(int m, ref APPBARDATA d);
        [DllImport("shell32")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IPropertyStore s);
        [DllImport("shell32", CharSet = CharSet.Unicode)]
        public static extern int SHCreateItemFromParsingName(string path, IntPtr bc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory f);
        [DllImport("ole32")] public static extern int PropVariantClear(ref PROPVARIANT v);
        [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int s);
        [DllImport("dwmapi")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        [DllImport("gdi32")] public static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32")] public static extern int GetDIBits(IntPtr dc, IntPtr bmp, int start, int lines, byte[] bits, ref BITMAPINFO bi, int usage);
        [DllImport("user32")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32")] public static extern bool SetWindowDisplayAffinity(IntPtr h, int a);
        [DllImport("dwmapi")] public static extern int DwmFlush();
        [DllImport("user32")] public static extern short GetAsyncKeyState(int k);
        [DllImport("user32")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32")] public static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
        [DllImport("gdi32")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32")] public static extern int SetStretchBltMode(IntPtr dc, int m);
        [DllImport("gdi32")] public static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, int rop);
        [DllImport("powrprof")] public static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
        [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern int SetCurrentProcessExplicitAppUserModelID(string id);

        public const uint NOSIZE = 1, NOMOVE = 2, NOZORDER = 4, NOACTIVATE = 0x10, SHOWWINDOW = 0x40;
        public static readonly IntPtr TOPMOST = new IntPtr(-1);

        public static string Class(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
        public static string Title(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }

        public static string ProcessPath(uint pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return "";
            try { var s = new StringBuilder(1024); int n = 1024; return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : ""; }
            finally { CloseHandle(h); }
        }
        public static string ProcessAumid(uint pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return "";
            try { var s = new StringBuilder(256); int n = 256; return GetApplicationUserModelId(h, ref n, s) == 0 ? s.ToString() : ""; }
            finally { CloseHandle(h); }
        }
        public static string WindowAumid(IntPtr hwnd) { return WindowText(hwnd, 5); }
        /// What a window tells the taskbar about itself: 2 how to start it again, 4 its name, 5 its id.
        public static string WindowText(IntPtr hwnd, int which)
        {
            try
            {
                Guid iid = typeof(IPropertyStore).GUID; IPropertyStore st;
                if (SHGetPropertyStoreForWindow(hwnd, ref iid, out st) != 0 || st == null) return "";
                var k = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = which };
                PROPVARIANT v; string r = "";
                if (st.GetValue(ref k, out v) == 0) { if (v.vt == 31) r = Marshal.PtrToStringUni(v.p) ?? ""; PropVariantClear(ref v); }
                Marshal.ReleaseComObject(st);
                return r;
            }
            catch { return ""; }
        }
        [DllImport("user32")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32")] public static extern IntPtr GetParent(IntPtr h);
        [DllImport("user32")] public static extern void mouse_event(uint f, int x, int y, int d, IntPtr extra);
        public static void Keys(params byte[] vks)
        {
            foreach (var k in vks) keybd_event(k, 0, 0, IntPtr.Zero);
            for (int i = vks.Length - 1; i >= 0; i--) keybd_event(vks[i], 0, 2, IntPtr.Zero);
        }
    }

    public class Mon
    {
        public IntPtr Handle; public RECT Rc, Work; public bool Primary; public double Dpi; public string Name;
        public static System.Collections.Generic.List<Mon> All()
        {
            var l = new System.Collections.Generic.List<Mon>();
            N.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr dc, ref RECT r, IntPtr p)
            {
                var i = new MONITORINFOEX(); i.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
                N.GetMonitorInfo(m, ref i);
                uint x, y; if (N.GetDpiForMonitor(m, 0, out x, out y) != 0) x = 96;
                l.Add(new Mon { Handle = m, Rc = i.rcMonitor, Work = i.rcWork, Primary = (i.dwFlags & 1) != 0, Dpi = x / 96.0, Name = i.szDevice });
                return true;
            }, IntPtr.Zero);
            if (Demo.On && l.Count > 0) { var one = Demo.Screen(l[0]); l.Clear(); l.Add(one); }
            return l;
        }
        public static string Signature()
        {
            var s = new StringBuilder();
            foreach (var m in All()) s.Append(m.Name).Append(m.Rc.Left).Append(',').Append(m.Rc.Top).Append(',').Append(m.Rc.W).Append('x').Append(m.Rc.H).Append('@').Append(m.Dpi).Append(m.Primary).Append(';');
            return s.ToString();
        }
    }
}
