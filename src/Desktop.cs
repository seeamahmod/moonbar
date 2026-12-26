// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Threading;

namespace Moonbar
{
    /// Catches right-clicks on the empty desktop so the themed menu can open there. Clicks on icons, and
    /// everywhere else, are passed on untouched.
    static class DesktopClicks
    {
        static readonly IntPtr Ours = (IntPtr)0x4D42; static N.HookProc proc; static IntPtr hook; static bool eating;
        [StructLayout(LayoutKind.Sequential)] struct MS { public POINT pt; public int data, flags, time; public IntPtr extra; }

        public static void Start()
        {
            if (proc != null) return;
            // On its own thread, so a busy interface can never make the pointer lag.
            var t = new Thread(delegate() { proc = Hook; hook = N.SetWindowsHookEx(14, proc, N.GetModuleHandle(null), 0); Dispatcher.Run(); }); t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        static bool OnDesktop(POINT p)
        {
            var h = N.WindowFromPoint(p); var c = N.Class(h); if (c == "SysListView32") { h = N.GetParent(h); c = N.Class(h); } if (c != "SHELLDLL_DefView") return false; c = N.Class(N.GetParent(h)); return c == "Progman" || c == "WorkerW";
        }
        static IntPtr Hook(int code, IntPtr w, IntPtr l)
        {
            int m = (int)w;
            if (code >= 0 && (m == 0x204 || m == 0x205) && Store.S.DesktopMenu)
            {
                var d = (MS)Marshal.PtrToStructure(l, typeof(MS));
                if (d.extra != Ours)
                {
                    if (m == 0x204) { eating = OnDesktop(d.pt); if (eating) return (IntPtr)1; }
                    else if (eating) { eating = false; var p = d.pt; ThreadPool.QueueUserWorkItem(delegate { Decide(p); }); return (IntPtr)1; }
                }
            }
            return N.CallNextHookEx(hook, code, w, l);
        }
        static void Decide(POINT p)
        {
            bool icon = false;
            try { var e = AutomationElement.FromPoint(new System.Windows.Point(p.X, p.Y)); for (int i = 0; i < 3 && e != null && !icon; i++) { icon = e.Current.ControlType == ControlType.ListItem; e = TreeWalker.ControlViewWalker.GetParent(e); } }
            catch (Exception) { icon = true; } // unsure: let Windows show its own menu
            if (icon) Native(); else App.Ui(delegate { Panels.Desktop(p); });
        }
        /// Replays the click for Windows.
        public static void Native() { N.mouse_event(8, 0, 0, 0, Ours); N.mouse_event(16, 0, 0, 0, Ours); }
    }

    static partial class Panels
    {
        static IntPtr View()
        {
            var v = N.FindWindowEx(N.FindWindow("Progman", null), IntPtr.Zero, "SHELLDLL_DefView", null); IntPtr w = IntPtr.Zero;
            while (v == IntPtr.Zero && (w = N.FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero) v = N.FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null); return v;
        }
        static void Cmd(int id) { N.PostMessage(View(), 0x111, (IntPtr)id, IntPtr.Zero); }
        /// The desktop's folder view, for icon size and sort order.
        static void Folder(Action<dynamic> f)
        {
            try { dynamic sw = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))); int h = 0; object a = 0, b = null; dynamic d = sw.FindWindowSW(ref a, ref b, 8, ref h, 1); f(d.Document); }
            catch (Exception e) { Store.Log("desktop view: " + e.Message); }
        }
        static MI Sub(string icon, string text, Action a) { var i = It(icon, text, a); i.More = true; return i; }
        static string Unused(string name, string ext) { var d = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); var p = Path.Combine(d, name + ext); for (int i = 2; File.Exists(p) || Directory.Exists(p); i++) p = Path.Combine(d, name + " (" + i + ")" + ext); return p; }

        public static void Desktop(POINT p)
        {
            var b = App.BarAtMouse(); foreach (var x in App.Bars) if (!x.Menu && p.X >= x.Mon.Rc.Left && p.X < x.Mon.Rc.Right && p.Y >= x.Mon.Rc.Top && p.Y < x.Mon.Rc.Bottom) b = x; if (b == null) { DesktopClicks.Native(); return; }
            var desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); Action<string, MI[]> sub = (k, l) => Menu(b, null, "desk-" + k, l, 220, p); Func<string, Action> sort = c => delegate { Folder(d => d.SortColumns = "prop:" + c + ";"); }; Func<int, Action> size = n => delegate { Folder(d => d.IconSize = n); };
            Flyout.CloseAny(); Menu(b, null, "desktop", new[] {
                Sub("grid-2", "View", delegate { sub("view", new[] { It("grid-2", "Large icons", size(96)), It("grid-layout", "Medium icons", size(48)), It("grid-layout", "Small icons", size(32)), Line(), It("eye-slash", "Show or hide icons", delegate { Cmd(0x7402); }) }); }),
                Sub("arrow-down", "Sort by", delegate { sub("sort", new[] { It("arrow-down", "Name", sort("System.ItemNameDisplay")), It("hard-drive", "Size", sort("-System.Size")), It("layers", "Type", sort("System.ItemTypeText")), It("clock", "Date modified", sort("-System.DateModified")) }); }),
                It("refresh", "Refresh", delegate { Cmd(0x7103); }), Line(),
                Sub("plus", "New", delegate { sub("new", new[] { It("folder", "Folder", delegate { Directory.CreateDirectory(Unused("New folder", "")); }), It("copy", "Text document", delegate { File.WriteAllText(Unused("New text document", ".txt"), ""); }) }); }), Line(),
                It("monitor", "Display settings", delegate { AppTracker.Launch("ms-settings:display"); }), It("paintbrush", "Personalise", delegate { AppTracker.Launch("ms-settings:personalization"); }), It("color-palette-2", "Moonbar themes", delegate { App.OpenSettings(); }), Line(),
                It("window", "Open in Terminal", delegate { if (!AppTracker.Launch("wt.exe", "-d \"" + desk + "\"")) AppTracker.Launch("powershell.exe", "-NoExit -Command Set-Location '" + desk.Replace("'", "''") + "'"); }), It("chevron-right", "Show more options", delegate { Later(150, DesktopClicks.Native); }) }, 236, p);
        }
    }
}
