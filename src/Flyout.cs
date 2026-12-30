// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Moonbar
{
    class Flyout : Window
    {
        public static Flyout Open; public readonly string Kind; public readonly Theme T; public Action Tick; readonly Grid host; bool closing, over; readonly List<Glow> glows = new List<Glow>(); IntPtr hwnd; readonly bool side; readonly TranslateTransform slide = new TranslateTransform(); public Backdrop Back;
        public readonly List<GlassPanel> Panes = new List<GlassPanel>(); public bool Gone { get { return over; } }
        public FrameworkElement Body { get { return host; } }
        public static void CloseAny() { if (Open != null) Open.Shut(); }
        public static void Show(BarWindow bar, FrameworkElement anchor, string kind, double width, Func<Flyout, FrameworkElement> build, bool alignLeft = false, bool side = false, POINT? at = null, bool bare = false, double round = 0)
        {
            Peek.Shut(); if (Open != null) { bool same = Open.Kind == kind; Open.Shut(); if (same) return; }
            try { Open = new Flyout(bar, anchor, kind, width, build, alignLeft, side, at, bare, round); } catch (Exception e) { Open = null; Store.Log(e); }
        }
        Flyout(BarWindow bar, FrameworkElement anchor, string kind, double width, Func<Flyout, FrameworkElement> build, bool alignLeft, bool side, POINT? at, bool bare, double round)
        {
            this.side = side;
            Kind = kind; T = Theme.Cur; Title = "Moonbar " + kind; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.Manual; FontFamily = T.Face; UseLayoutRounding = true;
            var m = bar.Mon; double k = m.Dpi, sc = Store.S.PanelScale(); const int pad = 26; bool top = bar.Top_; int reserve = (int)(bar.ReserveDip * k), other = (int)(OtherReserve(bar) * k);
            int w = (int)((width + pad * 2) * k * sc), h = m.Rc.H - reserve - other; int cx = m.Rc.Left + m.Rc.W / 2;
            if (anchor != null && PresentationSource.FromVisual(anchor) != null) cx = (int)anchor.PointToScreen(new Point(alignLeft ? 0 : anchor.ActualWidth / 2, 0)).X; else alignLeft = false;
            int x = alignLeft ? cx - (int)(pad * k * sc) : cx - w / 2, inset = (int)((pad - 10) * k * sc); x = Math.Max(m.Rc.Left - inset, Math.Min(m.Rc.Right - w + inset, x));
            if (side) x = m.Rc.Right - w + (int)((pad - 14) * k * sc); bool below = top;
            if (at != null) { x = Math.Min(at.Value.X - (int)(pad * k * sc), m.Rc.Right - w + inset); below = at.Value.Y < m.Rc.Top + m.Rc.H * .55; }
            Back = T.Liquid ? Backdrops.Pane(m, x, w) : T.Blur ? Backdrops.Screen(m) : null; var glass = new GlassPanel(T, Back) { Slide = slide, Radius = T.Radius < 8 ? T.Radius : round > 0 ? round : Math.Max(18, Math.Min(26, T.Radius + 4)), Shadow = 18, Panel = true };
            host = new Grid { Margin = new Thickness(pad, below ? 8 : pad, pad, below ? pad : 8), VerticalAlignment = below ? VerticalAlignment.Top : VerticalAlignment.Bottom }; if (!side && !bare) { host.Children.Add(glass); Panes.Add(glass); if (T.Liquid) { var l = new Glow(T, glass.Radius); glows.Add(l); host.Children.Add(l); } } host.Children.Add(build(this)); if (side) { host.VerticalAlignment = VerticalAlignment.Stretch; host.Margin = new Thickness(0, top ? 8 : 14, 0, top ? 14 : 0); }
            if (sc != 1) host.LayoutTransform = new ScaleTransform(sc, sc);
            var root = new Grid(); root.Children.Add(host); Content = root; Left = x / k; Top = m.Rc.Top / k; Width = w / k; Height = h / k; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); Resources.MergedDictionaries.Add(U.ScrollStyle());
            SourceInitialized += delegate { hwnd = new WindowInteropHelper(this).Handle; N.SetWindowLong(hwnd, -20, N.GetWindowLong(hwnd, -20) | 0x80); int y0 = top ? m.Rc.Top + reserve : m.Rc.Top + other; if (at != null) { int g = (int)(8 * k * sc); if (below) { h = m.Rc.Bottom - (at.Value.Y - g); y0 = at.Value.Y - g; } else { y0 = m.Rc.Top; h = at.Value.Y + g - m.Rc.Top; } } if (App.Preview) y0 += App.Away; N.SetWindowPos(hwnd, N.TOPMOST, x, y0, w, h, N.NOACTIVATE); };
            if (kind.StartsWith("win:")) { Tap lit = null; Carry.Enable(this, d => Carry.Up<Tap>(d), e => ((Tap)e).Held, e => { var on = e == null ? null : Carry.Up<Tap>(e.OriginalSource as DependencyObject); if (on == lit) return; if (lit != null) lit.Bg = Brushes.Transparent; lit = on; if (lit != null) lit.Bg = lit.Over; }, 450); }
            Closed += delegate { over = true; App.Tidy(15); }; Glow.Follow(this, glows); if (side) slide.X = width; else slide.Y = top ? -14 : 14; host.RenderTransform = slide; host.Opacity = side ? 1 : 0;
            Deactivated += delegate { Dispatcher.BeginInvoke(new Action(delegate { if ((DateTime.UtcNow - asked).TotalSeconds < 2) Wait(); else Shut(); })); }; PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { Shut(); e.Handled = true; } };
            if (App.Preview) { ShowActivated = false; base.Show(); slide.X = slide.Y = 0; host.Opacity = 1; return; }
            if (T.Liquid && Store.S.LiveGlass) { SourceInitialized += delegate { Live.Hide(this, hwnd); if (!side && U.Motion && Live.Ready) foreach (var p in Panes) p.Feel.Appear(); }; ContentRendered += delegate { Live.Run(this, hwnd, m.Rc); }; }
            base.Show(); if (!N.SetForegroundWindow(hwnd)) { N.Keys(0xE8); N.SetForegroundWindow(hwnd); } Activate();
            U.Anim(host, OpacityProperty, 1, 150); U.Anim(slide, side ? TranslateTransform.XProperty : TranslateTransform.YProperty, 0, side ? 340 : 240, side ? new QuinticEase { EasingMode = EasingMode.EaseOut } : null);
        }
        uint guest; DateTime asked; DispatcherTimer wait;
        /// An app is about to show the menu of its tray icon. That menu has to come to the front, which must not close this panel.
        public void Host(uint pid) { guest = pid; asked = DateTime.UtcNow; }
        /// While that menu has the front, the panel stays until a click lands outside both, or another window or program comes forward.
        void Wait()
        {
            if (wait != null || closing) return; N.GetAsyncKeyState(1); N.GetAsyncKeyState(2); wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) }; Action done = delegate { wait.Stop(); wait = null; }; Closed += delegate { if (wait != null) done(); };
            wait.Tick += delegate
            {
                if (closing) { done(); return; } if (IsActive) { done(); return; } var f = N.GetForegroundWindow(); uint who = 0; if (f != IntPtr.Zero) N.GetWindowThreadProcessId(f, out who);
                bool other = f != IntPtr.Zero && f != hwnd && (who != guest || (N.IsWindowVisible(f) && (N.GetWindowLong(f, -16) & 0xC00000) == 0xC00000)); // someone else, or a real window of the same app
                bool press = ((N.GetAsyncKeyState(1) | N.GetAsyncKeyState(2)) & 0x8001) != 0, away = false; if (press) { POINT p; N.GetCursorPos(out p); uint at; N.GetWindowThreadProcessId(N.WindowFromPoint(p), out at); away = at != guest && at != (uint)Process.GetCurrentProcess().Id; } // our own bars answer their clicks themselves
                if (other && (DateTime.UtcNow - asked).TotalMilliseconds < 400) return; if (other || away) { done(); Shut(); }
            };
            wait.Start();
        }
        /// One free-standing piece of glass with something on it.
        public Grid Piece(UIElement on, double radius, double shadow = 6, bool lit = false) { var g = new Grid(); var p = new GlassPanel(T, Back) { Radius = radius, Shadow = shadow, Panel = true, Lit = lit, Slide = slide }; Panes.Add(p); g.Children.Add(p); if (T.Liquid) { var l = new Glow(T, radius); glows.Add(l); g.Children.Add(l); } g.Children.Add(on); if (on is Tap) Flex(g); return g; }
        /// Glass gives a little when pressed, and springs back.
        void Flex(Grid g)
        {
            if (!T.Liquid || !U.Motion || Access.Stark) return; var z = new ScaleTransform(1, 1); g.RenderTransform = z; g.RenderTransformOrigin = new Point(.5, .5); bool down = false;
            g.PreviewMouseLeftButtonDown += delegate { down = true; U.Anim(z, ScaleTransform.ScaleXProperty, 1.045, 130); U.Anim(z, ScaleTransform.ScaleYProperty, 1.06, 130); };
            Action up = delegate { if (!down) return; down = false; foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) U.Anim(z, p, 1, 460, new ElasticEase { Oscillations = 1, Springiness = 5 }); }; g.PreviewMouseLeftButtonUp += delegate { up(); }; g.MouseLeave += delegate { up(); };
        }
        static double OtherReserve(BarWindow b) { var o = App.Bars.FirstOrDefault(x => x != b && x.Mon.Name == b.Mon.Name); return o == null ? 0 : o.ReserveDip; }
        public void Shut() { if (closing) return; closing = true; if (Open == this) Open = null; if (!U.Motion) { Close(); return; } bool melt = !side && T.Liquid && Store.S.LiveGlass && Live.Ready; if (melt) foreach (var p in Panes) p.Feel.Vanish(); var a = new DoubleAnimation(side ? ActualWidth : 0, TimeSpan.FromMilliseconds(side ? 200 : melt ? 130 : 90)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } }; a.Completed += delegate { Close(); }; if (side) slide.BeginAnimation(TranslateTransform.XProperty, a); else host.BeginAnimation(OpacityProperty, a); }
    }

    static partial class Panels
    {
        // ---- menus -------------------------------------------------------
        class MI { public string Text, Icon; public Action Do; public ImageSource Img; public bool More, Stay, Off; public Action Held, Pin; public string PinTip; public Func<List<MI>> Alt; }
        static MI Line() { return new MI(); }
        static MI It(string icon, string text, Action a) { return new MI { Icon = icon, Text = text, Do = a }; }
        static void Menu(BarWindow b, FrameworkElement a, string kind, IEnumerable<MI> items, double width = 232, POINT? at = null)
        {
            Flyout.Show(b, a, kind, width, f => { var s = Rows(f.T, items, delegate { f.Shut(); }); f.ContentRendered += delegate { s.Focus(); }; return new ScrollViewer { Content = s, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, MaxHeight = Math.Max(300, b.Mon.Rc.H / b.Mon.Dpi / Store.S.PanelScale() - 190) }; }, b.Menu, false, at, false, 15); // items inset by 6 with corners of 9 follow the menu's own curve
        }
        static StackPanel Rows(Theme t, IEnumerable<MI> items, Action<MI> chosen)
        {
                var s = new StackPanel { Margin = new Thickness(6) }; s.Focusable = true; s.FocusVisualStyle = null;
                foreach (var i in items)
                {
                    var it = i; if (it.Text == null) { s.Children.Add(new Border { Height = 1, Background = C.B(t.Line), Margin = new Thickness(8, 5, 8, 5) }); continue; }
                    if (it.Do == null) { var h = U.Tx(t, it.Text, 12, true, true); h.Margin = new Thickness(11, 6, 11, 5); s.Children.Add(h); continue; }
                    FrameworkElement ic = it.Img != null ? (FrameworkElement)new Image { Source = it.Img, Width = 18, Height = 18 } : it.Icon != null ? new Ico(it.Icon, 16, t.Text, t.Accent) { Margin = new Thickness(1, 0, 1, 0) } : null;
                    var tx = U.Tx(t, it.Text, 13); tx.Margin = new Thickness(ic == null ? 2 : 10, 0, 0, 0); var g = new DockPanel(); if (ic != null) g.Children.Add(ic); if (it.More) { var ch = new Ico("chevron-right", 13, t.Muted); DockPanel.SetDock(ch, Dock.Right); g.Children.Add(ch); } Tap keep = null; if (it.Pin != null) { keep = U.Tip(new Tap(t, new Ico("pin", 13, t.Text), it.Pin) { Padding = new Thickness(5), Margin = new Thickness(4, -5, -4, -5), Opacity = 0, Focusable = false }, t, it.PinTip); DockPanel.SetDock(keep, Dock.Right); g.Children.Add(keep); } g.Children.Add(tx);
                    var tap = new Tap(t, g, delegate { chosen(it); it.Do(); }) { Padding = new Thickness(10, 7, 10, 7) }; if (t.Radius >= 8) tap.Rad = new CornerRadius(9); tap.Held = it.Held; U.Named(tap, it.Text); if (it.Off) { tap.IsEnabled = false; tap.Opacity = .4; }
                    if (keep != null) { tap.MouseEnter += delegate { keep.Opacity = 1; }; tap.MouseLeave += delegate { keep.Opacity = 0; }; }
                    if (it.Alt != null) { tap.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; var f = Flyout.Open; if (f != null) Over(f, it.Alt()); }; tap.KeyDown += delegate(object o, KeyEventArgs e) { var f = Flyout.Open; if (e.Key != Key.Apps || f == null) return; e.Handled = true; Over(f, it.Alt(), 250, tap); }; } s.Children.Add(tap);
                }
                s.PreviewKeyDown += delegate(object o, KeyEventArgs e) { var el = Keyboard.FocusedElement as UIElement; if (el == s && (e.Key == Key.Down || e.Key == Key.Up)) { s.MoveFocus(new TraversalRequest(e.Key == Key.Down ? FocusNavigationDirection.First : FocusNavigationDirection.Last)); e.Handled = true; return; } if (el != null && (e.Key == Key.Down || e.Key == Key.Up)) { el.MoveFocus(new TraversalRequest(e.Key == Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous)); e.Handled = true; } };
                return s;
        }
        static int menus;
        /// An app's right-click menu, as on the Windows taskbar: its own list first, then its name, the pin and closing. With Shift held, the window's own menu.
        public static void AppMenu(BarWindow b, FrameworkElement a, AppItem i)
        {
            var kind = "app:" + i.Key; if (Flyout.Open != null && Flyout.Open.Kind == kind) { Flyout.CloseAny(); return; } int n = ++menus;
            if (i.Key == "bin") { var empty = It("trash", "Empty Recycle Bin", ShellApps.EmptyBin); empty.Off = ShellApps.BinCount() == 0; Menu(b, a, kind, new[] { It("window", "Open", delegate { AppTracker.LaunchSoon(AppTracker.LaunchPath(i)); }), empty }, 250); return; }
            if ((N.GetAsyncKeyState(0x10) & 0x8000) != 0) { Menu(b, a, kind, i.Running ? WindowOptions(i.Wins) : AppCommands(i, true), 250); return; }
            var ids = AppTracker.Ids(i); ShellApps.Side(delegate // reading the list can wait on a slow disk, so the bar stays free
            {
                string id = ids.Count > 0 ? ids[0] : ""; var l = new List<Jump>(); foreach (var x in ids) { l = ShellApps.Jumps(x); if (l.Count > 0) { id = x; break; } }
                App.Ui(delegate { if (n == menus) { menus++; ShowApp(b, a, i, kind, id, l); } });
            });
            Later(900, delegate { if (n == menus) { menus++; ShowApp(b, a, i, kind, "", new List<Jump>()); } });
        }
        static void ShowApp(BarWindow b, FrameworkElement a, AppItem i, string kind, string id, List<Jump> jumps)
        {
            var l = JumpRows(id, jumps, i.Icon, delegate { Flyout.CloseAny(); AppMenu(b, a, i); }); if (l.Count > 0) l.Add(Line()); var path = AppTracker.LaunchPath(i);
            l.Add(new MI { Text = i.Name, Img = i.Icon, Do = delegate { AppTracker.LaunchSoon(path); }, Alt = () => AppCommands(i, false) });
            l.Add(It("pin", i.Pin != null ? "Unpin from taskbar" : "Pin to taskbar", delegate { AppTracker.TogglePin(i); }));
            if (i.Running) { var wins = i.Wins.ToList(); if (AppTracker.CanEnd) l.Add(It("circle-minus", "End task", delegate { AppTracker.End(wins); })); l.Add(It("xmark", wins.Count > 1 ? "Close all windows" : "Close window", delegate { foreach (var w in wins) AppTracker.Close(w); })); }
            if (App.Preview) Store.Log("menu of " + i.Name + ": " + id + ", " + string.Join(" ", jumps.GroupBy(j => j.Group).Select(g => g.Key + " " + g.Count(j => j.Name != "") + "/" + g.Count(j => j.Img != null)))); Menu(b, a, kind, l, 290);
        }
        /// The lines of an app's list, under their headings.
        static List<MI> JumpRows(string id, List<Jump> jumps, ImageSource icon, Action changed)
        {
            var l = new List<MI>(); string group = null; foreach (var x in jumps)
            {
                var j = x; if (j.Name == "") { if (l.Count > 0 && l[l.Count - 1].Do != null) l.Add(Line()); continue; } if (j.Group != group) { if (l.Count > 0 && l[l.Count - 1].Text == null) l.RemoveAt(l.Count - 1); l.Add(new MI { Text = group = j.Group }); }
                var m = new MI { Text = j.Name, Img = j.Img ?? icon, Do = delegate { ShellApps.Open(id, j); } }; if (!j.Task)
                {
                    m.PinTip = j.Pinned ? "Unpin from this list" : "Pin to this list"; if (changed != null) m.Pin = delegate { ShellApps.Change(id, j, false, changed); };
                    m.Alt = delegate
                    {
                        var o = new List<MI> { It("window", "Open", delegate { ShellApps.Open(id, j); }) }; if (changed != null) { o.Add(It("pin", m.PinTip, m.Pin)); if (j.Kept && !j.Pinned) o.Add(It("xmark", "Remove from this list", delegate { ShellApps.Change(id, j, true, changed); })); }
                        if (File.Exists(j.File)) o.Add(It("folder", "Open file location", delegate { Reveal(j.File); })); if (File.Exists(j.File) || Directory.Exists(j.File)) o.Add(It("circle-info", "Properties", delegate { AppTracker.Properties(j.File); })); return o;
                    };
                }
                l.Add(m);
            }
            if (l.Count > 0 && l[l.Count - 1].Text == null) l.RemoveAt(l.Count - 1); return l;
        }
        /// What Windows offers for the app itself, behind a second right-click on its name.
        static List<MI> AppCommands(AppItem i, bool pin)
        {
            var path = AppTracker.LaunchPath(i); var l = new List<MI> { It("window", "Open", delegate { AppTracker.LaunchSoon(path); }) }; bool file = File.Exists(path); var id = file ? "" : AppTracker.Ids(i).FirstOrDefault() ?? "";
            if (file) { l.Add(It("shield", "Run as administrator", delegate { AppTracker.Admin(path); })); l.Add(It("folder", "Open file location", delegate { Reveal(path); })); } else if (id != "" && ShellApps.Verbs(id).Contains("runas")) l.Add(It("shield", "Run as administrator", delegate { ShellApps.Do(id, "runas"); }));
            if (pin) l.Add(It("pin", i.Pin != null ? "Unpin from taskbar" : "Pin to taskbar", delegate { AppTracker.TogglePin(i); })); if (file) l.Add(It("circle-info", "Properties", delegate { AppTracker.Properties(path); })); return l;
        }
        /// The menu of one window, from its picture above the bar.
        public static void WindowMenuOf(BarWindow b, IntPtr h) { POINT p; N.GetCursorPos(out p); Menu(b, null, "window:" + h, WindowOptions(new List<IntPtr> { h }), 250, p); }
        /// What Windows shows for a right-click on Start.
        public static void PowerMenu(BarWindow b, FrameworkElement a)
        {
            Func<string, string, MI> go = (n, p) => It(null, n, delegate { AppTracker.LaunchSoon(p); }); var wt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\wt.exe"); bool has = File.Exists(wt); if (!has) wt = "powershell.exe"; var term = has ? "Terminal" : "Windows PowerShell";
            var l = new List<MI> { go("Installed apps", "ms-settings:appsfeatures") }; if ((System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0) l.Add(go("Mobility Center", "mblctr.exe"));
            l.AddRange(new[] { go("Power Options", "ms-settings:powersleep"), go("Event Viewer", "eventvwr.msc"), go("System", "ms-settings:about"), go("Device Manager", "devmgmt.msc"), go("Network Connections", "ms-settings:network"), go("Disk Management", "diskmgmt.msc"), go("Computer Management", "compmgmt.msc"), go(term, wt), It(null, term + " (Admin)", delegate { AppTracker.Admin(wt); }), Line(), go("Task Manager", "taskmgr.exe"), go("Settings", "ms-settings:"), go("File Explorer", "explorer.exe"), It(null, "Search", delegate { Start(b, b.Anchor("start") ?? a); }), It(null, "Run", ShellApps.RunBox), Line(), new MI { Text = "Shut down or sign out", More = true, Do = delegate { Later(120, delegate { Menu(b, a, "leave", new[] { It("door-open", "Sign out", delegate { Shell("/l"); }) }.Concat(PowerItems().Skip(1)), 232); }); } }, It(null, "Desktop", delegate { N.Keys(0x5B, 0x44); }) }); Menu(b, a, "power", l, 250);
        }
        static List<MI> WindowOptions(List<IntPtr> wins)
        {
            var w = wins.ToList(); if (w.Count > 1) return new List<MI> { It(null, "Cascade", delegate { AppTracker.Lay(w, 0); }), It(null, "Show windows stacked", delegate { AppTracker.Lay(w, 1); }), It(null, "Show windows side by side", delegate { AppTracker.Lay(w, 2); }), Line(), It(null, "Restore all windows", delegate { foreach (var x in w) N.ShowWindowAsync(x, 9); }), It(null, "Minimize all windows", delegate { foreach (var x in w) N.ShowWindowAsync(x, 6); }), Line(), It(null, "Close all windows", delegate { foreach (var x in w) AppTracker.Close(x); }) };
            var h = w[0]; bool small = N.IsIconic(h), big = N.IsZoomed(h); int style = N.GetWindowLong(h, -16); Action<int> tell = c => { AppTracker.Activate(h); N.PostMessage(h, 0x112, (IntPtr)c, IntPtr.Zero); }; var l = new List<MI> { It("window", "Restore", delegate { N.ShowWindowAsync(h, 9); }), It(null, "Move", delegate { tell(0xF010); }), It(null, "Size", delegate { tell(0xF000); }), It("minus", "Minimize", delegate { N.ShowWindowAsync(h, 6); }), It(null, "Maximize", delegate { N.ShowWindowAsync(h, 3); }), Line(), It("xmark", "Close", delegate { AppTracker.Close(h); }) };
            foreach (var x in l) x.Icon = null; l[0].Off = !small && !big; l[1].Off = small || big; l[2].Off = small || big || (style & 0x40000) == 0; l[3].Off = small || (style & 0x20000) == 0; l[4].Off = big || (style & 0x10000) == 0; return l;
        }
        public static void Windows(BarWindow b, FrameworkElement a, AppItem i) { Menu(b, a, "win:" + i.Key, new[] { new MI { Text = i.Name } }.Concat(i.Wins.Select(w => new MI { Text = N.Title(w), Img = i.Icon, Do = delegate { AppTracker.Activate(w); }, Held = delegate { Flyout.CloseAny(); Carry.Bring(w); } })), 320); }
        /// For the rare tray icon that Moonbar cannot pass clicks to. The Windows taskbar only comes back when asked for.
        public static void TrayMenu(TrayIcon i) { POINT p; N.GetCursorPos(out p); Menu(App.BarAtMouse(), null, "trayicon:" + i.Key, new[] { new MI { Text = i.Label }, It("window", "Open", delegate { AppTracker.LaunchSoon(i.Exe); }), It("inbox", "Show Windows tray icons", WinTaskbar.Peek) }, 250, p); }
        public static void BarMenu(BarWindow b)
        {
            var g = Theme.All.Where(t => t.Id != Store.S.Theme).ToList(); var pair = Theme.Cur.Pair; Menu(b, null, "bar", new[] { It("sliders", "Customise this bar", delegate { App.OpenSettings("Bar"); }), It("paintbrush", "Themes", delegate { App.OpenSettings(); }), pair != "" ? It("contrast", Theme.Get(pair).Name, delegate { App.SetTheme(pair); }) : It("color-palette-2", "Next theme", delegate { App.SetTheme(Theme.All[(Theme.All.IndexOf(Theme.Cur) + 1) % Theme.All.Count].Id); }), Line(), It("inbox", "Show Windows tray icons", WinTaskbar.Peek), It("gauge", "Task Manager", delegate { AppTracker.LaunchSoon("taskmgr.exe"); }), Line(), It("door-open", "Quit and bring Windows back", App.Quit) });
        }
        static MI[] PowerItems() { return new MI[] { It("lock", "Lock", delegate { N.LockWorkStation(); }), It("sleeping-time", "Sleep", delegate { N.SetSuspendState(false, false, false); }), It("refresh", "Restart", delegate { Shell("/r /t 0"); }), It("power-off", "Shut down", delegate { Shell("/s /t 0"); }) }; }
        static void Shell(string args) { Process.Start(new ProcessStartInfo("shutdown.exe", args) { UseShellExecute = false, CreateNoWindow = true }); }
        public static void SystemMenu(BarWindow b, FrameworkElement a) { Menu(b, a, "system", new[] { It("circle-info", "About this PC", delegate { AppTracker.LaunchSoon("ms-settings:about"); }), It("gear", "Windows Settings", delegate { AppTracker.LaunchSoon("ms-settings:"); }), It("paintbrush", "Themes and Moonbar settings", delegate { App.OpenSettings(); }), It("inbox", "Show Windows tray icons", WinTaskbar.Peek), Line() }.Concat(PowerItems())); }
        public static void ActiveMenu(BarWindow b, FrameworkElement a)
        {
            var h = AppTracker.Foreground; var it = AppTracker.Items.FirstOrDefault(i => i.Active); if (it == null) { SystemMenu(b, a); return; }
            Menu(b, a, "appmenu", new[] { It("plus", "New window", delegate { AppTracker.LaunchSoon(AppTracker.LaunchPath(it)); }), Line(), It("minus", "Minimise", delegate { N.ShowWindowAsync(h, 6); }), It("window", N.IsZoomed(h) ? "Restore size" : "Maximise", delegate { N.ShowWindowAsync(h, N.IsZoomed(h) ? 9 : 3); }), Line(), It("xmark", "Close window", delegate { AppTracker.Close(h); }) });
        }
        public static void GoMenu(BarWindow b, FrameworkElement a)
        {
            Func<string, string, string, MI> go = (ic, n, p) => It(ic, n, delegate { AppTracker.LaunchSoon(p); }); Menu(b, a, "go", new[] { go("house", "Home", "shell:MyComputerFolder"), go("monitor", "Desktop", "shell:Desktop"), go("folder", "Documents", "shell:Personal"), go("download", "Downloads", "shell:Downloads"), go("image", "Pictures", "shell:My Pictures"), go("music", "Music", "shell:My Music"), Line(), go("trash", "Recycle Bin", "shell:RecycleBinFolder") });
        }
        public static void WindowMenu(BarWindow b, FrameworkElement a) { var l = AppTracker.Items.SelectMany(i => i.Wins.Select(w => new MI { Text = N.Title(w), Img = i.Icon, Do = delegate { AppTracker.Activate(w); } })).Take(16).ToList(); if (l.Count == 0) l.Add(new MI { Text = "No open windows" }); l.Add(Line()); l.Add(It("monitor", "Show desktop", delegate { N.Keys(0x5B, 0x44); })); Menu(b, a, "windows", l, 320); }

        // ---- weather -----------------------------------------------------
        public static void WeatherPanel(BarWindow b, FrameworkElement a)
        {
            Weather.Poll(); Flyout.Show(b, a, "weather", 320, WeatherBody);
        }
        static FrameworkElement WeatherBody(Flyout f)
        {
            {
                var t = f.T; var s = new StackPanel { Margin = new Thickness(18, 16, 18, 16) };
                if (!Weather.Ready) { s.Children.Add(U.Tx(t, Store.S.Place == "" ? "Set your city" : "Loading weather", 16, true)); var m = U.Tx(t, Store.S.Place == "" ? "Add a city in settings to see the forecast here." : Weather.Error != "" ? Weather.Error : "Asking Open-Meteo for " + Store.S.Place + ".", 13, false, true); m.TextWrapping = TextWrapping.Wrap; m.Margin = new Thickness(0, 6, 0, 12); s.Children.Add(m); s.Children.Add(Solid(t, "Open settings", delegate { f.Shut(); App.OpenSettings("System"); })); return s; }
                var place = U.Tx(t, Store.S.Place, 13.5, true); var say = U.Tx(t, Weather.Text(Weather.Code), 12, false, true); place.HorizontalAlignment = say.HorizontalAlignment = HorizontalAlignment.Right; var pc = U.Col(place, say); pc.VerticalAlignment = VerticalAlignment.Center;
                s.Children.Add(U.Split(U.Row(new Ico(Weather.Icon(Weather.Code, Weather.Day), 34, t.Text, t.Accent2), U.M(U.Tx(t, Weather.Deg(Weather.Temp), 32, true), 12)), pc));
                Func<string, string, UIElement> fact = (n, v) => U.Row(U.Tx(t, n, 12, false, true), U.M(U.Tx(t, v, 12, true), 5)); var facts = U.Split(U.Row(fact("Feels like", Weather.Deg(Weather.Feels)), U.M((FrameworkElement)fact("Wind", Weather.Speed(Weather.Wind)), 16)), fact("Humidity", Weather.Humidity + "%")); s.Children.Add(U.M(facts, 0, 12, 0, 12));
                var hrs = Weather.Hours.Select(h => { var c = U.Col(U.Tx(t, h.T.ToString(Store.S.Hour24 ? "HH" : "h tt", CultureInfo.InvariantCulture), 11, false, true), U.M(new Ico(Weather.Icon(h.Code, h.Day), 18, t.Text, t.Accent2), 0, 7, 0, 7), U.Tx(t, Weather.Deg(h.Temp), 12.5, true)); foreach (FrameworkElement e in c.Children) e.HorizontalAlignment = HorizontalAlignment.Center; return (UIElement)c; }).ToArray(); s.Children.Add(U.Card(t, U.Cols(Math.Max(1, hrs.Length), hrs), 10));
                double lo = Weather.Days.Min(d => d.Lo), hi = Math.Max(lo + 1, Weather.Days.Max(d => d.Hi)); var list = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                foreach (var d in Weather.Days)
                {
                    var g = new Grid { Height = 26 }; foreach (var cw in new double[] { 86, 30, 36, 0, 36 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = cw == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(cw) }); var cells = new FrameworkElement[] { U.Tx(t, d.D.Date == DateTime.Today ? "Today" : d.D.ToString("dddd"), 12.5), new Ico(Weather.Icon(d.Code, true), 16, t.Text, t.Accent2), U.Tx(t, Weather.Deg(d.Lo), 12, false, true), null, U.Tx(t, Weather.Deg(d.Hi), 12, true) };
                    var bar = new Grid { Height = 4, VerticalAlignment = VerticalAlignment.Center }; double p0 = (d.Lo - lo) / (hi - lo), p1 = (d.Hi - lo) / (hi - lo); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(p0, GridUnitType.Star) }); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(.04, p1 - p0), GridUnitType.Star) }); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - p1, GridUnitType.Star) });
                    var tr = new Border { Background = C.B(t.Hover), CornerRadius = new CornerRadius(2) }; Grid.SetColumnSpan(tr, 3); bar.Children.Add(tr); var fl = new Border { Background = new LinearGradientBrush(t.Accent, t.Accent2, 0), CornerRadius = new CornerRadius(2) }; Grid.SetColumn(fl, 1); bar.Children.Add(fl); cells[3] = bar; cells[2].HorizontalAlignment = HorizontalAlignment.Left; cells[4].HorizontalAlignment = HorizontalAlignment.Right;
                    for (int i = 0; i < 5; i++) { Grid.SetColumn(cells[i], i); g.Children.Add(cells[i]); } list.Children.Add(g);
                }
                s.Children.Add(list); return s;
            }
        }
        public static Tap Solid(Theme t, string text, Action a) { var x = U.Tx(t, text, 13, true); x.Foreground = C.B(t.OnAccent); x.HorizontalAlignment = HorizontalAlignment.Center; return new Tap(t, x, a) { Bg = C.B(t.Accent), Padding = new Thickness(16, 8, 16, 8), Rad = new CornerRadius(Math.Min(10, t.Radius)), Over = C.B(C.A(Colors.White, .18)), Ring = C.B(t.Text) }; }
        static Tap Quiet(Theme t, string text, Action a) { var x = U.Tx(t, text, 12.5, true); x.HorizontalAlignment = HorizontalAlignment.Center; return new Tap(t, x, a) { Bg = C.B(t.Hover), Padding = new Thickness(12, 7, 12, 7), Rad = new CornerRadius(Math.Min(10, t.Radius)) }; }
        static Tap IcoBtn(Theme t, string icon, string name, double size, Action a) { return U.Tip(new Tap(t, new Ico(icon, size, t.Text), a) { Padding = new Thickness(7), Rad = new CornerRadius(Math.Min(9, t.Radius)) }, t, name); }

        // ---- quick settings ----------------------------------------------
        public static void Control(BarWindow b, FrameworkElement a)
        {
            Audio.Poll(); if (Theme.Cur.Liquid) { Flyout.Show(b, a, "control", 336, f => GlassControl(b, a, f), false, false, null, true); return; }
            Flyout.Show(b, a, "control", 320, delegate(Flyout f)
            {
                var t = f.T; var s = new StackPanel { Margin = new Thickness(12) }; Func<string, string, string, bool, Action, UIElement> tile = delegate(string ic, string n, string v, bool on, Action act)
                {
                    var dot = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(Math.Min(16, t.Radius)), Background = C.B(on ? t.Accent : t.Hover), Child = new Ico(ic, 17, on ? t.OnAccent : t.Text) }; ((Ico)dot.Child).HorizontalAlignment = HorizontalAlignment.Center; var tx = U.Col(U.Tx(t, n, 12.5, true), U.Tx(t, v, 11.5, false, true)); tx.Margin = new Thickness(9, 0, 0, 0); tx.VerticalAlignment = VerticalAlignment.Center; var d = new DockPanel(); d.Children.Add(dot); d.Children.Add(tx);
                    return U.Named(new Tap(t, d, delegate { f.Shut(); act(); }) { Bg = C.B(t.Soft), Padding = new Thickness(9), Margin = new Thickness(3), Rad = new CornerRadius(Math.Min(14, t.Radius)) }, n + ", " + v);
                };
                Func<string, Action> open = u => delegate { AppTracker.LaunchSoon(u); };
                s.Children.Add(U.Cols(2, tile(Stats.Icon, "Network", Stats.NetName, Stats.Online, open("ms-settings:network")), tile("layers", "Bluetooth", "Devices", false, open("ms-settings:bluetooth")), tile("speaker", "Sound", Audio.Device, Audio.Ok, open("ms-settings:sound")), tile("moon", "Night light", "Warmer colours", false, open("ms-settings:nightlight"))));
                Func<string, Slide, FrameworkElement> slider = delegate(string icon, Slide sl) { var g = new Grid { Margin = new Thickness(3, 6, 3, 0) }; g.Children.Add(sl); g.Children.Add(new Ico(icon, 16, t.OnAccent) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(8, 0, 0, 0) }); return g; };
                var bright = new Slide(t, "sun", .5, delegate(double v) { Brightness.Set(v); }); var br = slider("sun", bright); br.Visibility = Visibility.Collapsed; s.Children.Add(br); Brightness.Read(delegate(double v) { if (v >= 0) { bright.Value = v; bright.InvalidateVisual(); br.Visibility = Visibility.Visible; } });
                var vol = new Slide(t, "volume-up", Audio.Volume, delegate(double v) { Audio.Set(v); App.Changed(); }); s.Children.Add(slider("volume-up", vol)); f.Tick = delegate { if (!vol.Dragging && Math.Abs(vol.Value - Audio.Volume) > .005) { vol.Value = Audio.Volume; vol.InvalidateVisual(); } };
                Func<string, string, bool, Action, UIElement> sq = delegate(string ic, string n, bool on, Action act)
                {
                    var i = new Ico(ic, 18, on ? t.OnAccent : t.Text); i.HorizontalAlignment = HorizontalAlignment.Center; var x = U.Tx(t, n, 11); x.HorizontalAlignment = HorizontalAlignment.Center; x.Margin = new Thickness(0, 7, 0, 0); if (on) x.Foreground = C.B(t.OnAccent); return U.Named(new Tap(t, U.Col(i, x), delegate { f.Shut(); act(); }) { Bg = C.B(on ? t.Accent : t.Soft), Padding = new Thickness(2, 10, 2, 8), Margin = new Thickness(3), Rad = new CornerRadius(Math.Min(13, t.Radius)) }, n);
                };
                bool dark = (Demo.On ? t.Dark : DeviceTheme.WindowsIsDark()); var grid = U.Cols(4, sq(Audio.Muted ? "volume-xmark" : "volume-up", Audio.Muted ? "Unmute" : "Mute", Audio.Muted, delegate { Audio.Mute(!Audio.Muted); App.Changed(); }), sq("contrast", "Dark", dark, App.FlipDark), sq("bell", "Notices", false, delegate { N.Keys(0x5B, 0x4E); }), sq("inbox", "System tray", false, WinTaskbar.Peek)); s.Children.Add(U.M(grid, 0, 8)); var ticks = new List<Action>(); var volTick = f.Tick; s.Children.Add(U.M(TrayGrid(t, ticks, true), 3, 8, 3)); f.Tick = delegate { volTick(); foreach (var x in ticks) x(); };
                Tap pw = null; pw = IcoBtn(t, "power-off", "Power", 17, delegate { Menu(b, a, "power", PowerItems()); }); var foot = U.Row(IcoBtn(t, "lock", "Lock", 17, delegate { f.Shut(); N.LockWorkStation(); }), IcoBtn(t, "paintbrush", "Themes", 17, delegate { f.Shut(); App.OpenSettings(); }), IcoBtn(t, "gear", "Windows Settings", 17, delegate { f.Shut(); AppTracker.LaunchSoon("ms-settings:"); }), pw); foot.HorizontalAlignment = HorizontalAlignment.Right; s.Children.Add(U.M(foot, 0, 6)); return s;
            });
        }
        /// Quick settings as macOS lays out Control Centre: no plate, every control is its own piece of glass.
        static FrameworkElement GlassControl(BarWindow b, FrameworkElement a, Flyout f)
        {
            var t = f.T; var s = new StackPanel { Margin = new Thickness(0, 4, 0, 4) }; Func<string, Action> open = u => delegate { AppTracker.LaunchSoon(u); }; Func<FrameworkElement, FrameworkElement> gap = e => U.M(e, 5, 5, 5, 5);
            Func<string, string, string, bool, Action, UIElement> tile = delegate(string ic, string n, string v, bool on, Action act)
            {
                var dot = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Background = C.B(on ? t.Accent : C.A(t.Text, .16)), Child = new Ico(ic, 18, on ? t.OnDot : t.Text) { HorizontalAlignment = HorizontalAlignment.Center } }; var tx = U.Col(U.Tx(t, n, 13, true), U.Tx(t, v, 12, false, true)); tx.Margin = new Thickness(10, 0, 8, 0); tx.VerticalAlignment = VerticalAlignment.Center; var d = new DockPanel(); d.Children.Add(dot); d.Children.Add(tx);
                return gap(f.Piece(U.Named(new Tap(t, d, delegate { f.Shut(); act(); }) { Padding = new Thickness(10), Rad = new CornerRadius(28) }, n + ", " + v), 28));
            };
            s.Children.Add(U.Cols(2, tile(Stats.Icon, "Network", Stats.NetName, Stats.Online, open("ms-settings:network")), tile("layers", "Bluetooth", "Devices", false, open("ms-settings:bluetooth")), tile("speaker", "Sound", Audio.Device, Audio.Ok, open("ms-settings:sound")), tile("moon", "Night light", "Warmer colours", false, open("ms-settings:nightlight"))));
            Func<string, string, Slide, FrameworkElement> slider = delegate(string name, string icon, Slide sl)
            {
                sl.Glass = true; sl.Height = 20; var d = new DockPanel { Margin = new Thickness(0, 7, 0, 0) }; d.Children.Add(new Ico(icon, 17, t.Text)); d.Children.Add(U.M(sl, 10)); var c = U.Col(U.Tx(t, name, 13, true), d); c.Margin = new Thickness(16, 11, 16, 11); return gap(f.Piece(c, 24));
            };
            var bright = new Slide(t, "sun", .5, delegate(double v) { Brightness.Set(v); }); var br = slider("Display", "sun", bright); br.Visibility = Visibility.Collapsed; s.Children.Add(br); Brightness.Read(delegate(double v) { if (v >= 0) { bright.Value = v; bright.InvalidateVisual(); br.Visibility = Visibility.Visible; } });
            var vol = new Slide(t, "volume-up", Audio.Volume, delegate(double v) { Audio.Set(v); App.Changed(); }); s.Children.Add(slider("Volume", "volume-up", vol));
            Func<string, string, bool, Action, UIElement> sq = delegate(string ic, string n, bool on, Action act)
            {
                // switched on, a tile turns to white glass with the accent on its icon
                var i = new Ico(ic, 20, on ? C.Mix(t.Accent, Colors.Black, .12) : t.Text) { HorizontalAlignment = HorizontalAlignment.Center }; var x = U.Tx(t, n, 11.5); x.HorizontalAlignment = HorizontalAlignment.Center; x.Margin = new Thickness(0, 7, 0, 0); if (on) x.Foreground = C.B(C.Hex("#1D1D1F"));
                return gap(f.Piece(U.Named(new Tap(t, U.Col(i, x), delegate { f.Shut(); act(); }) { Padding = new Thickness(1, 13, 1, 11), Rad = new CornerRadius(22) }, n), 22, 6, on));
            };
            s.Children.Add(U.Cols(4, sq(Audio.Muted ? "volume-xmark" : "volume-up", Audio.Muted ? "Unmute" : "Mute", Audio.Muted, delegate { Audio.Mute(!Audio.Muted); App.Changed(); }), sq("contrast", "Dark", (Demo.On ? t.Dark : DeviceTheme.WindowsIsDark()), App.FlipDark), sq("bell", "Notices", false, delegate { N.Keys(0x5B, 0x4E); }), sq("inbox", "System tray", false, WinTaskbar.Peek)));
            var ticks = new List<Action>(); s.Children.Add(gap(f.Piece(U.M(TrayGrid(t, ticks, false), 16, 13, 14, 12), 24)));
            Tap pw = null; pw = IcoBtn(t, "power-off", "Power", 17, delegate { Menu(b, a, "power", PowerItems()); }); var foot = U.Row(IcoBtn(t, "lock", "Lock", 17, delegate { f.Shut(); N.LockWorkStation(); }), IcoBtn(t, "paintbrush", "Themes", 17, delegate { f.Shut(); App.OpenSettings(); }), IcoBtn(t, "gear", "Windows Settings", 17, delegate { f.Shut(); AppTracker.LaunchSoon("ms-settings:"); }), pw); foreach (Tap x in foot.Children) { x.Rad = new CornerRadius(16); x.Margin = new Thickness(2, 0, 2, 0); }
            foot.Margin = new Thickness(6, 4, 6, 4); var fp = gap(f.Piece(foot, 20)); fp.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(fp);
            f.Tick = delegate { if (!vol.Dragging && Math.Abs(vol.Value - Audio.Volume) > .005) { vol.Value = Audio.Volume; vol.InvalidateVisual(); } foreach (var x in ticks) x(); }; return s;
        }
        static void Later(int ms, Action a) { var d = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; d.Tick += delegate { d.Stop(); a(); }; d.Start(); }

        // ---- other apps' tray icons ---------------------------------------
        public static void TrayPanel(BarWindow b, FrameworkElement a) { Flyout.Show(b, a, "tray", 236, delegate(Flyout f) { var ticks = new List<Action>(); var g = U.Split(TrayGrid(f.T, ticks, false, true), IcoBtn(f.T, "gear", "Choose which icons stay visible", 15, delegate { f.Shut(); AppTracker.LaunchSoon("ms-settings:taskbar"); })); f.Tick = delegate { foreach (var x in ticks) x(); }; return U.M(g, 14, 14, 14, 12); }); }
        public static Tap TrayButton(Theme t, TrayIcon i, double size, double box)
        {
            bool twice = false; var im = new Image { Source = i.Img, Width = size, Height = size }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); var b = new Tap(t, im, delegate { Tray.Click(i, false, twice); }) { Width = box, Height = box, Padding = new Thickness(0), Rad = new CornerRadius(Math.Min(8, t.Radius)) }; im.HorizontalAlignment = HorizontalAlignment.Center;
            b.PreviewMouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { twice = e.ClickCount == 2; }; b.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; if (i.Msg != 0 && Flyout.Open != null) Flyout.Open.Host(i.Pid); Tray.Click(i, true, false); }; return U.Tip(b, t, i.Label);
        }
        static FrameworkElement TrayGrid(Theme t, List<Action> ticks, bool card, bool rest = false)
        {
            var slot = new ContentControl { Focusable = false }; int seen = -1; Action draw = delegate
            {
                var l = Tray.Shown(); if (rest) l = l.Where(x => !x.Promoted).ToList(); if (seen == Tray.Version || Drag.On) return; seen = Tray.Version; var w = new WrapPanel { Margin = new Thickness(-4, 4, -4, -4) };
                foreach (var i in l) { var b = TrayButton(t, i, 20, 34); w.Children.Add(b); if (rest) Tray.Draggable(b, i, 20, w); } if (rest) w.MinHeight = 34;
                var head = U.Tx(t, l.Count == 0 ? rest ? "Drag icons here to hide them" : "No background apps right now" : rest ? "Hidden icons" : "Background apps", 12, l.Count > 0, true); slot.Content = Frame(t, U.Col(head, w), 11, card);
            }; ticks.Add(draw); draw(); return slot;
        }

        // ---- home panel --------------------------------------------------
        public static void Hub(BarWindow b, FrameworkElement a)
        {
            NowPlaying.Poll(); Flyout.Show(b, a, "hub", 372, delegate(Flyout f)
            {
                var t = f.T; var s = new StackPanel { Margin = new Thickness(16) }; var now = App.Now; string hi = now.Hour < 5 ? "Good night" : now.Hour < 12 ? "Good morning" : now.Hour < 18 ? "Good afternoon" : "Good evening"; var clock = U.Tx(t, U.Time(now), 24, true);
                s.Children.Add(U.Split(U.Col(U.Tx(t, hi, 15.5, true), U.Tx(t, now.ToString("dddd, MMMM d"), 12, false, true)), U.Row(clock, U.M(IcoBtn(t, "gear", "Moonbar settings", 16, delegate { f.Shut(); App.OpenSettings(); }), 6))));
                var ticks = new List<Action>(); s.Children.Add(U.M(MediaCard(t, ticks, true), 0, 12)); s.Children.Add(U.M(TimerCard(t, ticks, true), 0, 8)); s.Children.Add(U.M(TodoList(t), 0, 12)); s.Children.Add(U.M(Calendar(t), 0, 14)); f.Tick = delegate { clock.Text = U.Time(App.Now); foreach (var x in ticks) x(); }; f.Tick(); return s;
            });
        }
        static FrameworkElement Frame(Theme t, UIElement c, double pad, bool card) { return card ? U.Card(t, c, pad) : (FrameworkElement)new Border { Child = c }; }
        static string Span(TimeSpan s) { return s.TotalHours >= 1 ? (int)s.TotalHours + s.ToString("\\:mm\\:ss") : s.ToString("m\\:ss"); }
        static FrameworkElement MediaCard(Theme t, List<Action> ticks, bool card)
        {
                var slot = new ContentControl { Focusable = false }; string shown = null; Slide pos = null; TextBlock at = null, len = null; Action draw = delegate
                {
                    string k = NowPlaying.Has + NowPlaying.Title + NowPlaying.Playing + (NowPlaying.Art != null); if (k == shown) return; shown = k; pos = null;
                    if (!NowPlaying.Has) { slot.Content = Frame(t, U.Row(new Ico("music", 18, t.Muted), U.M(U.Tx(t, "Nothing is playing right now", 12, false, true), 10)), 12, card); return; }
                    var art = new Border { Width = 74, Height = 74, CornerRadius = new CornerRadius(Math.Min(10, t.Radius)), Background = NowPlaying.Art != null ? (Brush)new ImageBrush(NowPlaying.Art) { Stretch = Stretch.UniformToFill } : C.B(t.Hover) }; if (NowPlaying.Art == null) art.Child = new Ico("music", 26, t.Accent) { HorizontalAlignment = HorizontalAlignment.Center };
                    var play = new Tap(t, new Ico(NowPlaying.Playing ? "media-pause" : "media-play", 16, t.OnAccent) { HorizontalAlignment = HorizontalAlignment.Center }, NowPlaying.Toggle) { Bg = C.B(t.Accent), Width = 34, Height = 34, Rad = new CornerRadius(t.Radius < 8 ? t.Radius : 17), Margin = new Thickness(8, 0, 8, 0) }; U.Named(play, NowPlaying.Playing ? "Pause" : "Play");
                    pos = new Slide(t, "position", 0, NowPlaying.Seek) { Thin = true, Height = 14, Margin = new Thickness(0, 6, 0, 0) }; at = U.Tx(t, "", 11, false, true); len = U.Tx(t, "", 11, false, true); at.HorizontalAlignment = HorizontalAlignment.Left; len.HorizontalAlignment = HorizontalAlignment.Right; var ctl = U.Row(IcoBtn(t, "media-previous", "Previous", 16, NowPlaying.Prev), play, IcoBtn(t, "media-next", "Next", 16, NowPlaying.Next)); ctl.HorizontalAlignment = HorizontalAlignment.Center; var line = new Grid(); line.Children.Add(at); line.Children.Add(len); line.Children.Add(ctl);
                    var d = new DockPanel(); d.Children.Add(art); d.Children.Add(U.M(U.Col(U.Tx(t, NowPlaying.Title, 13.5, true), U.Tx(t, NowPlaying.Artist, 12, false, true), pos, line), 12)); slot.Content = Frame(t, d, 10, card);
                };

                ticks.Add(delegate { draw(); if (pos != null) { var L = NowPlaying.Len; pos.Visibility = L.TotalSeconds > 0 ? Visibility.Visible : Visibility.Hidden; if (!pos.Dragging && L.TotalSeconds > 0) { pos.Value = Math.Max(0, Math.Min(1, NowPlaying.Position.TotalSeconds / L.TotalSeconds)); pos.InvalidateVisual(); at.Text = Span(NowPlaying.Position); len.Text = Span(L); } } }); draw(); return slot;
        }
        static FrameworkElement TimerCard(Theme t, List<Action> ticks, bool card)
        {
                var left = U.Tx(t, "", 13, true); var timerSlot = new ContentControl { Focusable = false }; string tk = null; Action timer = null; timer = delegate
                {
                    string k = Countdown.Running ? "r" : "s"; left.Text = Countdown.Left; if (k == tk) return; tk = k;
                    if (Countdown.Running) { var lt = left.Parent as Panel; if (lt != null) lt.Children.Remove(left); timerSlot.Content = Frame(t, U.Split(U.Row(new Ico("stopwatch", 17, t.Accent), U.M(U.Tx(t, Countdown.Label, 12.5, false, true), 9, 0, 9), left), Quiet(t, "Stop", delegate { Countdown.Stop(); timer(); })), 9, card); }
                    else { Func<int, string, UIElement> q = (m, n) => U.M(Quiet(t, n, delegate { Countdown.Start(m, "Timer"); timer(); }), 0, 0, 6); timerSlot.Content = Frame(t, U.Split(U.Row(new Ico("stopwatch", 17, t.Muted), U.M(U.Tx(t, "Timer", 12.5, false, true), 9)), U.Row(q(5, "5 min"), q(15, "15 min"), Solid(t, "Focus 25", delegate { Countdown.Start(25, "Focus"); timer(); }))), 9, card); }
                };

                ticks.Add(timer); timer(); return timerSlot;
        }

        // ---- side panel, after the macOS notification centre ---------------
        public static void Side(BarWindow b)
        {
            Weather.Poll(); NowPlaying.Poll(); Flyout.Show(b, null, "panel", 340, delegate(Flyout f)
            {
                var t = f.T; var ticks = new List<Action>(); var s = new StackPanel { Margin = new Thickness(26, 4, 26, 14) }; Action<UIElement, double> add = delegate(UIElement c, double pad)
                {
                    var g = new Grid { Margin = new Thickness(0, 0, 0, 12) }; g.Children.Add(f.Piece(new Border { Padding = new Thickness(pad), Child = c }, t.Radius < 8 ? t.Radius : 20, 10)); s.Children.Add(g);
                };
                var now = App.Now; var day = U.Tx(t, now.ToString("dddd"), 13, true); day.Foreground = C.B(t.Accent); add(U.Split(U.Col(day, U.Tx(t, now.ToString("MMMM d"), 24, true)), U.Row(IcoBtn(t, "bell", "Windows notifications", 17, delegate { f.Shut(); Later(260, delegate { N.Keys(0x5B, 0x4E); }); }), IcoBtn(t, "sliders", "Edit widgets", 17, delegate { f.Shut(); App.OpenSettings("Side panel"); }))), 16);
                foreach (var w in Store.S.Widgets.Where(x => !Store.S.WidgetsHidden.Contains(x)))
                    switch (w)
                    {
                        case "tray": add(TrayGrid(t, ticks, false), 14); break;
                        case "calendar": add(Calendar(t), 14); break;
                        case "weather": add(WeatherBody(f), 0); break;
                        case "media": add(MediaCard(t, ticks, false), 14); break;
                        case "timer": add(TimerCard(t, ticks, false), 14); break;
                        case "todo": add(TodoList(t), 14); break;
                        case "stats": add(StatsBody(t, ticks), 16); break;
                    }
                f.Tick = delegate { foreach (var x in ticks) x(); }; return new ScrollViewer { Content = s, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false };
            }, false, true);
        }
        static FrameworkElement StatsBody(Theme t, List<Action> ticks)
        {
            Func<string, Func<double>, Func<string>, UIElement> one = delegate(string name, Func<double> v, Func<string> tx)
            {
                var r = new Ring(t) { Width = 58, Height = 58, Thick = 6 }; var x = U.Tx(t, "", 12.5, true); x.HorizontalAlignment = HorizontalAlignment.Center; var g = new Grid { Width = 58, Height = 58 }; g.Children.Add(r); g.Children.Add(x); var n = U.Tx(t, name, 11.5, false, true); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(0, 8, 0, 0); Action up = delegate { r.V = v(); r.InvalidateVisual(); x.Text = tx(); }; ticks.Add(up); up(); return U.Col(g, n);
            };
            return U.Cols(3, one("Processor", () => Stats.Cpu, () => Math.Round(Stats.Cpu * 100) + "%"), one("Memory", () => Stats.Mem, () => Math.Round(Stats.Mem * 100) + "%"), one("Disk", () => Stats.DiskUsed, () => Math.Round(Stats.DiskUsed * 100) + "%"));
        }
        static FrameworkElement TodoList(Theme t)
        {
            var s = new StackPanel(); Action fill = null; fill = delegate
            {
                s.Children.Clear(); int open = Store.S.Todos.Count(x => !x.Done); s.Children.Add(U.Split(U.Tx(t, "To do", 13, true), U.Tx(t, open == 0 ? "" : open + " left", 12, false, true)));
                var list = new StackPanel(); foreach (var td in Store.S.Todos.ToList())
                {
                    var i = td; var box = new Border { Width = 17, Height = 17, CornerRadius = new CornerRadius(Math.Min(5, t.Radius)), BorderThickness = new Thickness(1.5), BorderBrush = C.B(i.Done ? t.Accent : t.Muted), Background = C.B(i.Done ? t.Accent : Colors.Transparent), Child = i.Done ? new Ico("check", 12, t.OnAccent) : null }; var x = U.Tx(t, i.Text, 13, false, i.Done); x.Margin = new Thickness(10, 0, 0, 0); if (i.Done) x.TextDecorations = TextDecorations.Strikethrough; var dp = new DockPanel(); dp.Children.Add(box); dp.Children.Add(x);
                    list.Children.Add(U.Split(U.Named(new Tap(t, dp, delegate { i.Done = !i.Done; Store.Save(); fill(); }) { Padding = new Thickness(6) }, i.Text + (i.Done ? ", done" : "")), IcoBtn(t, "xmark", "Delete", 12, delegate { Store.S.Todos.Remove(i); Store.Save(); fill(); })));
                }
                s.Children.Add(new ScrollViewer { MaxHeight = 150, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list, Focusable = false, Margin = new Thickness(0, 4, 0, 4) }); var inp = U.Input(t, "Add a task and press Enter"); inp.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key != Key.Enter || inp.Text.Trim() == "") return; Store.S.Todos.Add(new Todo { Text = inp.Text.Trim() }); Store.Save(); fill(); ((s.Children[s.Children.Count - 1] as Border).Child as DockPanel).Children[1].Focus(); }; var row = new DockPanel(); row.Children.Add(U.M(new Ico("plus", 14, t.Muted), 0, 0, 8)); row.Children.Add(inp); s.Children.Add(U.Card(t, row, 8));
            }; fill(); return s;
        }
        static FrameworkElement Calendar(Theme t)
        {
            var s = new StackPanel(); var m = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1); Action fill = null; fill = delegate
            {
                s.Children.Clear(); s.Children.Add(U.Split(U.Tx(t, m.ToString("MMMM yyyy"), 13, true), U.Row(IcoBtn(t, "chevron-left", "Previous month", 14, delegate { m = m.AddMonths(-1); fill(); }), IcoBtn(t, "chevron-right", "Next month", 14, delegate { m = m.AddMonths(1); fill(); }))));
                var cells = new List<UIElement>(); int fd = (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek; for (int i = 0; i < 7; i++) { var h = U.Tx(t, CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames[(fd + i) % 7], 11, false, true); h.HorizontalAlignment = HorizontalAlignment.Center; h.Margin = new Thickness(0, 4, 0, 4); cells.Add(h); }
                var d = m.AddDays(-(((int)m.DayOfWeek - fd + 7) % 7)); for (int i = 0; i < 42; i++, d = d.AddDays(1)) { bool td = d == DateTime.Today; var x = U.Tx(t, d.Day.ToString(), 12.5, td, d.Month != m.Month); if (d.Month != m.Month) x.Opacity = .5; if (td) x.Foreground = C.B(t.OnAccent); x.HorizontalAlignment = HorizontalAlignment.Center; cells.Add(new Border { Width = 30, Height = 28, CornerRadius = new CornerRadius(Math.Min(9, t.Radius)), Background = td ? C.B(t.Accent) : null, Child = x }); } s.Children.Add(U.Cols(7, cells.ToArray()));
            }; fill(); return s;
        }

        // ---- start -------------------------------------------------------
    }
}
