// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moonbar
{
    public class TrayIcon { public IntPtr Wnd; public int Id, Msg, Ver; public Guid G; public string Tip = "", App = "", Exe = ""; public ImageSource Img; public bool Hidden, Promoted, Found, Known; public uint Pid; public string Key { get { var f = Path.GetFileName(Exe).ToLowerInvariant(); return f == "explorer.exe" ? f + G : f; } } public string Label { get { return Tip != "" ? Tip : App; } } }

    /// Learns which icons other apps put in the Windows tray. Apps deliver them to the first window of class
    /// Shell_TrayWnd, so an invisible one stands in front, notes each message and hands it on to the real taskbar.
    static class Tray
    {
        delegate IntPtr WndProc(IntPtr h, int m, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct WNDCLASS { public int style; public WndProc proc; public int a, b; public IntPtr inst, icon, cursor, brush; public string menu, name; }
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public int m; public IntPtr w, l; public int t; public POINT p; }
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern ushort RegisterClass(ref WNDCLASS c);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex, string c, string n, int st, int x, int y, int w, int h, IntPtr p, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32")] static extern int GetMessage(out MSG m, IntPtr h, int a, int b);
        [DllImport("user32")] static extern IntPtr DispatchMessage(ref MSG m);
        [DllImport("user32")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, int ms, IntPtr p);
        [DllImport("user32")] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, int f, int t, out IntPtr r);
        [DllImport("user32")] static extern bool SendNotifyMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string n, IntPtr v);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string n);
        [DllImport("user32")] static extern bool ChangeWindowMessageFilterEx(IntPtr h, int m, int a, IntPtr s);
        [DllImport("user32")] static extern bool AllowSetForegroundWindow(uint pid);

        [StructLayout(LayoutKind.Sequential)] struct ICONID { public int cb; public IntPtr wnd; public int id; public Guid g; }
        [DllImport("shell32")] static extern int Shell_NotifyIconGetRect(ref ICONID i, out RECT r);

        static readonly List<TrayIcon> icons = new List<TrayIcon>(); static readonly Dictionary<IntPtr, ImageSource> overlays = new Dictionary<IntPtr, ImageSource>();
        static WndProc trayProc, bandProc; static IntPtr tray, band; static bool started; static DateTime asked;
        public static int Version;
        /// True just after we asked every app to add its icon again, so our own request isn't mistaken for an Explorer restart.
        public static bool Asking { get { return (DateTime.UtcNow - asked).TotalSeconds < 2; } }

        /// The taskbar Windows made, never our stand-in.
        public static IntPtr Real()
        {
            IntPtr h = IntPtr.Zero; uint me = (uint)Process.GetCurrentProcess().Id, pid;
            while ((h = N.FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero) { N.GetWindowThreadProcessId(h, out pid); if (pid != me) return h; }
            return IntPtr.Zero;
        }
        public static void Start()
        {
            if (started) return; started = true; var t = new Thread(Loop) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        static void Loop()
        {
            try
            {
                while (Real() == IntPtr.Zero) Thread.Sleep(250); // at sign-in Explorer has to make its own first
                var inst = N.GetModuleHandle(null); trayProc = OnTray; bandProc = OnBand;
                var c = new WNDCLASS { proc = trayProc, inst = inst, name = "Shell_TrayWnd" }; RegisterClass(ref c); var d = new WNDCLASS { proc = bandProc, inst = inst, name = "MoonbarBand" }; RegisterClass(ref d);
                RECT r; N.GetWindowRect(Real(), out r); const int pop = unchecked((int)0x80000000), ex = 0x08000088; // no activate, tool window, topmost; never shown
                band = CreateWindowEx(ex, "MoonbarBand", "", pop, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero); tray = CreateWindowEx(ex, "Shell_TrayWnd", "", pop, r.Left, r.Top, r.W, r.H, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
                if (tray == IntPtr.Zero) { Store.Log("tray window was refused"); return; }
                ChangeWindowMessageFilterEx(tray, 0x4A, 1, IntPtr.Zero); foreach (var m in new[] { 64, 65, 79, 85 }) ChangeWindowMessageFilterEx(band, 0x400 + m, 1, IntPtr.Zero);
                SetProp(tray, "TaskbandHWND", band); Raise(); SetTimer(tray, (IntPtr)1, 500, IntPtr.Zero);
                ReadChoices(); Ask(); ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(3000); Find(); });
                MSG q; while (GetMessage(out q, IntPtr.Zero, 0, 0) > 0) DispatchMessage(ref q);
            }
            catch (Exception e) { Store.Log(e); }
        }
        /// Every app that hears this puts its icon in the tray again, this time through our stand-in.
        static void Ask() { asked = DateTime.UtcNow; SendNotifyMessage((IntPtr)0xFFFF, N.RegisterWindowMessage("TaskbarCreated"), IntPtr.Zero, IntPtr.Zero); }
        static int again, finding;
        /// Some icons never reach us: apps running with system rights, such as NVIDIA's, cannot hear that request, and a busy app may miss it.
        /// Windows keeps a list of every icon it has ever shown and can say whether one is in its tray now, so the missing ones are added from there.
        public static void Find()
        {
            if (App.Preview || tray == IntPtr.Zero || Interlocked.Exchange(ref finding, 1) == 1) return;
            try
            {
                List<Choice> known; List<TrayIcon> had; lock (icons) { known = choices; had = icons.ToList(); } bool changed = false;
                foreach (var i in had.Where(x => x.Found && !There(x.Wnd, x.Id, x.G))) lock (icons) changed |= icons.Remove(i);
                var have = new HashSet<string>(had.Select(x => x.Exe), StringComparer.OrdinalIgnoreCase); Dictionary<uint, List<IntPtr>> wins = null; int added = 0; var running = new Dictionary<string, List<uint>>(StringComparer.OrdinalIgnoreCase); foreach (var p in Process.GetProcesses()) using (p) { List<uint> l; if (!running.TryGetValue(p.ProcessName, out l)) running[p.ProcessName] = l = new List<uint>(); l.Add((uint)p.Id); }
                foreach (var app in known.Where(c => c.Exe != "" && !have.Contains(c.Exe) && !c.Exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)).GroupBy(c => c.Exe, StringComparer.OrdinalIgnoreCase))
                {
                    List<uint> pids; if (!running.TryGetValue(Path.GetFileNameWithoutExtension(app.Key), out pids)) continue; pids = pids.Where(p => { var at = N.ProcessPath(p); return at == "" || string.Equals(at, app.Key, StringComparison.OrdinalIgnoreCase); }).ToList(); // protected processes keep their path to themselves
                    if (pids.Count == 0) continue; if (wins == null) wins = Windows();
                    foreach (var c in app)
                    {
                        IntPtr at = IntPtr.Zero; uint pid = 0; foreach (var p in pids) { List<IntPtr> l; if (at != IntPtr.Zero || !wins.TryGetValue(p, out l)) continue; at = c.G != Guid.Empty ? There(l[0], 0, c.G) ? l[0] : at : l.FirstOrDefault(h => There(h, c.Id, Guid.Empty)); pid = p; }
                        if (at == IntPtr.Zero) continue; var i = new TrayIcon { Found = true, Wnd = at, Id = Math.Max(0, c.Id), G = c.G, Pid = pid, Exe = c.Exe, App = NameOf(c.Exe), Tip = c.Tip, Img = Snapshot(c.Name) ?? Icons.App(c.Exe, false) }; Recall(i);
                        lock (icons) { if (icons.Any(x => string.Equals(x.Exe, c.Exe, StringComparison.OrdinalIgnoreCase) || (x.Found && x.Pid == pid))) break; // Windows may still list an older copy of the same program
                            i.Promoted = IsPromoted(i); icons.Add(i); } changed = true; added++; break;
                    }
                }
                if (changed) { lock (icons) Version++; App.Ui(App.Changed); }
                if (added > 2 && again++ < 3) Ask(); // that many at once means the request itself was missed; an answer also makes them clickable
            }
            catch (Exception e) { Store.Log(e); }
            finally { finding = 0; }
        }
        static bool There(IntPtr wnd, int id, Guid g) { var i = new ICONID { wnd = wnd, id = id, g = g }; i.cb = Marshal.SizeOf(i); RECT r; return Shell_NotifyIconGetRect(ref i, out r) == 0; }
        static Dictionary<uint, List<IntPtr>> Windows()
        {
            var d = new Dictionary<uint, List<IntPtr>>(); Action<IntPtr> add = h => { uint p; N.GetWindowThreadProcessId(h, out p); List<IntPtr> l; if (!d.TryGetValue(p, out l)) d[p] = l = new List<IntPtr>(); l.Add(h); };
            N.EnumWindows(delegate(IntPtr h, IntPtr x) { add(h); return true; }, IntPtr.Zero); IntPtr m = IntPtr.Zero; while ((m = N.FindWindowEx((IntPtr)(-3), m, null, null)) != IntPtr.Zero) add(m); return d;
        }
        static ImageSource Snapshot(string name) { try { byte[] b; using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings\" + name)) b = k == null ? null : k.GetValue("IconSnapshot") as byte[]; if (b == null || b.Length < 8) return null; var f = BitmapFrame.Create(new MemoryStream(b), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); f.Freeze(); return f; } catch { return null; } }
        static readonly object way = new object(); static volatile bool aside;
        /// Calls that must reach the real taskbar, such as reserving screen space. Windows looks the taskbar up by name and hands
        /// it memory only that process can open, so passing these on does not work: our stand-in steps behind it for the call.
        public static IntPtr AppBar(int msg, ref APPBARDATA d)
        {
            lock (way)
            {
                aside = true; try { if (tray != IntPtr.Zero) N.SetWindowPos(tray, new IntPtr(1), 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE); return N.SHAppBarMessage(msg, ref d); }
                finally { aside = false; if (tray != IntPtr.Zero) Raise(); }
            }
        }
        static void Raise() { if (!aside && N.FindWindow("Shell_TrayWnd", null) != tray) N.SetWindowPos(tray, N.TOPMOST, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOACTIVATE); }
        static IntPtr Pass(IntPtr to, int m, IntPtr w, IntPtr l) { IntPtr r = IntPtr.Zero; if (to != IntPtr.Zero) SendMessageTimeout(to, m, w, l, 2, 2000, out r); return r; }

        static IntPtr OnTray(IntPtr h, int m, IntPtr w, IntPtr l)
        {
            try
            {
                if (m == 0x4A)
                {
                    bool ours = false; var c = (COPYDATASTRUCT)Marshal.PtrToStructure(l, typeof(COPYDATASTRUCT)); if (c.dwData == (IntPtr)1 && c.cbData >= 32) try { ours = Note(c.lpData, c.cbData); } catch (Exception e) { Store.Log(e); }
                    var r = Pass(Real(), m, w, l); return r == IntPtr.Zero && ours ? (IntPtr)1 : r;
                }
                if (m == 0x113) { Raise(); return IntPtr.Zero; }
                if (m == 0x10) { N.PostMessage(Real(), m, w, l); return IntPtr.Zero; }
                if (m >= 0x400 && m < 0xC000) return Pass(Real(), m, w, l);
            }
            catch (Exception e) { Store.Log(e); }
            return DefWindowProc(h, m, w, l);
        }
        /// Taskbar buttons: apps such as Discord and Teams hang a small picture with their unread count on theirs.
        static IntPtr OnBand(IntPtr h, int m, IntPtr w, IntPtr l)
        {
            if (m < 0x400 || m >= 0xC000) return DefWindowProc(h, m, w, l);
            if (m == 0x400 + 79) { var pic = l == IntPtr.Zero ? null : Picture(l); lock (overlays) { if (pic == null) overlays.Remove(w); else overlays[w] = pic; } App.Ui(AppTracker.Refresh); }
            var real = Real(); return Pass(real == IntPtr.Zero ? real : GetProp(real, "TaskbandHWND"), m, w, l);
        }
        public static ImageSource Overlay(IntPtr h) { ImageSource s; lock (overlays) return overlays.TryGetValue(h, out s) ? s : null; }
        static ImageSource Picture(IntPtr icon) { try { var b = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); var c = new WriteableBitmap(b); c.Freeze(); return c; } catch { return null; } }

        /// Reads one Shell_NotifyIcon message. Offsets are those of the 32-bit layout every app sends, after an 8 byte header.
        static bool Note(IntPtr p, int size)
        {
            if (Marshal.ReadInt32(p) != 0x34753423) return false;
            int what = Marshal.ReadInt32(p, 4), flags = Marshal.ReadInt32(p, 20), id = Marshal.ReadInt32(p, 16); var wnd = new IntPtr(Marshal.ReadInt32(p, 12)); var g = Guid.Empty;
            if ((flags & 0x20) != 0 && size >= 960) { var b = new byte[16]; Marshal.Copy(p + 944, b, 0, 16); g = new Guid(b); }
            lock (icons)
            {
                var i = icons.FirstOrDefault(x => (g != Guid.Empty && x.G == g) || (x.Wnd == wnd && x.Id == id));
                if (what == 2) { if (i == null) return false; icons.Remove(i); Version++; return true; }
                if (what == 4) { if (i != null && size >= 812) { i.Ver = Marshal.ReadInt32(p, 808); i.Known = true; Learn(i); } return i != null; }
                if (what != 0 && what != 1) return i != null;
                bool fresh = i == null; if (fresh) { i = new TrayIcon(); icons.Add(i); }
                if (wnd != IntPtr.Zero && wnd != i.Wnd) { i.Wnd = wnd; N.GetWindowThreadProcessId(wnd, out i.Pid); i.Exe = N.ProcessPath(i.Pid); i.App = NameOf(i.Exe); } i.Id = id; i.G = g;
                if (what == 0) i.Known = true; else if (fresh) { int said = (flags & 1) != 0 ? Marshal.ReadInt32(p, 24) : 0; Recall(i); if (said != 0) i.Msg = said; } // added before Moonbar was listening, and now only changing its picture or text
                if ((flags & 1) != 0) { i.Msg = Marshal.ReadInt32(p, 24); Learn(i); }
                if ((flags & 2) != 0) { var ic = new IntPtr(Marshal.ReadInt32(p, 28)); i.Img = ic == IntPtr.Zero ? null : Picture(ic); }
                if ((flags & 4) != 0 && size >= 288) { var s = Marshal.PtrToStringUni(p + 32, 128); int z = s.IndexOf('\0'); i.Tip = (z < 0 ? s : s.Substring(0, z)).Trim(); }
                if ((flags & 8) != 0 && size >= 296 && (Marshal.ReadInt32(p, 292) & 1) != 0) i.Hidden = (Marshal.ReadInt32(p, 288) & 1) != 0;
                if (fresh || what == 0) i.Promoted = IsPromoted(i); Version++; return true;
            }
        }
        // An app says only once, when it adds its icon, how it wants to hear about clicks. If it did so before Moonbar was running, what it said last time still holds.
        static string CallKey(string exe, int id) { return Path.GetFileName(exe).ToLowerInvariant() + "|" + id + "|"; }
        static void Learn(TrayIcon i)
        {
            if (!i.Known || i.G != Guid.Empty || i.Msg == 0 || i.Exe == "") return; string k = CallKey(i.Exe, i.Id), v = k + i.Msg + "|" + i.Ver, app = Path.GetFileName(i.Exe).ToLowerInvariant() + "|";
            App.Ui(delegate { var l = Store.S.TrayCalls; if (l.Contains(v)) return; l.RemoveAll(x => x.StartsWith(k)); foreach (var old in l.Where(x => x.StartsWith(app)).Reverse().Skip(3).ToList()) l.Remove(old); l.Add(v); Store.Save(); }); // some apps use a new number every run
        }
        /// Every app built with Qt, such as qBittorrent, hears clicks the newer way. An older copy of Moonbar may have remembered otherwise.
        static bool Qt(IntPtr h) { return N.Class(h).IndexOf("TrayIconMessageWindow", StringComparison.Ordinal) >= 0; }
        static void Recall(TrayIcon i)
        {
            if (Qt(i.Wnd)) i.Ver = 4; if (i.G != Guid.Empty) return; string f = Path.GetFileName(i.Exe).ToLowerInvariant(); List<string> l; try { l = Store.S.TrayCalls.ToList(); } catch (Exception) { return; } // being changed: the next look will do
            var v = l.LastOrDefault(x => x.StartsWith(CallKey(i.Exe, i.Id))) ?? l.LastOrDefault(x => x.StartsWith(f + "|")); if (v == null && (f == "dnplayer.exe" || f == "dnmultiplayerex.exe")) v = f + "|8192|40345|0"; // LDPlayer never adds its icon again when asked
            if (v == null) return; var p = v.Split('|'); int m, ver; if (p.Length == 4 && int.TryParse(p[2], out m) && int.TryParse(p[3], out ver)) { i.Msg = m; i.Ver = ver; } if (i.Ver < 3 && Qt(i.Wnd)) i.Ver = 4;
        }
        class Choice { public string Exe, Tip, Name; public int Id; public Guid G; public bool On; }
        static List<Choice> choices = new List<Choice>();
        static bool IsPromoted(TrayIcon i)
        {
            if (Store.S.TrayShown.Contains(i.Key)) return true; if (Store.S.TrayHidden.Contains(i.Key)) return false;
            if (i.G != Guid.Empty) return choices.Any(c => c.On && c.G == i.G); var same = choices.Where(c => string.Equals(c.Exe, i.Exe, StringComparison.OrdinalIgnoreCase)).ToList();
            var exact = same.FirstOrDefault(c => c.G == Guid.Empty && c.Id == i.Id); return exact != null ? exact.On : same.Any(c => c.On); // some apps use a new number every run
        }
        /// Which icons Windows keeps on the taskbar and which it tucks behind the arrow (Settings, Taskbar, Other system tray icons).
        public static void ReadChoices()
        {
            try
            {
                var l = new List<Choice>(); using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings")) if (k != null) foreach (var n in k.GetSubKeyNames()) using (var s = k.OpenSubKey(n))
                {
                    if (s == null) continue; var exe = s.GetValue("ExecutablePath") as string ?? ""; Guid g; Guid.TryParse(s.GetValue("IconGuid") as string ?? "", out g); var id = s.GetValue("UID"); var on = s.GetValue("IsPromoted");
                    l.Add(new Choice { Exe = exe.StartsWith("{") ? AppTracker.KnownExe(exe) : exe, G = g, Id = id == null ? -1 : unchecked((int)Convert.ToInt64(id)), On = on != null && Convert.ToInt64(on) == 1, Tip = (s.GetValue("InitialTooltip") as string ?? "").Trim(), Name = n });
                }
                lock (icons) { choices = l; foreach (var i in icons) { bool on = IsPromoted(i); if (on != i.Promoted) { i.Promoted = on; Version++; } } }
            }
            catch (Exception e) { Store.Log(e); }
        }
        static string NameOf(string f) { if (f == "") return ""; try { var n = FileVersionInfo.GetVersionInfo(f).FileDescription; if (!string.IsNullOrWhiteSpace(n)) return n.Trim(); } catch { } return Path.GetFileNameWithoutExtension(f); }
        public static List<TrayIcon> Shown() { if (Demo.On) return Demo.Tray(); lock (icons) { if (icons.RemoveAll(i => !N.IsWindow(i.Wnd)) > 0) Version++; return icons.Where(i => !i.Hidden && i.Img != null && !(i.Msg == 0 && i.Exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase))).OrderBy(i => { int x = Store.S.TrayOrder.IndexOf(i.Key); return x < 0 ? int.MaxValue : x; }).ToList(); } }
        public static void Changed() { ReadChoices(); lock (icons) Version++; App.Changed(); if (Flyout.Open != null && Flyout.Open.Tick != null) Flyout.Open.Tick(); }

        /// Drag along the bar or inside the hidden panel to rearrange, onto the bar to show, onto the arrow or its panel to hide.
        public static void Draggable(FrameworkElement e, TrayIcon i, double size, System.Windows.Controls.Panel home)
        {
            Dictionary<BarWindow, Slots> rows = null; Slots own = null; bool hidden = !i.Promoted; Func<POINT, BarWindow> barAt = p => rows.Keys.FirstOrDefault(b => Drag.Over(b.TrayRow, p, 12) && !Drag.Over(b.Arrow, p, 0)); Func<BarWindow, POINT, int> slot = (b, p) => rows[b].Index(p);
            Drag.Enable(e, i.Img, size, delegate { rows = App.Bars.Where(b => b.TrayRow != null).ToDictionary(b => b, b => new Slots(b.TrayIconRow, e, 26)); own = hidden ? new Slots(home.Children.OfType<FrameworkElement>(), e, 34, true) : null; },
                delegate(POINT p) { var on = barAt(p); foreach (var b in rows.Keys) rows[b].Open(b == on ? slot(b, p) : -1); },
                delegate(POINT p, bool ok)
                {
                    foreach (var s in rows.Values) s.Reset(); if (!ok) { Changed(); return; } var all = Shown(); var show = all.Where(x => x.Promoted && x != i).ToList(); var hide = all.Where(x => !x.Promoted && x != i).ToList(); var bar = barAt(p); bool toPanel = Drag.Over(home, p, 14) && hidden || App.Bars.Any(b => Drag.Over(b.Arrow, p, 4)) || (Flyout.Open != null && Flyout.Open.Kind == "tray" && Drag.Over(Flyout.Open.Body, p, 0) && !hidden);
                    if (bar != null) { show.Insert(Math.Min(slot(bar, p), show.Count), i); Store.S.TrayHidden.Remove(i.Key); if (hidden) Store.S.TrayShown.Add(i.Key); }
                    else if (toPanel) { hide.Insert(hidden ? Math.Min(own.Index(p), hide.Count) : hide.Count, i); Store.S.TrayShown.Remove(i.Key); if (!hidden) Store.S.TrayHidden.Add(i.Key); }
                    else { Changed(); return; } // dropped nowhere: back where it was
                    var keys = show.Concat(hide).Select(x => x.Key).ToList(); Store.S.TrayOrder = keys.Concat(Store.S.TrayOrder.Where(k => !keys.Contains(k))).Distinct().ToList(); Store.Save(); Changed();
                });
        }

        /// Tells the app its icon was clicked, the same way the Windows tray would.
        public static void Click(TrayIcon i, bool right, bool twice)
        {
            if (i.Msg == 0 && i.Exe.EndsWith("SecurityHealthSystray.exe", StringComparison.OrdinalIgnoreCase)) { AppTracker.Launch("windowsdefender:"); return; }
            if (i.Msg == 0 && Path.GetFileName(i.Exe).StartsWith("nv", StringComparison.OrdinalIgnoreCase))
            {
                var l = StartMenu.Apps.Where(x => x.Name.StartsWith("NVIDIA ", StringComparison.OrdinalIgnoreCase)).ToList(); var a = l.FirstOrDefault(x => x.Name.EndsWith(right ? "Control Panel" : " App", StringComparison.OrdinalIgnoreCase)) ?? l.FirstOrDefault(); if (a != null) { AppTracker.Launch("shell:AppsFolder\\" + a.Path); return; }
            }
            if (i.Msg == 0) { Panels.TrayMenu(i); return; }
            AllowSetForegroundWindow(i.Pid); POINT at; N.GetCursorPos(out at); bool sent = true;
            Action<int> say = m => { sent &= i.Ver >= 4 ? N.PostMessage(i.Wnd, i.Msg, (IntPtr)((at.Y & 0xFFFF) << 16 | (at.X & 0xFFFF)), (IntPtr)(i.Id << 16 | m)) : N.PostMessage(i.Wnd, i.Msg, (IntPtr)i.Id, (IntPtr)m); };
            say(0x200); if (right) { say(0x204); say(0x205); if (i.Ver >= 3) say(0x7B); } else { say(twice ? 0x203 : 0x201); say(0x202); if (i.Ver >= 3 && !twice) say(0x400); }
            if (!sent) { Store.Log("tray click refused by " + i.Label); Panels.TrayMenu(i); } // apps running as administrator accept clicks only from Windows
        }
        public static void Dump() { foreach (var i in Shown()) Store.Log("tray: " + i.App + " | version " + i.Ver + " | clickable " + (i.Msg != 0) + (i.Found ? " | found" : "") + " | " + (i.Promoted ? "on the bar" : "behind the arrow")); }
    }

    /// Unread counts that Store apps give Windows for their taskbar button. Reads only the numbers, never the notifications.
    static class Badges
    {
        public static string Sample = "2"; // shown in preview mode
        const string L = "winsqlite3.dll";
        [DllImport(L)] static extern int sqlite3_open_v2(byte[] f, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(L)] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int n, out IntPtr st, IntPtr tail);
        [DllImport(L)] static extern int sqlite3_step(IntPtr st);
        [DllImport(L)] static extern IntPtr sqlite3_column_text(IntPtr st, int c);
        [DllImport(L)] static extern int sqlite3_finalize(IntPtr st);
        [DllImport(L)] static extern int sqlite3_close(IntPtr db);
        static Dictionary<string, string> now = new Dictionary<string, string>(); static int busy; static bool failed;
        static byte[] Z(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }
        static string Text(IntPtr st, int c) { var p = sqlite3_column_text(st, c); return p == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(p); }

        /// "" for none, a number, or a dot for "something new".
        public static string Of(string aumid) { string v; if (App.Preview) return (aumid ?? "").Contains("WhatsApp") ? Sample : ""; return !string.IsNullOrEmpty(aumid) && Store.S.Badges && now.TryGetValue(aumid.ToLowerInvariant(), out v) ? v : ""; }
        public static void Poll()
        {
            if (failed || !Store.S.Badges || Interlocked.Exchange(ref busy, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate { try { var d = Read(); if (d != null && !Same(d, now)) { now = d; App.Ui(AppTracker.Refresh); } } catch (Exception e) { failed = true; Store.Log(e); } finally { busy = 0; } });
        }
        static bool Same(Dictionary<string, string> a, Dictionary<string, string> b) { string v; return a.Count == b.Count && a.All(k => b.TryGetValue(k.Key, out v) && v == k.Value); }
        static Dictionary<string, string> Read()
        {
            var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Notifications\wpndatabase.db"); if (!File.Exists(f)) return null;
            IntPtr db, st = IntPtr.Zero; var d = new Dictionary<string, string>();
            try
            {
                if (sqlite3_open_v2(Z(f), out db, 1, IntPtr.Zero) != 0) { sqlite3_close(db); return null; }
                try
                {
                    if (sqlite3_prepare_v2(db, Z("select h.PrimaryId, cast(n.Payload as text) from Notification n join NotificationHandler h on h.RecordId = n.HandlerId where n.Type = 'badge' order by n.ArrivalTime"), -1, out st, IntPtr.Zero) != 0) return null;
                    int r; while ((r = sqlite3_step(st)) == 100)
                    {
                        var v = Regex.Match(Text(st, 1), "value\\s*=\\s*[\"']([^\"']*)").Groups[1].Value; int n; string show = int.TryParse(v, out n) ? n <= 0 ? "" : n > 99 ? "99+" : n.ToString() : v == "newMessage" || v == "alert" || v == "attention" ? "\u2022" : "";
                        d[Text(st, 0).ToLowerInvariant()] = show;
                    }
                    return r == 101 ? d : null;
                }
                finally { if (st != IntPtr.Zero) sqlite3_finalize(st); sqlite3_close(db); }
            }
            catch (DllNotFoundException) { failed = true; return null; }
        }
    }
}
