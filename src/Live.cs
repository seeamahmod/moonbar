// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Moonbar
{
    /// Redraws an open panel's glass as things move behind it. Windows leaves the panel out of screen captures meanwhile,
    /// which is how the glass can see past itself; taking a screenshot puts the panel back first, so it is in the picture.
    static class Live
    {
        class Job { public GlassPanel P; public Rect At; public double Scale, Radius; public bool Lit; public Theme T; public BitmapSource Pic; }
        static N.HookProc proc; static IntPtr hook, shown; static volatile bool paused; public static bool Ready { get { return !paused; } } public static int Frames, Looks; public static double Busy, Waits; public static string Took = "";

        public static void Hide(Flyout f, IntPtr h)
        {
            paused = !N.SetWindowDisplayAffinity(h, 0x11); shown = h; if (paused) return; Unhook();
            proc = delegate(int code, IntPtr w, IntPtr l)
            {
                if (code >= 0 && ((int)w == 0x100 || (int)w == 0x104) && !paused)
                {
                    int k = Marshal.ReadInt32(l); Func<int, bool> held = v => N.GetAsyncKeyState(v) < 0;
                    if (k == 0x2C || (k == 0x53 && held(0x10) && (held(0x5B) || held(0x5C)))) Return();
                }
                return N.CallNextHookEx(hook, code, w, l);
            };
            hook = N.SetWindowsHookEx(13, proc, N.GetModuleHandle(null), 0); f.Closed += delegate { if (shown == h) Unhook(); };
        }
        /// Puts the panel back into screen captures, and holds the glass still so it does not photograph itself.
        public static void Return() { if (paused) return; paused = true;
            var w = System.Diagnostics.Stopwatch.StartNew(); RECT a; N.GetWindowRect(shown, out a); Backdrop x = new Backdrop(), y = new Backdrop(); int n = 0; Backdrops.Grab(x, a); N.SetWindowDisplayAffinity(shown, 0);
            // wait until captures really show it, but well inside the time Windows allows a keyboard hook
            do { N.DwmFlush(); n++; Backdrops.Grab(y, a); } while ((n < 2 || Same(x.Near, y.Near)) && w.ElapsedMilliseconds < 180); Took = w.ElapsedMilliseconds + " ms, " + n + " screen refreshes, " + (Same(x.Near, y.Near) ? "not seen" : "seen");
        }
        /// The first glass after a start takes longest, so make a scrap of it before anyone is waiting.
        public static void Warm(Theme t) { try { var m = Mon.All().First(x => x.Primary); var b = Backdrops.Pane(m, m.Rc.Left, 60); Liquid.Lens l = null; Liquid.Make(b, new Rect(m.Rc.Left, m.Rc.Top, 60, 60), 1, 20, t, false, new Liquid.Feel(), ref l, true); } catch (Exception e) { Store.Log(e); } }
        static void Unhook() { if (hook != IntPtr.Zero) { N.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; } }

        public static void Run(Flyout f, IntPtr h, RECT screen)
        {
            if (paused) return; Frames = Looks = 0; Busy = Waits = 0;
            new Thread(delegate() { try { Loop(f, h, screen); } catch (System.Threading.Tasks.TaskCanceledException) { } catch (Exception e) { Store.Log(e); } }) { IsBackground = true }.Start();
        }
        static void Loop(Flyout f, IntPtr h, RECT screen)
        {
            // three sets of buffers: the one on show, the one it replaced, and the one being drawn
            var sets = new[] { new Backdrop(), new Backdrop(), new Backdrop() }; int turn = 0; byte[] seen = null, spare = null; var was = new RECT(); string shape = ""; List<Job> done = null; Backdrop from = null; var clock = new System.Diagnostics.Stopwatch();
            while (!f.Gone && !paused)
            {
                List<Job> jobs = null; var ready = done; var made = from; done = null; clock.Restart();
                f.Dispatcher.Invoke(DispatcherPriority.Render, new Action(delegate
                {
                    if (f.Gone || paused) return; if (ready != null) foreach (var j in ready) if (j.Pic != null) j.P.Take(j.Pic, j.At, made);
                    jobs = f.Panes.Where(p => p.IsVisible && p.At.Width > 3 && p.At.Bottom > screen.Top && p.At.Top < screen.Bottom).Select(p => new Job { P = p, At = p.At, Scale = p.At.Width / p.ActualWidth, Radius = p.Radius, Lit = p.Lit, T = p.T }).ToList();
                }));
                Waits += clock.Elapsed.TotalMilliseconds; if (jobs == null) return; if (jobs.Count == 0) { Thread.Sleep(60); continue; }
                clock.Restart(); Looks++; int l = (int)jobs.Min(j => j.At.Left) - 40, t = (int)jobs.Min(j => j.At.Top) - 40, r = (int)jobs.Max(j => j.At.Right) + 40, b = (int)jobs.Max(j => j.At.Bottom) + 40;
                var area = new RECT(Math.Max(screen.Left, l), Math.Max(screen.Top, t), Math.Min(screen.Right, r), Math.Min(screen.Bottom, b)); var s = sets[turn];
                if (s.W != Math.Max(2, area.W / 2) || s.H != Math.Max(2, area.H / 2)) s = sets[turn] = new Backdrop(); // a piece may still be drawing from the old one, so never resize it
                Backdrops.Grab(s, area); string now = string.Concat(jobs.Select(j => j.At + "|"));
                if (seen != null && now == shape && seen.Length == s.Near.Length && was.Left == area.Left && was.Top == area.Top && Same(seen, s.Near) && jobs.All(j => j.P.Feel.Settled)) { Busy += clock.Elapsed.TotalMilliseconds; Thread.Sleep(50); continue; }
                shape = now; was = area; if (seen == null || seen.Length != s.Near.Length) { seen = new byte[s.Near.Length]; spare = new byte[s.Near.Length]; } Buffer.BlockCopy(s.Near, 0, seen, 0, seen.Length);
                Backdrops.Frost(s, spare); foreach (var j in jobs) j.Pic = Liquid.Make(s, j.At, j.Scale, j.Radius, j.T, j.Lit, j.P.Feel, ref j.P.Lens, true);
                done = jobs; from = s; turn = (turn + 1) % 3; Frames++; Busy += clock.Elapsed.TotalMilliseconds; bool forming = jobs.Any(j => j.P.Feel.Form < 1); Thread.Sleep((int)Math.Max(forming ? 1 : 4, (forming ? 16 : 33) - clock.Elapsed.TotalMilliseconds));
            }
            if (!f.Gone) f.Dispatcher.Invoke(new Action(delegate { foreach (var p in f.Panes) p.Settle(); })); // held still for a screenshot: leave it fully formed
        }
        [DllImport("msvcrt", CallingConvention = CallingConvention.Cdecl)] static extern int memcmp(byte[] a, byte[] b, UIntPtr n);
        static bool Same(byte[] a, byte[] b) { return memcmp(a, b, (UIntPtr)a.Length) == 0; }
    }
}
