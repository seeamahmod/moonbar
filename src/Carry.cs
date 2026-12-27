// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Moonbar
{
    /// Something dragged out of another app and held over an icon brings that app forward, so it can be dropped in its window.
    /// With several windows open, their list opens and holding over a name picks one.
    static class Carry
    {
        static FrameworkElement at; static Action act; static DispatcherTimer hold, watch;

        /// find: the thing under the pointer that can be held over, and what holding does. seen: the pointer's place, or null when it left.
        public static void Enable(Window w, Func<DependencyObject, FrameworkElement> find, Func<FrameworkElement, Action> what, Action<DragEventArgs> seen, int ms)
        {
            w.AllowDrop = true;
            DragEventHandler over = delegate(object s, DragEventArgs e)
            {
                e.Effects = DragDropEffects.None; e.Handled = true; if (seen != null) seen(e); var f = find(e.OriginalSource as DependencyObject); if (f == at) return;
                Drop(); if (f == null) return; at = f; act = what(f); if (act == null) return;
                hold = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; hold.Tick += delegate { hold.Stop(); var go = act; act = null; if (go != null && Over(at) && Held) try { go(); } catch (Exception x) { Store.Log(x); } }; hold.Start();
            };
            w.PreviewDragEnter += over; w.PreviewDragOver += over;
            w.PreviewDragLeave += delegate { if (at != null && !Over(at)) Drop(); if (seen != null) seen(null); };
        }
        static void Drop() { if (hold != null) hold.Stop(); hold = null; at = null; act = null; }
        static bool Over(FrameworkElement e) { POINT p; N.GetCursorPos(out p); return Drag.Over(e, p, 0); }
        static bool Held { get { return ((N.GetAsyncKeyState(1) | N.GetAsyncKeyState(2)) & 0x8000) != 0; } }
        public static T Up<T>(DependencyObject d) where T : class { while (d != null && !(d is T)) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d); return d as T; }

        /// Windows may refuse to hand over the front in the middle of a drag. The window is then lifted above the others, which is enough to drop on it.
        public static void Bring(IntPtr h)
        {
            AppTracker.Activate(h); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            t.Tick += delegate { t.Stop(); if (N.GetForegroundWindow() == h || (N.GetWindowLong(h, -20) & 8) != 0) return; const uint how = N.NOSIZE | N.NOMOVE | N.NOACTIVATE | 0x4000; N.SetWindowPos(h, N.TOPMOST, 0, 0, 0, 0, how); N.SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, how); }; t.Start();
        }
        /// The list of windows goes away again when the drag ends or moves on without choosing.
        public static void Watch(Flyout f)
        {
            if (watch != null) watch.Stop(); if (f == null) return; int me = Process.GetCurrentProcess().Id; var last = DateTime.UtcNow; var t = watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
            t.Tick += delegate
            {
                if (f.Gone || Flyout.Open != f) { t.Stop(); return; } POINT p; N.GetCursorPos(out p); uint who; N.GetWindowThreadProcessId(N.WindowFromPoint(p), out who); if (who == me) last = DateTime.UtcNow;
                if (!Held || (DateTime.UtcNow - last).TotalMilliseconds > 700) { t.Stop(); f.Shut(); }
            };
            t.Start();
        }
    }
}
