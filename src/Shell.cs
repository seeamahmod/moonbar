// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using System.Windows.Threading;

namespace Moonbar
{
    /// Hides the Windows taskbar and puts it back. The hide is backed by Windows' own auto-hide setting,
    /// which Explorer remembers, so the taskbar is already tucked away at the next sign-in.
    static class WinTaskbar
    {
        const int ABM_GETSTATE = 4, ABM_SETSTATE = 10;
        static N.WinEventProc hookProc; static DispatcherTimer guard; static bool hiding; static DateTime peekFrom; static bool peeking;
        static string StateFile { get { return Path.Combine(Store.Dir, "taskbar.state"); } }

        public static bool Peeking { get { return peeking; } }
        public static event Action PeekChanged;

        static List<IntPtr> Bars()
        {
            var l = new List<IntPtr>();
            foreach (var c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            {
                IntPtr h = IntPtr.Zero;
                while ((h = N.FindWindowEx(IntPtr.Zero, h, c, null)) != IntPtr.Zero) if (!Mine(h)) l.Add(h);
            }
            return l;
        }
        static bool Mine(IntPtr h) { uint pid; N.GetWindowThreadProcessId(h, out pid); return pid == Process.GetCurrentProcess().Id; }
        static int GetState()
        {
            var d = new APPBARDATA(); d.cbSize = Marshal.SizeOf(d);
            return (int)Tray.AppBar(ABM_GETSTATE, ref d);
        }
        static void SetState(int s)
        {
            var d = new APPBARDATA(); d.cbSize = Marshal.SizeOf(d);
            d.hWnd = Tray.Real(); d.lParam = (IntPtr)s;
            Tray.AppBar(ABM_SETSTATE, ref d);
        }

        public static void Hide()
        {
            hiding = true;
            if (Tray.Real() != IntPtr.Zero)
            {
                // Remember what the user had before the very first hide, and never overwrite it with our own value.
                if (!File.Exists(StateFile)) File.WriteAllText(StateFile, GetState().ToString());
                if ((GetState() & 1) == 0) SetState(1);
            }
            HideNow();
            if (hookProc == null)
            {
                hookProc = delegate(IntPtr hk, uint ev, IntPtr h, int obj, int child, uint t, uint tm)
                {
                    if (!hiding || peeking || obj != 0 || h == IntPtr.Zero) return;
                    var c = N.Class(h);
                    if (c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") { if (!Mine(h)) HideOne(h); }
                };
                N.SetWinEventHook(0x8000, 0x8002, IntPtr.Zero, hookProc, 0, 0, 0);
                guard = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
                guard.Tick += delegate { if (hiding && !peeking) { HideNow(); } else if (peeking) CheckPeek(); };
                guard.Start();
            }
        }
        /// Windows can switch its taskbar's auto-hide off again, for example in its settings or on a touch laptop. The hidden
        /// taskbar then still takes its space, which leaves a gap above this bar.
        public static void Tuck() { if (!hiding || peeking || Tray.Real() == IntPtr.Zero || (GetState() & 1) != 0) return; Store.Log("the Windows taskbar took its space back; hiding it again"); SetState(1); HideNow(); }
        /// Whether another app really shows a bar of its own in the space kept free on this side of the screen.
        public static bool Used(Mon m, bool top)
        {
            var gap = top ? new RECT(m.Rc.Left, m.Rc.Top, m.Rc.Right, m.Work.Top) : new RECT(m.Rc.Left, m.Work.Bottom, m.Rc.Right, m.Rc.Bottom); uint me = (uint)Process.GetCurrentProcess().Id; bool used = false;
            N.EnumWindows(delegate(IntPtr h, IntPtr x)
            {
                RECT r; uint pid; if (!N.IsWindowVisible(h) || !N.GetWindowRect(h, out r)) return true; int tall = r.Bottom - r.Top; // some apps draw their bar just beside the space they were given
                if (tall < 8 || tall > 200 || r.Top < gap.Top - tall - 4 || r.Bottom > gap.Bottom + tall + 4 || Math.Min(r.Right, gap.Right) - Math.Max(r.Left, gap.Left) < m.Rc.W / 4) return true;
                N.GetWindowThreadProcessId(h, out pid); int cloak; if (pid == me || (DwmGetWindowAttribute(h, 14, out cloak, 4) == 0 && cloak != 0)) return true; var c = N.Class(h); if (c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return true;
                if (!used) Store.Log("the space beside the bar belongs to " + Path.GetFileName(N.ProcessPath(pid))); used = true; return false;
            }, IntPtr.Zero);
            return used;
        }
        [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
        static void HideNow() { foreach (var h in Bars()) if (N.IsWindowVisible(h)) HideOne(h); }
        static void HideOne(IntPtr h)
        {
            // Transparent first, then hidden: if Explorer shows it again it is invisible until we hide it.
            int ex = N.GetWindowLong(h, -20);
            if ((ex & 0x80000) == 0) N.SetWindowLong(h, -20, ex | 0x80000);
            N.SetLayeredWindowAttributes(h, 0, 0, 2);
            N.ShowWindow(h, 0);
        }
        static void Reveal() { foreach (var h in Bars()) { N.SetLayeredWindowAttributes(h, 0, 255, 2); N.ShowWindowAsync(h, 8); } }

        public static void Restore()
        {
            hiding = false; peeking = false;
            int s = 0;
            try { if (File.Exists(StateFile)) int.TryParse(File.ReadAllText(StateFile), out s); } catch { }
            Reveal(); SetState(s); Reveal();
            try { File.Delete(StateFile); } catch { }
        }

        /// Shows the real taskbar for a moment so its tray icons can be reached.
        public static void Peek()
        {
            peeking = true; peekFrom = DateTime.Now; Reveal();
            if (PeekChanged != null) PeekChanged();
            N.Keys(0x5B, 0x42); // Win+B: focus the tray, which slides an auto-hidden taskbar into view
        }
        static void CheckPeek()
        {
            if ((DateTime.Now - peekFrom).TotalSeconds < 4) return;
            POINT p; N.GetCursorPos(out p); var pop = N.FindWindow("TopLevelWindowForOverflowXamlIsland", null); bool more = pop != IntPtr.Zero && N.IsWindowVisible(pop); // its panel of hidden icons is open
            foreach (var m in Mon.All())
                if (p.X >= m.Rc.Left && p.X < m.Rc.Right && p.Y > m.Rc.Bottom - (more ? 380 : 60) * m.Dpi && p.Y <= m.Rc.Bottom) return;
            peeking = false; HideNow();
            if (PeekChanged != null) PeekChanged();
        }
    }

    /// Reserves screen space so maximised windows stop at the bar.
    class AppBar
    {
        public static readonly int Msg = N.RegisterWindowMessage("MoonbarAppBar");
        readonly IntPtr hwnd; bool on;
        public AppBar(IntPtr h) { hwnd = h; }
        public void Set(Mon m, bool top, int px)
        {
            var d = new APPBARDATA(); d.cbSize = Marshal.SizeOf(d); d.hWnd = hwnd; d.uCallbackMessage = Msg;
            if (px <= 0) { Remove(); return; }
            if (!on) { Tray.AppBar(0, ref d); on = true; } // refused only when it is registered already
            d.uEdge = top ? 1 : 3;
            d.rc = top ? new RECT(m.Rc.Left, m.Rc.Top, m.Rc.Right, m.Rc.Top + px) : new RECT(m.Rc.Left, m.Rc.Bottom - px, m.Rc.Right, m.Rc.Bottom);
            Tray.AppBar(2, ref d);
            if (top) d.rc.Bottom = d.rc.Top + px; else d.rc.Top = d.rc.Bottom - px;
            Tray.AppBar(3, ref d);
        }
        public void Remove()
        {
            if (!on) return; on = false;
            var d = new APPBARDATA(); d.cbSize = Marshal.SizeOf(d); d.hWnd = hwnd; Tray.AppBar(1, ref d);
        }
        public void Forget() { on = false; }
    }

    /// Keeps Moonbar running: a tiny second process restarts it if it dies, and if it keeps dying
    /// gives the normal taskbar back so the user is never left without one.
    static class Watchdog
    {
        const string ByeName = "Local\\MoonbarBye";
        static EventWaitHandle bye;
        public static void Launch()
        {
            bye = new EventWaitHandle(false, EventResetMode.ManualReset, ByeName); bye.Reset();
            try { Process.Start(new ProcessStartInfo(App.Exe, "--watch " + Process.GetCurrentProcess().Id) { UseShellExecute = false }); } catch (Exception e) { Store.Log(e); }
        }
        public static void Bye() { if (bye != null) bye.Set(); }

        public static void Run(int pid)
        {
            Process p; try { p = Process.GetProcessById(pid); } catch { return; }
            var by = new EventWaitHandle(false, EventResetMode.ManualReset, ByeName);
            var ph = new ManualResetEvent(false);
            ph.SafeWaitHandle = new Microsoft.Win32.SafeHandles.SafeWaitHandle(p.Handle, false);
            if (WaitHandle.WaitAny(new WaitHandle[] { by, ph }) == 0) return;
            if (by.WaitOne(0)) return;
            var f = Path.Combine(Store.Dir, "crashes.txt"); var recent = new List<long>();
            try { if (File.Exists(f)) recent = File.ReadAllLines(f).Select(long.Parse).Where(t => new TimeSpan(DateTime.UtcNow.Ticks - t).TotalMinutes < 2).ToList(); } catch { }
            recent.Add(DateTime.UtcNow.Ticks);
            try { File.WriteAllLines(f, recent.Select(t => t.ToString()).ToArray()); } catch { }
            if (recent.Count > 3) { WinTaskbar.Restore(); return; }
            Process.Start(new ProcessStartInfo(App.Exe, "--boot") { UseShellExecute = false });
        }
    }

    /// Starts Moonbar at sign-in through Task Scheduler, which fires before Explorer's delayed startup apps.
    static class Autostart
    {
        const string Task = "Moonbar", RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static int Sch(string args)
        {
            var p = Process.Start(new ProcessStartInfo("schtasks.exe", args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true });
            p.StandardOutput.ReadToEnd(); p.WaitForExit(8000); return p.ExitCode;
        }
        public static void Apply(bool on)
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (!on) { Sch("/delete /tn " + Task + " /f"); k.DeleteValue("Moonbar", false); return; }
                    string user = SecurityElement.Escape(Environment.UserDomainName + "\\" + Environment.UserName);
                    string xml = "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                        "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + user + "</UserId></LogonTrigger></Triggers>" +
                        "<Principals><Principal id=\"A\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>" +
                        "<Settings><MultipleInstancesPolicy>Parallel</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
                        "<ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>4</Priority></Settings>" +
                        "<Actions Context=\"A\"><Exec><Command>" + SecurityElement.Escape(App.Exe) + "</Command><Arguments>--boot</Arguments></Exec></Actions></Task>";
                    var f = Path.Combine(Store.Dir, "startup.xml"); File.WriteAllText(f, xml, System.Text.Encoding.Unicode);
                    if (Sch("/create /tn " + Task + " /xml \"" + f + "\" /f") == 0) k.DeleteValue("Moonbar", false);
                    else k.SetValue("Moonbar", "\"" + App.Exe + "\" --boot"); // slower fallback
                }
            }
            catch (Exception e) { Store.Log(e); }
        }
    }

    /// Lets a tap of the Windows key open Moonbar's launcher. Never swallows a key, so Win+anything still works.
    static class WinKey
    {
        static N.HookProc proc; static IntPtr hook; static bool down, other; static volatile bool on_; static bool started;
        public static Action Tapped;
        public static void Set(bool on)
        {
            on_ = on; if (!on || started) return; started = true;
            proc = delegate(int code, IntPtr w, IntPtr l)
            {
                if (code >= 0 && on_)
                {
                    var k = (KBDLL)Marshal.PtrToStructure(l, typeof(KBDLL)); int m = (int)w;
                    bool injected = (k.flags & 0x10) != 0 && k.vkCode == 0xE8, win = k.vkCode == 0x5B || k.vkCode == 0x5C;
                    if (!injected)
                    {
                        if (m == 0x100 || m == 0x104) { if (win) { if (!down || N.GetAsyncKeyState(k.vkCode) >= 0) { down = true; other = false; } } else other = true; }
                        else if (win && down)
                        {
                            down = false;
                            if (!other)
                            {
                                N.keybd_event(0xE8, 0, 0, IntPtr.Zero); N.keybd_event(0xE8, 0, 2, IntPtr.Zero); // unassigned key: stops Start opening
                                App.Current.Dispatcher.BeginInvoke(new Action(delegate { if (Tapped != null) Tapped(); }));
                            }
                        }
                    }
                }
                return N.CallNextHookEx(hook, code, w, l);
            };
            // On its own thread, so typing never waits for a busy interface, and Windows never drops the hook for being slow.
            var t = new System.Threading.Thread(delegate() { hook = N.SetWindowsHookEx(13, proc, N.GetModuleHandle(null), 0); Dispatcher.Run(); }) { IsBackground = true, Priority = System.Threading.ThreadPriority.AboveNormal }; t.Start();
        }
    }
}
