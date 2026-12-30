// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Moonbar
{
    /// The live pictures of an app's windows above its icon, as on the Windows taskbar. It never takes the keyboard from the app in use.
    class Peek : Window
    {
        [StructLayout(LayoutKind.Sequential)] struct PROPS { public int flags; public RECT to, from; public byte opacity; public int visible, client; }
        [DllImport("dwmapi")] static extern int DwmRegisterThumbnail(IntPtr to, IntPtr from, out IntPtr t);
        [DllImport("dwmapi")] static extern int DwmUnregisterThumbnail(IntPtr t);
        [DllImport("dwmapi")] static extern int DwmQueryThumbnailSourceSize(IntPtr t, out SIZE s);
        [DllImport("dwmapi")] static extern int DwmUpdateThumbnailProperties(IntPtr t, ref PROPS p);
        class Shot { public IntPtr Win, Pic; public SIZE Size; public TextBlock Title; public Border Room; public RECT At; }

        public static Peek Open; static DispatcherTimer soon; static AppButton next;
        public readonly AppButton Of; readonly BarWindow bar; readonly Theme T; readonly List<Shot> shots = new List<Shot>(); readonly Grid host = new Grid(); readonly DispatcherTimer watch; Backdrop back; IntPtr hwnd; DateTime inside = DateTime.UtcNow; bool pressed = true, gone; int ticks;
        /// Opened by a click rather than by hovering, so it stays until something else is clicked.
        public bool Kept;

        // ---- when to show ------------------------------------------------
        public static void Hover(BarWindow b, AppButton a)
        {
            next = a; if (soon != null) soon.Stop(); if (Drag.On || Flyout.Open != null) return;
            soon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Open != null ? 90 : 420) }; soon.Tick += delegate
            {
                soon.Stop(); if (next != a || !a.IsMouseOver || Drag.On || Flyout.Open != null || b.Hidden_ || (Open != null && Open.Of == a)) return;
                if (a.Item.Running) Show(b, a, false); else Shut();
            }; soon.Start();
        }
        public static void Unhover(AppButton a) { if (next == a) { next = null; if (soon != null) soon.Stop(); } }
        /// A click on an app with several windows shows their pictures, and a second click puts them away.
        public static void Toggle(BarWindow b, AppButton a) { Cancel(); if (Open != null && Open.Of == a) { if (Open.Kept) Shut(); else Open.Kept = true; return; } Flyout.CloseAny(); Show(b, a, true); }
        static void Cancel() { next = null; if (soon != null) soon.Stop(); }
        public static void Shut() { Cancel(); if (Open != null) Open.End(); }
        /// Keeps up with windows that opened or closed meanwhile.
        public static void Sync() { if (Open != null) Open.Update(); }
        static void Show(BarWindow b, AppButton a, bool keep)
        {
            var old = Open; try
            {
                double each = b.Mon.Rc.W / b.Mon.Dpi / Store.S.PanelScale() / a.Item.Wins.Count; if (each < 118) { if (old != null) old.End(); if (keep) Panels.Windows(b, a, a.Item); return; } // too many to make out; Windows shows a list then too
                Open = new Peek(b, a, keep, old != null && old.bar == b ? old.back : null); if (old != null) old.End();
            }
            catch (Exception e) { Open = null; if (old != null) old.End(); Store.Log(e); }
        }
        void End() { if (gone) return; gone = true; if (Open == this) Open = null; watch.Stop(); foreach (var s in shots) DwmUnregisterThumbnail(s.Pic); shots.Clear(); Close(); }

        // ---- the window --------------------------------------------------
        const int Pad = 22;
        Peek(BarWindow b, AppButton a, bool keep, Backdrop known)
        {
            bar = b; Of = a; Kept = keep; T = b.T; Title = "Moonbar windows"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.Manual; FontFamily = T.Face; UseLayoutRounding = true;
            var m = b.Mon; Left = m.Rc.Left / m.Dpi; Top = m.Rc.Top / m.Dpi; Width = Height = 10; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); Content = host;
            back = known ?? Behind(); SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle; N.SetWindowLong(hwnd, -20, N.GetWindowLong(hwnd, -20) | 0x08000000 | 0x80);
                HwndSource.FromHwnd(hwnd).AddHook(delegate(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done) { if (msg == 0x21) { done = true; return (IntPtr)3; } return IntPtr.Zero; }); Fill();
            };
            watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) }; watch.Tick += delegate { Watch(); }; Show(); watch.Start();
        }
        double Sc { get { return Store.S.PanelScale(); } }
        /// How far the bar and a fully swollen icon reach in from the edge of the screen.
        double Clear { get { bool mac = T.Layout == BarLayout.Mac; double plain = bar.ReserveDip / bar.Sc; return (Store.S.Magnify && U.Motion ? Math.Max(plain, T.Margin + T.Icon * (mac ? 1.75 : T.Retro ? 1.2 : 1.95) + (mac ? 22 : 12)) : plain) * bar.Sc + 4; } }
        Backdrop Behind()
        {
            if (!T.Blur) return null; if (!T.Liquid || App.Preview) return T.Liquid ? Backdrops.Edge(bar.Mon, bar.Top_) : Backdrops.Screen(bar.Mon);
            var r = bar.Mon.Rc; int deep = Math.Min(r.H, (int)((Clear + 280 * Sc) * bar.Mon.Dpi)); var p = new Backdrop(); Backdrops.Grab(p, bar.Top_ ? new RECT(r.Left, r.Top, r.Right, r.Top + deep) : new RECT(r.Left, r.Bottom - deep, r.Right, r.Bottom)); Backdrops.Frost(p, new byte[p.Near.Length]); return p;
        }
        void Fill()
        {
            foreach (var s in shots) DwmUnregisterThumbnail(s.Pic); shots.Clear(); host.Children.Clear(); var wins = Of.Item.Wins; if (wins.Count == 0) { Dispatcher.BeginInvoke(new Action(End)); return; }
            double k = bar.Mon.Dpi, sc = Sc, full = bar.Mon.Rc.W / k / sc - 24, most = Math.Min(236, (full - 12) / wins.Count - 22), tall = Math.Min(146, most * .62); var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6) };
            foreach (var h in wins)
            {
                var w = h; var s = new Shot { Win = w }; if (DwmRegisterThumbnail(hwnd, w, out s.Pic) != 0) s.Pic = IntPtr.Zero; else DwmQueryThumbnailSourceSize(s.Pic, out s.Size); shots.Add(s);
                double z = s.Size.cx > 0 && s.Size.cy > 0 ? Math.Min(1 / k / sc, Math.Min(most / s.Size.cx, tall / s.Size.cy)) : 0, pw = Math.Max(1, s.Size.cx * z), ph = Math.Max(1, s.Size.cy * z);
                s.Title = U.Tx(T, N.Title(w), 12); s.Title.Margin = new Thickness(8, 0, 6, 0); var close = U.Named(new Tap(T, new Ico("xmark", 12, T.Text), delegate { AppTracker.Close(w); }) { Padding = new Thickness(5), Focusable = false, VerticalAlignment = VerticalAlignment.Center, Rad = new CornerRadius(Math.Min(6, T.Radius)) }, "Close window");
                var top = new DockPanel { Height = 24, Margin = new Thickness(0, 0, 0, 7) }; var icon = new Image { Source = Of.Item.Icon, Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality); DockPanel.SetDock(close, Dock.Right); top.Children.Add(icon); top.Children.Add(close); top.Children.Add(s.Title);
                s.Room = new Border { Width = pw, Height = ph, Background = s.Pic == IntPtr.Zero || z == 0 ? null : C.B(C.A(Colors.Black, .01)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; if (z == 0) s.Room.Child = new Image { Source = Of.Item.Icon, Width = 48, Height = 48 };
                var g = new Grid { Height = tall }; g.Children.Add(s.Room); if (z == 0) { s.Room.Width = 100; s.Room.Height = tall; } var all = new DockPanel { Width = Math.Max(96, Math.Max(pw, z == 0 ? 100 : 0)) }; DockPanel.SetDock(top, Dock.Top); all.Children.Add(top); all.Children.Add(g);
                var card = U.Named(new Tap(T, all, delegate { Shut(); AppTracker.Activate(w); }) { Padding = new Thickness(10, 6, 10, 10), Focusable = false, Rad = new CornerRadius(T.Radius < 8 ? T.Radius : 11) }, N.Title(w)); if (w == AppTracker.Foreground) card.Bg = C.B(T.Soft);
                card.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; Panels.WindowMenuOf(bar, w); }; card.MouseDown += delegate(object o, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Middle) { e.Handled = true; AppTracker.Close(w); } }; row.Children.Add(card);
            }
            var glass = new GlassPanel(T, back) { Radius = T.Radius < 8 ? T.Radius : 17, Shadow = 14, Panel = true }; var body = new Grid { Margin = new Thickness(Pad) }; body.Children.Add(glass); body.Children.Add(row); body.LayoutTransform = new ScaleTransform(sc, sc); host.Children.Add(body); host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var r = bar.Mon.Rc; int wide = (int)Math.Ceiling(host.DesiredSize.Width * k), high = (int)Math.Ceiling(host.DesiredSize.Height * k), edge = (int)(Pad * sc * k) - (int)(8 * k); int x = (int)Of.PointToScreen(new Point(Of.ActualWidth / 2, 0)).X - wide / 2; x = Math.Max(r.Left - edge, Math.Min(r.Right + edge - wide, x));
            int reach = (int)(Clear * k) - (int)(Pad * sc * k), y = bar.Top_ ? r.Top + reach : r.Bottom - reach - high; Width = wide / k; Height = high / k; N.SetWindowPos(hwnd, N.TOPMOST, x, y + (App.Preview ? App.Away : 0), wide, high, N.NOACTIVATE); UpdateLayout(); Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Paint)); Paint();
        }
        /// Tells Windows where each live picture goes.
        void Paint()
        {
            if (gone) return; RECT me; N.GetWindowRect(hwnd, out me); foreach (var s in shots)
            {
                if (s.Pic == IntPtr.Zero || s.Size.cx <= 0 || PresentationSource.FromVisual(s.Room) == null) continue; var a = s.Room.PointToScreen(new Point(0, 0)); var b = s.Room.PointToScreen(new Point(s.Room.ActualWidth, s.Room.ActualHeight));
                var at = new RECT((int)Math.Round(a.X) - me.Left, (int)Math.Round(a.Y) - me.Top, (int)Math.Round(b.X) - me.Left, (int)Math.Round(b.Y) - me.Top); if (at.Left == s.At.Left && at.Top == s.At.Top && at.Right == s.At.Right && at.Bottom == s.At.Bottom) continue; s.At = at;
                var p = new PROPS { flags = 1 | 4 | 8, to = at, opacity = 255, visible = 1 }; DwmUpdateThumbnailProperties(s.Pic, ref p);
            }
        }
        void Update()
        {
            if (gone) return; var w = Of.Item.Wins; if (w.Count == 0 || !Of.IsVisible || PresentationSource.FromVisual(Of) == null) { End(); return; } if (!w.SequenceEqual(shots.Select(s => s.Win))) Fill();
        }
        bool Holds(POINT p) { RECT r; N.GetWindowRect(hwnd, out r); int e = (int)((Pad - 4) * Sc * bar.Mon.Dpi); return p.X >= r.Left + e && p.X < r.Right - e && p.Y >= r.Top + e && p.Y < r.Bottom - e; }
        /// Between the icon and the pictures the pointer crosses a gap, so leaving counts only after a moment.
        void Watch()
        {
            if (gone || App.Preview) return; if (Drag.On || Flyout.Open != null || bar.Hidden_ || PresentationSource.FromVisual(Of) == null) { End(); return; }
            POINT p; N.GetCursorPos(out p); bool on = Holds(p), icon = Of.IsMouseOver; if (on || icon) inside = DateTime.UtcNow; bool down = ((N.GetAsyncKeyState(1) | N.GetAsyncKeyState(2)) & 0x8000) != 0;
            if (down && !pressed && !on && !icon) { End(); return; } pressed = down; if (!Kept && (DateTime.UtcNow - inside).TotalMilliseconds > 320) { End(); return; }
            if (++ticks % 8 != 0) return; foreach (var s in shots)
            {
                if (!N.IsWindow(s.Win)) { AppTracker.Refresh(); return; } var t = N.Title(s.Win); if (t != s.Title.Text) s.Title.Text = t;
                SIZE z; if (s.Pic != IntPtr.Zero && DwmQueryThumbnailSourceSize(s.Pic, out z) == 0 && (z.cx != s.Size.cx || z.cy != s.Size.cy)) { Fill(); return; }
            }
        }
    }
}
