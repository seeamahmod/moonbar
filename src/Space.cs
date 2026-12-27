// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Moonbar
{
    /// The one place that decides how much of each screen apps may fill: all of it, less our bars, less any bar another app
    /// really shows. Windows works this out from what was asked of it, and gets it wrong when the hidden taskbar, or
    /// something else nobody can see, still holds a strip. So the result is compared with what it should be and set right.
    static class Space
    {
        [DllImport("user32")] static extern bool SystemParametersInfo(int what, int n, ref RECT r, int flags);
        [DllImport("user32")] static extern bool IsWindowArranged(IntPtr h);
        [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
        [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int size);
        [DllImport("user32")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
        static bool noted, owed; static System.Windows.Threading.DispatcherTimer calm; static int fixes; static DateTime minute, wait, seated, over;
        static readonly Dictionary<IntPtr, KeyValuePair<string, int>> told = new Dictionary<IntPtr, KeyValuePair<string, int>>();

        /// Checks once Windows has been quiet for a moment. Answering while it is still at work only makes it start over.
        public static void Soon()
        {
            if (App.Preview || Demo.On) return; if (calm == null) { calm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) }; calm.Tick += delegate { calm.Stop(); Check(); }; }
            calm.Stop(); calm.Start();
        }

        public static void Check()
        {
            if ((calm != null && calm.IsEnabled) || App.Preview || Demo.On || Drag.On || WinTaskbar.Peeking || App.Bars.Count == 0) return;
            var now = DateTime.UtcNow; if (now < wait || Covered(now)) return; bool any = false; foreach (var b in App.Bars) b.Keep();
            foreach (var m in Mon.All())
            {
                var was = m.Work; var want = Wanted(m); bool off = !Same(was, want);
                if (off && (now - seated).TotalSeconds > 8)
                {
                    // Our own space may sit on top of a strip that has gone since, such as the taskbar's at sign-in. Asked for again, it moves down to the edge.
                    Store.Log("free space on " + m.Name + " is " + Say(m, was) + "; asking for ours again"); WinTaskbar.Tuck(); Seat(now); return;
                }
                if (off)
                {
                    if ((now - seated).TotalSeconds > 2.5) owed = true; // something changed again since
                    WinTaskbar.Tuck(); SystemParametersInfo(0x2F, 0, ref want, 0); any = true; // said quietly: announced, Windows works it out again and undoes it
                    if (!noted) { noted = true; Store.Log("free space on " + m.Name + " was " + Say(m, was) + ", set to " + Say(m, want)); }
                }
                Fit(m, was, want, off);
            }
            if (!any && owed && (now - seated).TotalSeconds > 8) { Seat(now); return; }
            if (!any) return; if ((now - minute).TotalMinutes > 1) { minute = now; fixes = 0; noted = false; }
            if (++fixes > 30) { wait = now.AddSeconds(10); Store.Log("something keeps changing the free space; checking less often"); } // never wrestle with another program
        }
        static void Seat(DateTime now) { seated = now; owed = false; foreach (var b in App.Bars) b.Reregister(); Soon(); }
        [DllImport("user32")] static extern IntPtr GetForegroundWindow();
        /// While a full-screen app or a screenshot tool covers the screens, nothing is changed: whenever the free area
        /// changes, Windows squeezes a window that spans several screens onto one, which shifts the picture in it.
        static bool Covered(DateTime now)
        {
            var all = Mon.All(); uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id; bool yes = Fills(GetForegroundWindow(), all, 1, me); if (yes) { over = DateTime.MinValue; return true; }
            if (all.Count > 1) N.EnumWindows(delegate(IntPtr h, IntPtr x) { int ex = N.GetWindowLong(h, -20); if ((ex & 8) != 0 && (ex & 0x20) == 0 && Fills(h, all, 2, me)) yes = true; return !yes; }, IntPtr.Zero);
            if (!yes) { over = DateTime.MinValue; return false; } if (over == DateTime.MinValue) over = now; return (now - over).TotalSeconds < 60; // some tools leave such a window there for good
        }
        /// Whether a window can be seen and covers at least this many screens from edge to edge.
        static bool Fills(IntPtr h, List<Mon> all, int screens, uint me)
        {
            RECT r; uint pid; if (h == IntPtr.Zero || !N.IsWindowVisible(h) || N.IsIconic(h) || !N.GetWindowRect(h, out r) || all.Count(m => r.Left <= m.Rc.Left && r.Top <= m.Rc.Top && r.Right >= m.Rc.Right && r.Bottom >= m.Rc.Bottom) < screens) return false;
            N.GetWindowThreadProcessId(h, out pid); var c = N.Class(h); if (pid == me || c == "Progman" || c == "WorkerW") return false; int cloak; if (DwmGetWindowAttribute(h, 14, out cloak, 4) == 0 && cloak != 0) return false;
            uint k, f; byte a; return !((N.GetWindowLong(h, -20) & 0x80000) != 0 && GetLayeredWindowAttributes(h, out k, out a, out f) && (f & 2) != 0 && a == 0);
        }
        static bool Same(RECT a, RECT b) { return a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom; }
        static string Say(Mon m, RECT w) { return (w.Top - m.Rc.Top) + " top, " + (m.Rc.Bottom - w.Bottom) + " bottom, " + (w.Left - m.Rc.Left) + " left, " + (m.Rc.Right - w.Right) + " right"; }

        static RECT Wanted(Mon m)
        {
            int top = 0, bottom = 0, left = 0, right = 0; foreach (var b in App.Bars) if (b.Mon.Name == m.Name) { if (b.Top_) top = Math.Max(top, b.Reserve); else bottom = Math.Max(bottom, b.Reserve); }
            int kTop = m.Work.Top - m.Rc.Top, kBottom = m.Rc.Bottom - m.Work.Bottom, kLeft = m.Work.Left - m.Rc.Left, kRight = m.Rc.Right - m.Work.Right;
            // Windows keeps more than we need: only a bar that can be seen there may have it.
            if (kTop > top || kBottom > bottom || kLeft > left || kRight > right) foreach (var r in Others(m))
            {
                int tall = r.Bottom - r.Top, thick = r.Right - r.Left; bool wide = thick >= tall; // some apps draw their bar just beside the space they were given
                if (wide && r.Top - m.Rc.Top < m.Rc.Bottom - r.Bottom) { if (kTop > top && r.Top - tall - 4 < m.Work.Top) top = Math.Min(kTop, Math.Max(top, r.Bottom - m.Rc.Top)); }
                else if (wide) { if (kBottom > bottom && r.Bottom + tall + 4 > m.Work.Bottom) bottom = Math.Min(kBottom, Math.Max(bottom, m.Rc.Bottom - r.Top)); }
                else if (r.Left - m.Rc.Left < m.Rc.Right - r.Right) { if (kLeft > left && r.Left - thick - 4 < m.Work.Left) left = Math.Min(kLeft, Math.Max(left, r.Right - m.Rc.Left)); }
                else if (kRight > right && r.Right + thick + 4 > m.Work.Right) right = Math.Min(kRight, Math.Max(right, m.Rc.Right - r.Left));
            }
            return new RECT(m.Rc.Left + left, m.Rc.Top + top, m.Rc.Right - right, m.Rc.Bottom - bottom);
        }
        /// Bars other apps show along an edge of this screen: long, thin, without a title bar, and really visible.
        static List<RECT> Others(Mon m)
        {
            var l = new List<RECT>(); uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id, shell; N.GetWindowThreadProcessId(Tray.Real(), out shell);
            N.EnumWindows(delegate(IntPtr h, IntPtr x)
            {
                RECT r; if (!N.IsWindowVisible(h) || N.IsIconic(h) || N.IsZoomed(h) || (N.GetWindowLong(h, -16) & 0xC00000) == 0xC00000 || !N.GetWindowRect(h, out r)) return true;
                int w = r.Right - r.Left, t = r.Bottom - r.Top, thin = Math.Min(w, t); if (thin < 8 || thin > 300 * m.Dpi || r.Left < m.Rc.Left - 8 || r.Right > m.Rc.Right + 8 || r.Top < m.Rc.Top - 8 || r.Bottom > m.Rc.Bottom + 8) return true;
                if (w >= t ? w < m.Rc.W / 4 : t < m.Rc.H / 3) return true; uint pid; N.GetWindowThreadProcessId(h, out pid); if (pid == me || (shell != 0 && pid == shell)) return true;
                int cloak; if (DwmGetWindowAttribute(h, 14, out cloak, 4) == 0 && cloak != 0) return true; uint k, f; byte a; if ((N.GetWindowLong(h, -20) & 0x80000) != 0 && GetLayeredWindowAttributes(h, out k, out a, out f) && (f & 2) != 0 && a == 0) return true;
                l.Add(r); return true;
            }, IntPtr.Zero); return l;
        }

        /// Windows that fill the screen keep the size they were given, so a wrong one is put right too, as are snapped ones when the space has just changed.
        static void Fit(Mon m, RECT was, RECT want, bool changed)
        {
            uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            N.EnumWindows(delegate(IntPtr h, IntPtr x)
            {
                if (!N.IsWindowVisible(h) || N.IsIconic(h)) return true; bool full = N.IsZoomed(h), snapped = !full && changed && Arranged(h); if (!full && !snapped) return true;
                RECT r, s; uint pid; if (!N.GetWindowRect(h, out r) || DwmGetWindowAttribute(h, 9, out s, 16) != 0) return true; int cx = (s.Left + s.Right) / 2, cy = (s.Top + s.Bottom) / 2; if (cx < m.Rc.Left || cx >= m.Rc.Right || cy < m.Rc.Top || cy >= m.Rc.Bottom) return true;
                if (s.Left <= m.Rc.Left && s.Top <= m.Rc.Top && s.Right >= m.Rc.Right && s.Bottom >= m.Rc.Bottom) return true; // a video or game over the whole screen
                N.GetWindowThreadProcessId(h, out pid); if (pid == me && App.Bars.Any(b => b.Is(h))) return true; int l, t, e, u;
                if (full) { l = want.Left - s.Left; t = want.Top - s.Top; e = want.Right - s.Right; u = want.Bottom - s.Bottom; if (new[] { l, t, e, u }.Any(d => Math.Abs(d) > 320 * m.Dpi)) return true; if (!changed && l > -3 && t > -3 && e < 3 && u < 3) { told.Remove(h); return true; } }
                else { l = Near(s.Left, was.Left, want.Left); t = Near(s.Top, was.Top, want.Top); e = Near(s.Right, was.Right, want.Right); u = Near(s.Bottom, was.Bottom, want.Bottom); }
                if (Math.Abs(l) < 2 && Math.Abs(t) < 2 && Math.Abs(e) < 2 && Math.Abs(u) < 2) { told.Remove(h); return true; }
                var key = Say(m, s) + ">" + Say(m, want); KeyValuePair<string, int> old; int times = told.TryGetValue(h, out old) && old.Key == key ? old.Value : 0; if (times > 2) return true; if (told.Count > 200) told.Clear(); told[h] = new KeyValuePair<string, int>(key, times + 1); // an app that insists on its own size is left alone
                N.SetWindowPos(h, IntPtr.Zero, r.Left + l, r.Top + t, r.Right + e - r.Left - l, r.Bottom + u - r.Top - t, N.NOACTIVATE | 0x4 | 0x4000); return true;
            }, IntPtr.Zero);
        }
        static int Near(int edge, int was, int want) { return Math.Abs(edge - was) <= 3 ? want - edge : 0; }
        static bool Arranged(IntPtr h) { try { return IsWindowArranged(h); } catch (EntryPointNotFoundException) { return false; } }
    }
}
