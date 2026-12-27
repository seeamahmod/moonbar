// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Moonbar
{
    /// A small drawing of the desktop with a theme applied.
    class ThemePreview : FrameworkElement
    {
        readonly Theme t; public ThemePreview(Theme th) { t = th; }
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight; var r = new Rect(0, 0, w, h); dc.PushClip(new RectangleGeometry(r, 9, 9)); var bmp = Backdrops.Sharp(Mon.All().First(m => m.Primary)); if (bmp != null) { double k = Math.Max(w / bmp.PixelWidth, h / bmp.PixelHeight); dc.DrawImage(bmp, new Rect((w - bmp.PixelWidth * k) / 2, (h - bmp.PixelHeight * k) / 2, bmp.PixelWidth * k, bmp.PixelHeight * k)); } else dc.DrawRectangle(C.B(C.Mix(t.Tint, t.BaseAccent, .3)), null, r); var tint = C.B(C.A(t.Tint, t.Blur ? Math.Max(.62, t.TintAlpha) : 1)); var line = t.Neon ? new Pen(new LinearGradientBrush(t.BaseAccent, t.Accent2, 0), 1.2) : new Pen(C.B(C.A(t.Dark || t.Sheen ? Colors.White : Colors.Black, .3)), .8); Color[] dots = { t.BaseAccent, C.Hex("#F2B84B"), C.Hex("#4FA3F7"), C.Hex("#5BC98C"), C.Hex("#EF6F6C") };
            Action<double, double, double, double, int> pill = delegate(double x, double y, double pw, double ph, int icons) { double q = Math.Min(t.Radius * .45, ph / 2); dc.DrawRoundedRectangle(tint, t.Retro ? null : line, new Rect(x, y, pw, ph), q, q); double s = ph * .52, st = s * 1.5, x0 = x + pw / 2 - (icons - 1) * st / 2 - s / 2; for (int i = 0; i < icons; i++) dc.DrawRoundedRectangle(C.B(dots[i % 5]), null, new Rect(x0 + i * st, y + (ph - s) / 2, s, s), Math.Min(3, t.Radius * .2), Math.Min(3, t.Radius * .2)); if (icons == 0) dc.DrawRoundedRectangle(C.B(C.A(t.Text, .8)), null, new Rect(x + 7, y + ph / 2 - 1.2, pw - 14, 2.4), 1.2, 1.2); };
            switch (t.Layout)
            {
                case BarLayout.Islands: double y = h - 23; pill(w / 2 - 92, y, 34, 15, 0); pill(w / 2 - 54, y, 34, 15, 0); pill(w / 2 - 16, y, 70, 15, 5); pill(w / 2 + 58, y, 34, 15, 0); break;
                case BarLayout.Bar: pill(w / 2 - 82, h - 24, 164, 16, 5); break;
                case BarLayout.Mac: dc.DrawRectangle(tint, null, new Rect(0, 0, w, 9)); dc.DrawRectangle(C.B(t.Text), null, new Rect(6, 3.6, 22, 1.8)); dc.DrawRectangle(C.B(t.Text), null, new Rect(w - 32, 3.6, 26, 1.8)); pill(w / 2 - 58, h - 29, 116, 22, 6); break;
                default: dc.DrawRectangle(tint, null, new Rect(0, h - 15, w, 15)); bool left = t.Mono || t.Retro; for (int i = 0; i < 5; i++) dc.DrawRectangle(C.B(dots[i]), null, new Rect(left ? 7 + i * 13 : w / 2 - 32 + i * 13, h - 11.5, 8, 8)); dc.DrawRectangle(C.B(t.Text), null, new Rect(w - 34, h - 8.5, 27, 2)); if (t.Mono) dc.DrawRectangle(C.B(t.BaseAccent), null, new Rect(0, h - 15, w, .8)); break;
            }
            dc.Pop();
        }
    }

    class SettingsWindow : Window
    {
        Theme t; string page; readonly ContentControl body = new ContentControl { Focusable = false }; Border nav; double scroll;
        // Settings keep one quiet look per light/dark mode so they stay readable whatever the bar is doing.
        static Theme Skin() { var c = Theme.Cur; return new Theme { Id = "ui", Dark = c.Dark, Tint = C.Hex(c.Dark ? "#17161C" : "#F7F6FA"), Text = C.Hex(c.Dark ? "#F3F2F7" : "#1C1A24"), BaseAccent = c.BaseAccent, Accent2 = c.Accent2, Radius = 12 }; }
        public SettingsWindow(string p)
        {
            page = p; Title = "Moonbar"; Width = 1000; Height = 720; MinWidth = 820; MinHeight = 520; WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true; Icon = App.IconImage(); Resources.MergedDictionaries.Add(U.ScrollStyle()); SourceInitialized += delegate { Skinned(); }; Rebuild();
        }
        void Skinned() { int d = t.Dark ? 1 : 0, c = t.Tint.R | t.Tint.G << 8 | t.Tint.B << 16; var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return; N.DwmSetWindowAttribute(h, 20, ref d, 4); N.DwmSetWindowAttribute(h, 35, ref c, 4); }
        public void GoTo(string p) { page = p; Rebuild(); }
        public void Rebuild()
        {
            t = Skin(); Background = C.B(t.Tint); FontFamily = t.Face; Skinned(); var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(204) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var s = new StackPanel { Margin = new Thickness(14, 18, 10, 14) }; s.Children.Add(U.M(U.Row(new Logo(t, 22), U.M(U.Tx(t, "Moonbar", 17, true), 10)), 10, 0, 0, 20));
            foreach (var p in new[] { new[] { "Themes", "color-palette-2" }, new[] { "Look", "sliders" }, new[] { "Bar", "grid-layout" }, new[] { "Apps", "grid-2" }, new[] { "Side panel", "sidebar-right-3" }, new[] { "System", "gear" } }) { var n = p[0]; bool on = n == page; var tap = new Tap(t, U.Row(new Ico(p[1], 17, on ? t.Accent : t.Muted), U.M(U.Tx(t, n, 13.5, on, !on), 11)), delegate { page = n; scroll = 0; Rebuild(); }) { Padding = new Thickness(11, 9, 11, 9), Margin = new Thickness(0, 0, 0, 3), Bg = C.B(on ? t.Hover : Colors.Transparent) }; s.Children.Add(U.Named(tap, n)); }
            nav = new Border { Child = s, BorderBrush = C.B(t.Line), BorderThickness = new Thickness(0, 0, 1, 0) }; g.Children.Add(nav); if (body.Parent != null) ((Grid)body.Parent).Children.Remove(body); Grid.SetColumn(body, 1); g.Children.Add(body); Content = g;
            var c = page == "Look" ? Look() : page == "Bar" ? BarPage() : page == "Apps" ? AppsPage() : page == "Side panel" ? SidePage() : page == "System" ? Sys() : Themes(); c.Margin = new Thickness(28, 22, 28, 28); var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = c, Focusable = false }; U.SoftEdges(sv); body.Content = sv; double keep = scroll; sv.Loaded += delegate { sv.ScrollToVerticalOffset(keep); }; sv.ScrollChanged += delegate { scroll = sv.VerticalOffset; };
        }
        FrameworkElement Head(string a, string b) { var x = U.Tx(t, b, 13, false, true); x.TextWrapping = TextWrapping.Wrap; return U.M(U.Col(U.Tx(t, a, 22, true), U.M(x, 0, 4)), 0, 0, 0, 18); }
        StackPanel Themes()
        {
            var s = U.Col(Head("Themes", "Pick one and the PC follows: bar, menus, light or dark mode, accent colour and title bars. Your wallpaper and lock screen are never changed."));
            foreach (var grp in new[] { "Glass", "macOS", "" })
            {
                s.Children.Add(U.M(U.Tx(t, grp == "macOS" ? "macOS 27 Golden Gate style" : grp == "" ? "More looks" : grp, 13.5, true), 2, 6, 0, 8)); var w = new WrapPanel { Margin = new Thickness(-6, 0, 0, 10) };
                foreach (var th in Theme.All.Where(x => x.Group == grp)) { var x = th; bool on = x.Id == Store.S.Theme; var bl = U.Tx(t, x.Blurb, 11.5, false, true); bl.TextWrapping = TextWrapping.Wrap; bl.Height = 32; bl.VerticalAlignment = VerticalAlignment.Top; var name = U.Split(U.Tx(t, x.Name, 13.5, true), on ? (UIElement)new Ico("check", 15, t.Accent) : new Border()); var c = U.Col(new ThemePreview(x) { Height = 132 }, U.M(name, 4, 10, 4, 3), U.M(bl, 4, 0, 4)); w.Children.Add(U.Named(new Tap(t, c, delegate { App.SetTheme(x.Id); }) { Width = 232, Margin = new Thickness(6), Padding = new Thickness(8), Bg = C.B(t.Soft), Line = C.B(on ? t.Accent : Colors.Transparent), Rad = new CornerRadius(14) }, x.Name + (on ? ", selected" : ""))); }
                s.Children.Add(w);
            }
            return s;
        }
        Border Row(string a, string b, UIElement ctl) { var x = U.Tx(t, b, 12, false, true); x.TextWrapping = TextWrapping.Wrap; var l = U.Col(U.Tx(t, a, 13.5), b == "" ? null : U.M(x, 0, 2)); l.Margin = new Thickness(0, 0, 18, 0); l.VerticalAlignment = VerticalAlignment.Center; var c = U.Card(t, U.Split(l, ctl), 14); c.Margin = new Thickness(0, 0, 0, 6); return c; }
        UIElement Switch(string name, bool v, Action<bool> f)
        {
            bool on = v; var knob = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7) }; var tr = new Border { Width = 40, Height = 22, CornerRadius = new CornerRadius(11), Child = knob, Padding = new Thickness(4, 0, 4, 0) }; Action d = delegate { tr.Background = C.B(on ? t.Accent : t.Hover); knob.Background = C.B(on ? t.OnAccent : t.Text); knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left; }; d(); Tap tp = null; tp = new Tap(t, tr, delegate { on = !on; d(); U.Named(tp, name + (on ? ", on" : ", off")); f(on); }) { Rad = new CornerRadius(12), VerticalAlignment = VerticalAlignment.Center, Over = Brushes.Transparent }; return U.Named(tp, name + (on ? ", on" : ", off"));
        }
        UIElement Seg(string[] names, int cur, Action<int> f) { var r = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; for (int i = 0; i < names.Length; i++) { int k = i; bool on = i == cur; var x = U.Tx(t, names[i], 12.5, on); if (on) x.Foreground = C.B(t.OnAccent); r.Children.Add(U.Named(new Tap(t, x, delegate { f(k); Rebuild(); }) { Bg = C.B(on ? t.Accent : t.Hover), Padding = new Thickness(13, 6, 13, 6), Margin = new Thickness(3, 0, 0, 0) }, names[i] + (on ? ", selected" : ""))); } return r; }
        StackPanel Look()
        {
            var S = Store.S; var s = U.Col(Head("Look", "Fine-tune the current theme, " + Theme.Cur.Name + ".")); var sl = new Slide(t, "position", S.Glass, delegate(double v) { foreach (var n in new[] { 0, .5, 1 }) if (Math.Abs(v - n) < .06) v = n; S.Glass = v; App.Rebuild(); Rebuild(); }) { Thin = true, Height = 20, Width = 260 }; var ends = U.Split(U.Tx(t, "Clear", 11.5, false, true), U.Tx(t, "Tinted", 11.5, false, true)); s.Children.Add(Row("Glass", Theme.Cur.Blur ? "How much of the wallpaper shows through. The middle is the theme\u2019s own balance." : "This theme is solid, so the slider has no effect on it.", U.Col(sl, ends)));
            var sw = new WrapPanel { Width = 272 }; foreach (var h in new[] { "", "#9B74F5", "#5B7CFF", "#0A84FF", "#19B5C9", "#2FBF71", "#A5C736", "#F2B84B", "#FF7A3D", "#EF4F5F", "#E2588A", "#C65BE0", "#8C93A3", "wall" })
            {
                var v = h; bool on = S.Accent == v; Brush bg = v == "" ? C.B(Theme.Cur.BaseAccent) : v == "wall" ? (Brush)new ImageBrush(Backdrops.Sharp(Mon.All().First(m => m.Primary))) { Stretch = Stretch.UniformToFill } : C.B(C.Hex(v)); var dot = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = bg, Child = on ? new Ico("check", 13, Colors.White) { HorizontalAlignment = HorizontalAlignment.Center } : v == "wall" ? new Ico("image", 13, Colors.White) { HorizontalAlignment = HorizontalAlignment.Center } : null }; string nm = v == "" ? "Theme colour" : v == "wall" ? "Take it from the wallpaper" : v; sw.Children.Add(U.Tip(new Tap(t, dot, delegate { S.Accent = v == "wall" ? App.WallAccent() : v; App.ApplyDevice(); Rebuild(); }) { Padding = new Thickness(5), Rad = new CornerRadius(17) }, t, nm));
            }
            s.Children.Add(Row("Accent colour", "Used by the bar, and by Windows when the theme controls colours.", sw)); var sizes = new[] { .88, 1, 1.12, 1.25 }; s.Children.Add(Row("Size", "On a Mac theme you can also drag the line in the Dock.", Seg(new[] { "Small", "Normal", "Large", "Extra large" }, Math.Max(0, Array.FindIndex(sizes, z => Math.Abs(z - S.Scale) < .01)), delegate(int i) { S.Scale = sizes[i]; S.DockScale = 0; App.Rebuild(); }))); s.Children.Add(Row("Icons grow under the pointer", "Like the Dock on a Mac. The Retro theme only grows them a little.", Switch("Icons grow under the pointer", S.Magnify, delegate(bool v) { S.Magnify = v; App.Rebuild(); }))); s.Children.Add(Row("Live glass", "Panels follow what moves behind them. Screen recordings and calls won\u2019t show open panels while this is on.", Switch("Live glass", S.LiveGlass, delegate(bool v) { S.LiveGlass = v; Store.Save(); })));
            s.Children.Add(U.M(U.Tx(t, "Rest of the PC", 14, true), 2, 14, 0, 8)); s.Children.Add(Row("Themed desktop menu", "Right-clicking an empty part of the desktop opens Moonbar\u2019s own menu.", Switch("Themed desktop menu", S.DesktopMenu, delegate(bool v) { S.DesktopMenu = v; Store.Save(); }))); s.Children.Add(Row("Windows colours follow the theme", "Light or dark mode, and the accent colour in apps and Settings.", Switch("Windows colours follow the theme", S.ThemeMode, delegate(bool v) { S.ThemeMode = v; App.ApplyDevice(); }))); s.Children.Add(Row("Tint title bars", "Title bars take the theme\u2019s colour. Apps that draw their own title bar keep it.", Switch("Tint title bars", S.ThemeBorders, delegate(bool v) { S.ThemeBorders = v; App.ApplyDevice(); }))); return s;
        }
        static readonly Dictionary<string, string[]> Names = new Dictionary<string, string[]> {
            { "disk", new[] { "hard-drive", "Disk space", "Free space on the Windows drive" } }, { "memory", new[] { "gauge", "Memory", "How much is in use" } }, { "cpu", new[] { "microchip", "Processor", "Load, with a small graph" } },
            { "weather", new[] { "cloud", "Weather", "Temperature; click for the forecast" } }, { "status", new[] { "sliders", "Quick settings", "Network, sound and battery" } }, { "clock", new[] { "clock", "Clock", "Click for the home panel" } },
            { "media", new[] { "music", "Music and timer", "What is playing, and any countdown" } }, { "apps", new[] { "grid-layout", "Apps", "Pinned and open apps" } }, { "net", new[] { "arrow-down", "Network speed", "Download and upload" } }, { "panel", new[] { "sidebar-right-3", "Side panel button", "Opens the widgets on the right" } },
            { "tray", new[] { "inbox", "Tray icons", "Drag them to rearrange, or onto the arrow to hide" } },
            { "calendar", new[] { "calendar", "Calendar", "This month" } }, { "stats", new[] { "gauge", "System", "Processor, memory and disk" } }, { "todo", new[] { "list-checkbox", "To do", "Your task list" } }, { "timer", new[] { "stopwatch", "Timer", "Quick countdowns and focus" } } };
        StackPanel BarPage()
        {
            var S = Store.S; var s = U.Col(Head("Bar", "Switch items on or off and move them into the order you want. The bar changes as you go.")); Action<string, string, bool, Action<bool>> tog = delegate(string a, string b, bool v, Action<bool> f) { s.Children.Add(Row(a, b, Switch(a, v, delegate(bool x) { f(x); App.Rebuild(); }))); };
            ItemList(s, S.Order, S.Hidden, delegate(string id, bool v) { if (id == "weather" && v) Weather.Refresh(); App.Rebuild(); });
            var reset = new Tap(t, U.Tx(t, "Reset items", 12.5, true), delegate { var d = new Settings(); S.Order = d.Order; S.Hidden = d.Hidden; S.ShowStart = S.ShowSearch = S.ShowDate = S.Badges = true; S.PinnedOnly = false; S.TrayOrder.Clear(); S.TrayShown.Clear(); S.TrayHidden.Clear(); Tray.Changed(); App.Rebuild(); Rebuild(); }) { Bg = C.B(t.Hover), Padding = new Thickness(14, 7, 14, 7), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) }; s.Children.Add(reset);
            s.Children.Add(U.M(U.Tx(t, "Details", 14, true), 2, 18, 0, 8)); tog("Start button", "The Windows key still opens Start when this is off.", S.ShowStart, v => S.ShowStart = v); tog("Search button", "Finds apps, or searches the web.", S.ShowSearch, v => S.ShowSearch = v); tog("Only pinned apps", "Hide open apps that aren\u2019t pinned. Drag apps on the bar to rearrange them.", S.PinnedOnly, delegate(bool v) { S.PinnedOnly = v; AppTracker.Refresh(); }); tog("Unread counts on app icons", "For apps that report one, such as WhatsApp.", S.Badges, delegate(bool v) { S.Badges = v; Badges.Poll(); AppTracker.Refresh(); }); tog("Date beside the clock", "", S.ShowDate, v => S.ShowDate = v); tog("24-hour clock", "", S.Hour24, v => S.Hour24 = v);
            s.Children.Add(Row("Pinned apps", "Bring in anything pinned to the Windows taskbar that is missing here.", new Tap(t, U.Tx(t, "Copy from Windows", 12.5, true), delegate { AppTracker.ImportPins(); AppTracker.Refresh(); }) { Bg = C.B(t.Hover), Padding = new Thickness(14, 7, 14, 7), VerticalAlignment = VerticalAlignment.Center })); s.Children.Add(U.M(U.Tx(t, "Placement", 14, true), 2, 14, 0, 8)); s.Children.Add(Row("Position", Theme.Cur.Layout == BarLayout.Mac ? "This theme always has a Dock below and a menu bar above." : "", Seg(new[] { "Bottom", "Top" }, S.Top ? 1 : 0, delegate(int i) { S.Top = i == 1; App.Rebuild(true); }))); tog("On every monitor", "", S.AllMonitors, delegate(bool v) { S.AllMonitors = v; App.Current.Dispatcher.BeginInvoke(new Action(delegate { App.Rebuild(true); })); }); return s;
        }
        void ItemList(StackPanel s, List<string> order, List<string> hidden, Action<string, bool> changed)
        {
            for (int n = 0; n < order.Count; n++)
            {
                int i = n; var id = order[i]; var nm = Names[id]; bool on = !hidden.Contains(id); Func<int, string, string, Tap> mv = delegate(int by, string ic, string word) { bool can = i + by >= 0 && i + by < order.Count; var b = U.Tip(new Tap(t, new Ico(ic, 14, can ? t.Text : C.A(t.Text, .25)), delegate { if (!can) return; order.RemoveAt(i); order.Insert(i + by, id); changed(id, true); Rebuild(); }) { Padding = new Thickness(7) }, t, word + " " + nm[1]); b.IsEnabled = can; return b; };
                var words = U.Col(U.Tx(t, nm[1], 13.5), U.Tx(t, nm[2], 12, false, true)); words.Margin = new Thickness(13, 0, 0, 0); var left = U.Row(new Ico(nm[0], 18, on ? t.Accent : t.Muted), words); left.Opacity = on ? 1 : .6;
                var c = U.Card(t, U.Split(left, U.Row(mv(-1, "arrow-up", "Move earlier:"), mv(1, "arrow-down", "Move later:"), U.M((FrameworkElement)Switch(nm[1], on, delegate(bool v) { if (v) hidden.Remove(id); else hidden.Add(id); changed(id, v); Rebuild(); }), 10))), 11); c.Margin = new Thickness(0, 0, 0, 5); s.Children.Add(c);
            }
        }
        StackPanel AppsPage()
        {
            var s = U.Col(Head("Apps", "Everything installed on this PC, Microsoft Store apps included. Switch on the ones you want on the bar.")); StartMenu.Load();
            var q = U.Input(t, "Find an app", 14); var bar = new DockPanel(); bar.Children.Add(U.M(new Ico("magnifier", 17, t.Accent), 2, 0, 10)); bar.Children.Add(q); var top = U.Card(t, bar, 11); top.Margin = new Thickness(0, 0, 0, 10); s.Children.Add(top); var list = new StackPanel(); s.Children.Add(list);
            Action fill = delegate
            {
                var term = q.Text.Trim(); list.Children.Clear(); var hits = StartMenu.Apps.Where(x => x.Name.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderBy(x => AppTracker.PinOf(x) == null ? 1 : 0).ToList(); if (hits.Count == 0) list.Children.Add(U.Tx(t, StartMenu.Ready ? "No app has that name." : "Loading apps\u2026", 13, false, true));
                foreach (var h in hits) { var a = h; var im = new Image { Source = a.Icon, Width = 26, Height = 26 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); var c = U.Card(t, U.Split(U.Row(im, U.M(U.Tx(t, a.Name, 13.5), 13)), Switch(a.Name + " on the bar", AppTracker.PinOf(a) != null, delegate(bool v) { if (v) AppTracker.PinApp(a); else { Store.S.Pins.Remove(AppTracker.PinOf(a)); Store.Save(); AppTracker.Refresh(); } })), 10); c.Margin = new Thickness(0, 0, 0, 5); list.Children.Add(c); }
            };
            q.TextChanged += delegate { fill(); }; fill(); if (!StartMenu.Ready || StartMenu.Apps.Any(x => x.Icon == null)) { int n = 0; var d = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; d.Tick += delegate { if (++n > 8 || !s.IsVisible) d.Stop(); else fill(); }; s.Loaded += delegate { d.Start(); }; } return s;
        }
        StackPanel SidePage()
        {
            var S = Store.S; var s = U.Col(Head("Side panel", "Widgets that slide in from the right edge, like Notification Centre on a Mac. Open it from the panel button on the bar, or the clock in the macOS themes.")); ItemList(s, S.Widgets, S.WidgetsHidden, delegate { Store.Save(); });
            s.Children.Add(new Tap(t, U.Tx(t, "Open side panel", 12.5, true), App.OpenSide) { Bg = C.B(t.Hover), Padding = new Thickness(14, 7, 14, 7), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) }); return s;
        }
        StackPanel Sys()
        {
            var S = Store.S; var s = U.Col(Head("System", "How Moonbar works with Windows.")); s.Children.Add(Row("Start with Windows", "Moonbar comes back after every restart, with the Windows taskbar kept hidden, until you turn this off or quit.", Switch("Start with Windows", S.Autostart, delegate(bool v) { S.Autostart = v; Store.Save(); Autostart.Apply(v); }))); s.Children.Add(Row("Windows key opens Moonbar\u2019s Start", "Shortcuts such as Win+E keep working.", Switch("Windows key opens Moonbar\u2019s Start", S.WinKey, delegate(bool v) { S.WinKey = v; Store.Save(); WinKey.Set(v); })));
            var inp = U.Input(t, "City"); inp.Text = S.Place; inp.Width = 170; inp.Padding = new Thickness(2); var msg = U.Tx(t, "", 12, false, true); msg.TextWrapping = TextWrapping.Wrap; Action find = delegate { var c = inp.Text.Trim(); if (c == "") return; msg.Text = "Looking for " + c + "\u2026"; Weather.Find(c, delegate(string e) { msg.Text = e == "" ? "Weather is now for " + S.Place + "." : e; if (e == "") inp.Text = S.Place; }); }; inp.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) find(); }; var box = new Border { Background = C.B(t.Hover), CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 5, 8, 5), Child = inp, Margin = new Thickness(0, 0, 8, 0) }; s.Children.Add(Row("Weather for", "The city name and its coordinates go to Open-Meteo. Nothing else leaves this PC.", U.Col(U.Row(box, Panels.Solid(t, "Set", find)), U.M(msg, 0, 5)))); s.Children.Add(Row("Temperature", "", Seg(new[] { "Celsius", "Fahrenheit" }, S.Fahrenheit ? 1 : 0, delegate(int i) { S.Fahrenheit = i == 1; Store.Save(); App.Changed(); })));
            s.Children.Add(Row("Windows tray", "Background apps are in quick settings and the side panel. If one is missing there, this shows the real taskbar for a few seconds.", new Tap(t, U.Tx(t, "Show it", 12.5, true), WinTaskbar.Peek) { Bg = C.B(t.Hover), Padding = new Thickness(14, 7, 14, 7), VerticalAlignment = VerticalAlignment.Center })); s.Children.Add(Row("Quit Moonbar", "Brings back the Windows taskbar and your colours. It will start again at the next sign-in unless you turn off Start with Windows.", new Tap(t, U.Tx(t, "Quit and restore", 12.5, true), App.Quit) { Bg = C.B(t.Hover), Padding = new Thickness(14, 7, 14, 7), VerticalAlignment = VerticalAlignment.Center })); s.Children.Add(U.M(U.Tx(t, "Moonbar " + typeof(App).Assembly.GetName().Version.ToString(3) + " \u00B7 Icons by Nucleo \u00B7 Weather by Open-Meteo.com (CC BY 4.0)", 11.5, false, true), 2, 10)); return s;
        }
    }
}
