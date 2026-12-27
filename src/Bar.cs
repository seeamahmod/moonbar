// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Moonbar
{
    /// One icon on the bar.
    class AppButton : Grid
    {
        public AppItem Item; readonly Theme t; readonly Image img; readonly TextBlock letter, title; readonly Border mark; readonly Grid pic; GlassPanel bevel; readonly Border badge; readonly TextBlock count; readonly Image over; public Action Press;
        public readonly ScaleTransform Zoom = new ScaleTransform(1, 1); readonly TranslateTransform hop = new TranslateTransform(); public double Cur = 1, Want = 1; readonly bool mac; readonly BarWindow bar;
        public AppButton(BarWindow b, Theme th, AppItem i)
        {
            bar = b; t = th; mac = t.Layout == BarLayout.Mac; Background = Brushes.Transparent; Focusable = false; Height = t.Height; VerticalAlignment = VerticalAlignment.Bottom;
            img = new Image { Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            letter = U.Tx(t, "", t.Icon * .5, true); letter.HorizontalAlignment = HorizontalAlignment.Center;
            pic = new Grid { Width = t.Icon, Height = t.Icon, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = mac ? VerticalAlignment.Bottom : VerticalAlignment.Center, RenderTransformOrigin = new Point(.5, t.Retro ? .5 : b.Top_ ? 0 : 1) };
            pic.Children.Add(letter); pic.Children.Add(img); var tg = new TransformGroup(); if (!mac) tg.Children.Add(Zoom); tg.Children.Add(hop); pic.RenderTransform = tg;
            if (mac) pic.Margin = new Thickness(0, 0, 0, 17); // the same room above, below and beside the icons
            count = new TextBlock { FontFamily = t.Face, FontWeight = FontWeights.Bold, Foreground = C.B(C.Hex("#2B1700")), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            badge = new Border { Background = C.B(C.Hex("#FFA63D")), Child = count, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
            over = new Image { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false }; RenderOptions.SetBitmapScalingMode(over, BitmapScalingMode.HighQuality); pic.Children.Add(over); pic.Children.Add(badge); SizeBadge();
            mark = new Border { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(2), Background = C.B(t.Text), Height = 3 };
            if (t.Retro)
            {
                bevel = new GlassPanel(t, null) { Margin = new Thickness(1, 3, 2, 3) }; Children.Add(bevel); title = U.Tx(t, "", 11.5); pic.HorizontalAlignment = HorizontalAlignment.Left; pic.Margin = new Thickness(7, 0, 0, 0); title.Margin = new Thickness(30, 0, 8, 0);
                Children.Add(pic); Children.Add(title);
            }
            else { if (t.Mark == Mark.Block) { mark.VerticalAlignment = VerticalAlignment.Stretch; mark.HorizontalAlignment = HorizontalAlignment.Stretch; mark.Height = double.NaN; mark.CornerRadius = new CornerRadius(0); Children.Add(mark); Children.Add(pic); } else { Children.Add(pic); Children.Add(mark); } Width = t.Icon + (mac ? 13 : 14); }
            Set(i); if (i.Key == "start" || i.Key == "search" || i.Key == "bin") return; Slots row = null;
            Drag.Enable(this, i.Icon, t.Icon, delegate { pic.Opacity = 1; bar.Calm(); row = new Slots(bar.AppRow, this, ActualWidth); }, p => row.Open(row.Index(p)), delegate(POINT p, bool ok)
            {
                row.Reset(); var keys = bar.AppRow.Select(b2 => ((AppButton)b2).Item.Key).ToList(); int to = row.Index(p); if (ok) { keys.Remove(Item.Key); keys.Insert(Math.Min(to, keys.Count), Item.Key); AppTracker.Arrange(keys); } else App.AppsChanged();
            });
        }
        public void Set(AppItem i)
        {
            bool fresh = Item == null, was = Item != null && Item.Running; Item = i; img.Source = i.Icon; letter.Text = i.Icon == null && i.Name != "" ? i.Name.Substring(0, 1).ToUpper() : ""; over.Source = i.Badge == "" ? i.Overlay : null; count.Text = i.Badge; badge.Visibility = i.Badge == "" ? Visibility.Collapsed : Visibility.Visible; U.Tip(this, t, i.Name + (i.Badge == "" ? "" : i.Badge == "\u2022" ? ", something new" : ", " + i.Badge + " unread")); ToolTipService.SetVerticalOffset(this, (bar.Top_ ? 1 : -1) * (mac ? 4 : t.Retro ? 2 : 20));
            if (t.Retro) { bool run = i.Running; Width = run ? 156 : 30; bevel.Visibility = run ? Visibility.Visible : Visibility.Hidden; bevel.Sunken = i.Active; bevel.InvalidateVisual(); title.Text = run ? N.Title(i.Wins[0]) : ""; title.FontWeight = i.Active ? FontWeights.Bold : FontWeights.Normal; return; }
            var c = i.Alert ? C.Hex("#FFB02E") : i.Active ? t.Accent : t.Muted; mark.Visibility = i.Running || i.Alert ? Visibility.Visible : Visibility.Hidden;
            if (t.Mark == Mark.Block) { mark.Background = C.B(C.A(c, i.Active ? .28 : .10)); mark.BorderBrush = C.B(c); mark.BorderThickness = new Thickness(0, 0, 0, 2); return; }
            double w = t.Mark == Mark.Dot ? 4 : i.Active ? 16 : 6, h = t.Mark == Mark.Dot ? 4 : 3;
            if (mac) c = i.Alert ? c : C.A(t.Text, .8);
            mark.Width = w; mark.Height = h; mark.CornerRadius = new CornerRadius(h / 2); mark.Background = C.B(c); mark.Margin = new Thickness(0, 0, 0, mac ? 6 : t.Layout == BarLayout.Full ? 2 : 3);
            mark.Effect = null; if (t.Mark == Mark.Glow) { mark.BorderThickness = new Thickness(0); mark.Background = new LinearGradientBrush(t.Accent, i.Active ? t.Accent2 : t.Accent, 0); mark.Opacity = i.Active || i.Alert ? 1 : .55; }
            if (fresh && U.Motion) { Opacity = 0; U.Anim(this, OpacityProperty, 1, 260); }
            if (!fresh && !was && i.Running) Hop(1);
        }
        /// The badge follows the icon, but never gets smaller on screen than can be read at a glance.
        public void SizeBadge()
        {
            double h = Math.Max(mac ? 23 : 17, (mac ? 19 : 16) / bar.Sc) * (mac ? Cur : 1), o = h * .28;
            badge.MinWidth = badge.Height = over.Width = over.Height = h; badge.CornerRadius = new CornerRadius(h / 2); badge.Padding = new Thickness(h * .24, 0, h * .24, 0); count.FontSize = h * .66; badge.Margin = over.Margin = new Thickness(-24, -o, -o, 0);
        }
        public void Apply(double s) { Cur = s; if (mac) { SizeBadge(); pic.Width = pic.Height = t.Icon * s; Width = t.Icon * s + 13; Height = Math.Max(t.Height, t.Icon * s + 19); } else { Zoom.ScaleX = Zoom.ScaleY = s; if (!t.Retro) Width = t.Icon * s + 14; } }
        public void Hop(int times)
        {
            if (!U.Motion) return; var a = new DoubleAnimationUsingKeyFrames(); double up = mac ? -20 : -7;
            for (int i = 0; i < times; i++) { a.KeyFrames.Add(new EasingDoubleKeyFrame(up, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i * 480 + 220)), new QuadraticEase { EasingMode = EasingMode.EaseOut })); a.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i * 480 + 480)), new QuadraticEase { EasingMode = EasingMode.EaseIn })); }
            hop.BeginAnimation(TranslateTransform.YProperty, a);
        }
        protected override void OnMouseLeave(MouseEventArgs e) { pic.Opacity = 1; }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { pic.Opacity = .65; }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            pic.Opacity = 1; if (Press != null) { Press(); return; } Flyout.CloseAny(); var w = Item.Wins;
            if (w.Count == 0) { Hop(2); AppTracker.LaunchSoon(AppTracker.LaunchPath(Item)); }
            else if (w.Count == 1) { if (w[0] == AppTracker.Foreground && !N.IsIconic(w[0])) N.ShowWindowAsync(w[0], 6); else AppTracker.Activate(w[0]); }
            else Panels.Windows(bar, this, Item);
        }
        /// What happens when something dragged from another app is held over this icon.
        public Action Held()
        {
            if (Press != null || Item.Wins.Count == 0) return null;
            return delegate { var w = Item.Wins; if (w.Count == 1) { Flyout.CloseAny(); Carry.Bring(w[0]); } else if (w.Count > 1 && (Flyout.Open == null || Flyout.Open.Kind != "win:" + Item.Key)) { Panels.Windows(bar, this, Item); Carry.Watch(Flyout.Open); } };
        }
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { if (Press != null) return; Panels.AppMenu(bar, this, Item); e.Handled = true; }
        protected override void OnMouseDown(MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Middle && Press == null) { Hop(1); AppTracker.LaunchSoon(AppTracker.LaunchPath(Item)); } base.OnMouseDown(e); }
    }

    class BarWindow : Window
    {
        public readonly Mon Mon; public readonly bool Menu; public Theme T; IntPtr hwnd; AppBar space; readonly List<Action> ups = new List<Action>(); Backdrop back; readonly List<Glow> glows = new List<Glow>(); readonly Dictionary<string, AppButton> apps = new Dictionary<string, AppButton>();
        StackPanel strip; FrameworkElement zone; readonly List<AppButton> ends = new List<AppButton>(); bool ticking; double mouseX = double.NaN; public bool Hidden_; public StackPanel TrayRow; public FrameworkElement Arrow; public IEnumerable<FrameworkElement> TrayIconRow { get { return TrayRow == null ? new FrameworkElement[0] : TrayRow.Children.OfType<FrameworkElement>().Where(x => x != Arrow).ToArray(); } } readonly Dictionary<string, FrameworkElement> anchors = new Dictionary<string, FrameworkElement>();
        public bool Top_ { get { return Menu || (Store.S.Top && T.Layout != BarLayout.Mac); } }
        /// The Mac menu bar never gets smaller than on a Mac: 13 point text, 30 high.
        public double Sc { get { return Menu ? Store.S.PanelScale() : T.Layout == BarLayout.Mac && Store.S.DockScale > 0 ? Store.S.DockScale : Store.S.Scale; } }
        Viewbox fit; double MaxFit { get { return Mon.Rc.W / Mon.Dpi / Sc - 24; } }
        public double ReserveDip { get { return Menu ? 30 * Sc : T.Layout == BarLayout.Full ? T.Height * Sc : (T.Margin * 2 + T.Height) * Sc; } }

        public BarWindow(Mon m, bool menu)
        {
            Mon = m; Menu = menu; T = Theme.Cur; Title = menu ? "Moonbar menu bar" : "Moonbar"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.Manual;
            Left = m.Rc.Left / m.Dpi; Top = m.Rc.Bottom / m.Dpi - 80; Width = 400; Height = 60; UseLayoutRounding = true;
            SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle; N.SetWindowLong(hwnd, -20, N.GetWindowLong(hwnd, -20) | 0x08000000 | 0x80); space = new AppBar(hwnd);
                HwndSource.FromHwnd(hwnd).AddHook(delegate(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done) { if (msg == AppBar.Msg && (int)w == 1) Dispatcher.BeginInvoke(new Action(delegate { var now = Mon.All().FirstOrDefault(x => x.Name == Mon.Name); if (now != null) Keep(now); })); if (msg == 0x21) { done = true; return (IntPtr)3; } return IntPtr.Zero; });
                Place(); Build();
            };
            MouseRightButtonUp += delegate { Panels.BarMenu(this); }; Glow.Follow(this, glows);
            if (!menu) Carry.Enable(this, d => Carry.Up<AppButton>(d), e => ((AppButton)e).Held(), e => { mouseX = e == null || zone == null || Carry.Up<AppButton>(e.OriginalSource as DependencyObject) == null ? double.NaN : e.GetPosition(this).X; Tick(); }, 450);
        }
        public void Place()
        {
            if (hwnd == IntPtr.Zero) return; int px = (int)Math.Ceiling(ReserveDip * Mon.Dpi), h = (int)Math.Ceiling((ReserveDip + (Menu ? 14 : T.Layout == BarLayout.Mac ? 84 * Math.Max(1, Sc) : 44)) * Mon.Dpi);
            if (!App.Preview) { give = Math.Min(give, px); space.Set(Mon, Top_, px - give); } N.SetWindowPos(hwnd, N.TOPMOST, Mon.Rc.Left, (Top_ ? Mon.Rc.Top : Mon.Rc.Bottom - h) + (App.Preview ? App.Away : 0), Mon.Rc.W, h, N.NOACTIVATE);
        }
        /// Asks for the space again if Windows no longer keeps it free.
        public void Keep(Mon now)
        {
            if (Drag.On || WinTaskbar.Peeking) return; int px = (int)Math.Ceiling(ReserveDip * Mon.Dpi), kept = Top_ ? now.Work.Top - now.Rc.Top : now.Rc.Bottom - now.Work.Bottom, extra = kept - px;
            if (extra < 0) { give = Math.Max(0, give + extra); if (give > 0) Place(); else Reregister(); return; }
            if (extra <= 2 || give >= px) { gaps = 0; return; } if ((DateTime.UtcNow - tried).TotalSeconds < 1) return; tried = DateTime.UtcNow; // more is kept free than this bar needs
            if (gaps++ == 0) { WinTaskbar.Tuck(); Reregister(); return; }
            // Something invisible, such as the hidden Windows taskbar on some PCs, holds space of its own. It counts as part of ours, so the two together are just right.
            if (gaps > 8 || WinTaskbar.Used(now, Top_)) return; give = Math.Min(px, give + extra); Store.Log("an empty strip of " + extra + " px is reserved beside the bar; counting it in"); Place();
        }
        int give; int gaps; DateTime tried;
        public void Forget() { space.Forget(); }
        public void Reregister() { space.Forget(); Place(); }
        public void Discard() { if (space != null) space.Remove(); Close(); }
        public void Hide_(bool hide) { if (hide == Hidden_) return; Hidden_ = hide; N.ShowWindow(hwnd, hide ? 0 : 8); }

        public void Build()
        {
            T = Theme.Cur; ups.Clear(); apps.Clear(); anchors.Clear(); ends.Clear(); TrayRow = null; Arrow = null; strip = null; zone = null; glows.Clear(); back = T.Liquid && !Menu ? Backdrops.Edge(Mon, Top_) : T.Blur ? Backdrops.Wall(Mon) : null; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            var root = new Grid(); FrameworkElement body;
            if (Menu) body = MenuBar();
            else switch (T.Layout)
                {
                    case BarLayout.Islands: body = Fit(Islands()); break;
                    case BarLayout.Bar: body = Fit(OneBar()); break;
                    case BarLayout.Mac: body = Fit(Dock()); break;
                    default: body = Full(); break;
                }
            if (Sc != 1) body.LayoutTransform = new ScaleTransform(Sc, Sc);
            body.VerticalAlignment = Top_ ? VerticalAlignment.Top : VerticalAlignment.Bottom;
            root.Children.Add(body); Content = root; Refresh(); RefreshApps();
        }
        FrameworkElement Fit(FrameworkElement e)
        {
            e.HorizontalAlignment = HorizontalAlignment.Center; double max = MaxFit; var v = fit = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = e, MaxWidth = max, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, T.Margin, 0, T.Margin), ClipToBounds = false };
            return v;
        }
        public void Refresh() { foreach (var u in ups) u(); }
        public void RefreshApps()
        {
            if (strip == null || Drag.On) return; var want = AppTracker.Items; var keep = new HashSet<string>(want.Select(i => i.Key));
            foreach (var k in apps.Keys.Where(k => !keep.Contains(k)).ToList()) { strip.Children.Remove(apps[k]); apps.Remove(k); }
            for (int n = 0; n < want.Count; n++)
            {
                AppButton b; if (!apps.TryGetValue(want[n].Key, out b)) { b = new AppButton(this, T, want[n]); apps[want[n].Key] = b; strip.Children.Insert(Math.Min(n, strip.Children.Count), b); }
                else { b.Set(want[n]); int at = strip.Children.IndexOf(b); if (at != n && n < strip.Children.Count) { strip.Children.RemoveAt(at); strip.Children.Insert(n, b); } }
            }
        }

        // ---- pieces -------------------------------------------------------
        void Light_(Grid g) { if (!T.Liquid) return; var l = new Glow(T, T.Radius) { Height = T.Height, VerticalAlignment = VerticalAlignment.Bottom }; glows.Add(l); g.Children.Add(l); }
        Grid Pill(params UIElement[] kids)
        {
            var g = new Grid { Height = T.Height, Margin = new Thickness(T.Gap / 2, 0, T.Gap / 2, 0), VerticalAlignment = VerticalAlignment.Bottom }; g.Children.Add(new GlassPanel(T, back) { Shadow = 7, Own = true }); Light_(g); var r = U.Row(kids); r.Margin = new Thickness(5, 0, 5, 0); r.VerticalAlignment = VerticalAlignment.Stretch; g.Children.Add(r); return g;
        }
        Tap Chip(string id, UIElement c, string tip, Action click)
        {
            var b = new Tap(T, c, click) { Padding = new Thickness(9, 0, 9, 0), Margin = new Thickness(0, T.Layout == BarLayout.Full ? 3 : 5, 0, T.Layout == BarLayout.Full ? 3 : 5), Focusable = false, Rad = new CornerRadius(Math.Min(T.Radius - (T.Radius > 8 ? 5 : 0), 14)) };
            if (id != null) anchors[id] = b; if (T.Radius < 6) b.Rad = new CornerRadius(T.Radius); return tip == null ? b : U.Tip(b, T, tip);
        }
        UIElement Sep() { return new Rectangle { Width = 1, Fill = C.B(T.Line), Margin = new Thickness(5, 12, 5, 12) }; }
        FrameworkElement StartButton()
        {
            if (!T.Retro) { var b = new AppButton(this, T, new AppItem { Key = "start", Name = "Start", Icon = WinLogo.Blue }); b.Press = delegate { Panels.Start(this, b); }; anchors["start"] = b; ends.Add(b); return b; }
            var g = new Grid { Background = Brushes.Transparent, Width = 66, Height = T.Height, VerticalAlignment = VerticalAlignment.Bottom }; anchors["start"] = g;
            g.Children.Add(new GlassPanel(T, null) { Margin = new Thickness(2, 3, 4, 3) }); var r = U.Row(new Image { Source = WinLogo.Blue, Width = 17, Height = 17 }, U.M(U.Tx(T, "Start", 12, true), 5)); r.HorizontalAlignment = HorizontalAlignment.Center; r.Margin = new Thickness(0, 0, 2, 0); r.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(r);
            U.Tip(g, T, "Start"); g.MouseLeftButtonUp += delegate { Panels.Start(this, g); }; return g;
        }
        FrameworkElement SearchButton()
        {
            var b = new AppButton(this, T, new AppItem { Key = "search", Name = "Search", Icon = Ico.Picture("magnifier", T.Text, T.Accent) }); b.Press = delegate { Panels.Start(this, b); }; ends.Add(b); return b;
        }
        FrameworkElement Apps()
        {
            strip = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Background = Brushes.Transparent };
            return strip;
        }
        /// Icons inside e swell under the pointer, and their neighbours a little less, like the Dock.
        T_ Swell<T_>(T_ e) where T_ : Panel
        {
            if (!Store.S.Magnify || !U.Motion) return e; e.Background = Brushes.Transparent; zone = e;
            e.MouseMove += delegate(object s, MouseEventArgs a) { if (Drag.On) return; mouseX = a.GetPosition(this).X; Tick(); }; e.MouseLeave += delegate { mouseX = double.NaN; Tick(); }; return e;
        }
        public IEnumerable<FrameworkElement> AppRow { get { return strip == null ? new FrameworkElement[0] : strip.Children.OfType<FrameworkElement>().ToArray(); } }
        /// Back to normal size at once, so a drag starts from a steady row.
        public void Calm() { mouseX = double.NaN; foreach (var b in ends.Concat(AppRow.OfType<AppButton>())) b.Apply(1); UpdateLayout(); }
        TimeSpan drawn;
        void Tick() { if (ticking) return; ticking = true; drawn = TimeSpan.Zero; CompositionTarget.Rendering += Frame; }
        /// Grows the icons as if the pointer were on the nth app.
        public void PointAt(int n) { var b = (FrameworkElement)strip.Children[n]; mouseX = b.TranslatePoint(new Point(b.ActualWidth / 2, 0), this).X; if (!ticking) { ticking = true; CompositionTarget.Rendering += Frame; } }
        void Frame(object s, EventArgs e)
        {
            if (zone == null) { CompositionTarget.Rendering -= Frame; ticking = false; return; }
            var now = ((RenderingEventArgs)e).RenderingTime; if (now == drawn) return; double gone = drawn == TimeSpan.Zero ? 14 : Math.Min(60, (now - drawn).TotalMilliseconds), step = 1 - Math.Exp(-gone / 28); drawn = now; // by the clock, so a busy PC doesn't slow it down
            bool mac = T.Layout == BarLayout.Mac, moving = false; double reach = (T.Icon + (mac ? 13 : 14)) * (T.Retro ? 1.2 : 3.1) * Sc, max = mac ? .75 : T.Retro ? .2 : .95;
            foreach (var b in ends.Concat(strip == null ? new AppButton[0] : strip.Children.OfType<AppButton>()))
            {
                double d = double.IsNaN(mouseX) || !b.IsVisible ? reach : Math.Abs(mouseX - b.TranslatePoint(new Point(b.ActualWidth / 2, 0), this).X), want = d >= reach ? 1 : 1 + max * (Math.Cos(d / reach * Math.PI) + 1) / 2, v = b.Cur + (want - b.Cur) * step;
                if (Math.Abs(want - v) < .004) v = want; else moving = true; if (v != b.Cur) b.Apply(v);
            }
            if (!moving) { CompositionTarget.Rendering -= Frame; ticking = false; }
        }
        FrameworkElement WeatherChip()
        {
            var ic = new Ico("cloud", 18, T.Text, T.Accent2); var tx = U.Tx(T, "", 13, true); tx.Margin = new Thickness(7, 0, 0, 0); Tap b = null; b = Chip("weather", U.Row(ic, tx), "Weather", delegate { Panels.WeatherPanel(this, b); });
            ups.Add(delegate { ic.Set(Weather.Icon(Weather.Code, Weather.Day), T.Text, T.Accent2); tx.Text = Weather.Ready ? Weather.Deg(Weather.Temp) : "\u2013\u00B0"; }); return b;
        }
        FrameworkElement Status()
        {
            var net = new Ico("monitor-plug", 17, T.Text); var vol = new Ico("volume-up", 17, T.Text); var bat = U.Tx(T, "", 12); bat.Margin = new Thickness(8, 0, 0, 0); vol.Margin = new Thickness(9, 0, 0, 0);
            Tap b = null; b = Chip("control", U.Row(net, vol, bat), "Quick settings", delegate { Panels.Control(this, b); });
            b.MouseWheel += delegate(object s, MouseWheelEventArgs e) { Audio.Set(Audio.Volume + (e.Delta > 0 ? .02 : -.02)); App.Changed(); };
            ups.Add(delegate
            {
                net.Set(Stats.Icon, Stats.Online ? T.Text : T.Muted, Stats.Online ? T.Text : T.Muted); vol.Set(Audio.Muted || Audio.Volume == 0 ? "volume-xmark" : "volume-up", T.Text, T.Text);
                var p = System.Windows.Forms.SystemInformation.PowerStatus; bool has = (p.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0 && p.BatteryLifePercent <= 1; bat.Text = has ? Math.Round(p.BatteryLifePercent * 100) + "%" : ""; bat.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            }); return b;
        }
        FrameworkElement ClockChip()
        {
            var d = U.Tx(T, "", Menu ? 13 : 12.5, false, true); var c = U.Tx(T, "", 13, true); c.Margin = new Thickness(8, 0, 0, 0); Tap b = null; b = Chip("hub", U.Row(d, c), null, delegate { if (T.Layout == BarLayout.Mac) Panels.Side(this); else Panels.Hub(this, b); });
            ups.Add(delegate { var n = App.Now; d.Text = Store.S.ShowDate ? n.ToString("ddd d") : ""; c.Margin = new Thickness(Store.S.ShowDate ? 8 : 0, 0, 0, 0); c.Text = U.Time(n); U.Named(b, n.ToString("D") + ", " + c.Text); }); return b;
        }
        FrameworkElement MediaChip()
        {
            var art = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(Math.Min(7, T.Radius)), Background = C.B(T.Hover), VerticalAlignment = VerticalAlignment.Center }; var ti = U.Tx(T, "", 11.5, true); var ar = U.Tx(T, "", 10.5, false, true); ti.MaxWidth = ar.MaxWidth = 130; var words = U.Col(ti, ar); words.VerticalAlignment = VerticalAlignment.Center; words.Margin = new Thickness(9, 0, 10, 0); var wave = new Wave(T); var left = U.Tx(T, "", 13, true); left.Margin = new Thickness(8, 0, 2, 0);
            var glyph = new Ico("moon", 16, T.Accent); Tap b = null; b = Chip("media", U.Row(art, words, wave, left), "Home panel", delegate { Panels.Hub(this, b); }); b.Padding = new Thickness(5, 0, 9, 0);
            b.MouseWheel += delegate(object s, MouseWheelEventArgs e) { Audio.Set(Audio.Volume + (e.Delta > 0 ? .02 : -.02)); App.Changed(); };
            ups.Add(delegate
            {
                bool h = NowPlaying.Has; if (Menu) b.Visibility = h || Countdown.Running || Countdown.Rang ? Visibility.Visible : Visibility.Collapsed; words.Visibility = wave.Visibility = h ? Visibility.Visible : Visibility.Collapsed; ti.Text = NowPlaying.Title; ar.Text = NowPlaying.Artist; ar.Visibility = NowPlaying.Artist == "" ? Visibility.Collapsed : Visibility.Visible; wave.Run();
                if (h && NowPlaying.Art != null) { art.Background = new ImageBrush(NowPlaying.Art) { Stretch = Stretch.UniformToFill }; art.Child = null; } else { art.Background = C.B(h ? T.Hover : Colors.Transparent); glyph.Set(h ? "music" : Countdown.Running || Countdown.Rang ? "stopwatch" : "moon", T.Accent, T.Accent); if (art.Child == null) art.Child = glyph; }
                left.Text = Countdown.Rang ? "Time\u2019s up" : Countdown.Running ? Countdown.Left : ""; left.Foreground = C.B(Countdown.Rang ? T.Accent2 : T.Text); left.Visibility = left.Text == "" ? Visibility.Collapsed : Visibility.Visible;
            }); return b;
        }
        FrameworkElement MemoryChip() { return Gauge(() => Stats.Mem, () => Math.Round(Stats.Mem * 100) + "%", "Memory in use. Click for Task Manager", "taskmgr.exe"); }
        FrameworkElement DiskChip() { return Gauge(() => Stats.DiskUsed, () => (Stats.DiskFreeGb < 1 ? Math.Round(Stats.DiskFreeGb * 1024) + " MB" : Math.Round(Stats.DiskFreeGb) + " GB") + " free", "Space left on the Windows drive", "ms-settings:storagesense"); }
        FrameworkElement Gauge(Func<double> val, Func<string> text, string tip, string open)
        {
            var ring = new Ring(T); var m = U.Tx(T, "", 12.5, true); m.Margin = new Thickness(7, 0, 0, 0); var b = Chip(null, U.Row(ring, m), tip, delegate { AppTracker.LaunchSoon(open); });
            ups.Add(delegate { double v = Math.Round(val(), 2); if (v != ring.V) { ring.V = v; ring.InvalidateVisual(); } m.Text = text(); }); return b;
        }
        FrameworkElement CpuChip()
        {
            var c = U.Tx(T, "", 12.5, true); c.Margin = new Thickness(6, 0, 7, 0); c.MinWidth = 28; var sp = new Spark(T); var b = Chip(null, U.Row(new Ico("microchip", 16, T.Muted), c, sp), "Processor load. Click for Task Manager", delegate { AppTracker.LaunchSoon("taskmgr.exe"); });
            ups.Add(delegate { c.Text = Math.Round(Stats.Cpu * 100) + "%"; sp.InvalidateVisual(); }); return b;
        }
        FrameworkElement NetChip()
        {
            var d = U.Tx(T, "", Menu ? 13 : 11.5); var u = U.Tx(T, "", Menu ? 13 : 11.5); d.MinWidth = u.MinWidth = Menu ? 62 : 56; d.Margin = new Thickness(4, 0, 6, 0); u.Margin = new Thickness(4, 0, 0, 0); var b = Chip(null, U.Row(new Ico("arrow-down", 12, T.Accent), d, new Ico("arrow-up", 12, T.Accent2), u), "Network speed", delegate { AppTracker.LaunchSoon("ms-settings:network-status"); });
            ups.Add(delegate { d.Text = Stats.Rate(Stats.Down); u.Text = Stats.Rate(Stats.Up); }); return b;
        }

        /// The icons Windows is set to keep visible, after an arrow that opens the hidden ones.
        FrameworkElement TrayIcons()
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent }; anchors["tray"] = r; TrayRow = r; int seen = -1;
            ups.Add(delegate
            {
                var l = Tray.Shown(); if (seen == Tray.Version || Drag.On) return; seen = Tray.Version; r.Children.Clear(); Arrow = null; r.Margin = new Thickness(l.Count == 0 ? 0 : 4, 0, 0, 0);
                if (l.Count > 0) { Tap m = null; m = U.Tip(new Tap(T, new Ico(Top_ ? "chevron-down" : "chevron-up", 14, T.Text), delegate { Panels.TrayPanel(this, m); }) { Width = 26, Height = 26, Padding = new Thickness(6), Focusable = false }, T, "Show hidden icons"); r.Children.Add(m); Arrow = m; }
                foreach (var i in l.Where(x => x.Promoted)) { var b = Panels.TrayButton(T, i, 17, 26); b.Focusable = false; r.Children.Add(b); Tray.Draggable(b, i, 17, r); }
            }); return r;
        }

        // ---- layouts ------------------------------------------------------
        UIElement Item(string id)
        {
            switch (id)
            {
                case "disk": return DiskChip(); case "memory": return MemoryChip(); case "cpu": return CpuChip(); case "weather": return WeatherChip(); case "status": return Status();
                case "clock": return ClockChip(); case "media": return MediaChip(); case "net": return NetChip(); case "panel": return Chip("panel", new Ico("sidebar-right-3", 17, T.Text, T.Accent), "Side panel", delegate { Panels.Side(this); }); case "tray": return TrayIcons(); default: return Swell(U.Row(Store.S.ShowStart ? StartButton() : null, Store.S.ShowSearch ? SearchButton() : null, Apps()));
            }
        }
        static List<string> Shown { get { return Store.S.Order.Where(Store.S.Shows).ToList(); } }
        static int Family(string id) { return id == "disk" || id == "memory" || id == "cpu" ? 1 : id == "tray" || id == "panel" || id == "weather" || id == "status" || id == "clock" ? 2 : id == "media" ? 3 : id == "apps" ? 4 : 5; }
        FrameworkElement Islands()
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom }; var group = new List<UIElement>(); int fam = 0; Action flush = delegate { if (group.Count > 0) r.Children.Add(Pill(group.ToArray())); group.Clear(); };
            foreach (var id in Shown) { if (Family(id) != fam) flush(); fam = Family(id); group.Add(Item(id)); } flush(); return r; // related neighbours share an island
        }
        FrameworkElement OneBar()
        {
            var l = new List<UIElement>(); int fam = 0; foreach (var id in Shown) { if (l.Count > 0 && Family(id) != fam) l.Add(Sep()); fam = Family(id); l.Add(Item(id)); } return Pill(l.ToArray());
        }
        FrameworkElement Full()
        {
            var g = new Grid { Height = T.Height, HorizontalAlignment = HorizontalAlignment.Stretch }; g.Children.Add(new GlassPanel(T, back) { Flat = true, Radius = 0, Shadow = 0, TopEdge = true });
            var left = new List<UIElement>(); var right = new List<UIElement>(); bool center = !T.Mono && !T.Retro, past = false;
            foreach (var id in Shown)
            {
                if (id == "apps") { past = true; var main = (FrameworkElement)Item(id); main.VerticalAlignment = VerticalAlignment.Stretch; if (center) { main.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(main); } else left.Add(main); }
                else (center && !past && Family(id) != 3 && id != "status" && id != "clock" && id != "panel" ? left : right).Add(Item(id));
            }
            var L = U.Row(left.ToArray()); var R = U.Row(right.ToArray()); L.HorizontalAlignment = HorizontalAlignment.Left; R.HorizontalAlignment = HorizontalAlignment.Right; L.VerticalAlignment = R.VerticalAlignment = VerticalAlignment.Stretch; L.Margin = new Thickness(center ? 6 : 0, 0, 0, 0); g.Children.Add(L);
            if (T.Retro) { if (right.Count > 0) { var tray = new Grid { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 3, 3, 3) }; tray.Children.Add(new GlassPanel(T, null) { Sunken = true }); tray.Children.Add(R); g.Children.Add(tray); } } else { R.Margin = new Thickness(0, 0, 6, 0); g.Children.Add(R); }
            return g;
        }
        /// The largest size at which this Dock still fits its screen.
        double MostScale { get { var e = fit == null ? null : fit.Child as FrameworkElement; return e == null || e.ActualWidth < 1 ? 2 : Math.Min(2, Mon.Rc.W / Mon.Dpi / (e.ActualWidth + 32)); } }
        static IEnumerable<BarWindow> Docks { get { return App.Bars.Where(b => !b.Menu && b.T.Layout == BarLayout.Mac); } }
        /// Room above for the Dock to grow into while its divider is dragged. The space other windows keep clear changes at the end.
        void Stretch_() { Calm(); int h = Math.Min(Mon.Rc.H, (int)(340 * Mon.Dpi)); N.SetWindowPos(hwnd, N.TOPMOST, Mon.Rc.Left, Mon.Rc.Bottom - h, Mon.Rc.W, h, N.NOACTIVATE); }
        public static void SizeDocks(double to)
        {
            Store.S.DockScale = Math.Max(.5, Math.Min(to, Docks.Min(b => b.MostScale))); foreach (var b in Docks) { b.fit.MaxWidth = b.MaxFit; b.fit.LayoutTransform = new ScaleTransform(b.Sc, b.Sc); foreach (AppButton a in b.AppRow) a.SizeBadge(); }
        }
        public static void DockSized() { Store.Save(); foreach (var b in Docks) b.Place(); }
        /// The divider: drag it up for a bigger Dock, down for a smaller one, as on a Mac.
        FrameworkElement Divider()
        {
            var g = new Grid { Width = 13, Height = T.Height, Background = Brushes.Transparent, Cursor = Cursors.SizeNS, VerticalAlignment = VerticalAlignment.Bottom }; g.Children.Add(new Rectangle { Width = 1, Height = 48, Fill = C.B(C.A(T.Text, .22)), Margin = new Thickness(0, 0, 0, 17), VerticalAlignment = VerticalAlignment.Bottom });
            bool on = false; var from = new POINT(); double size = 1; Action end = delegate { if (!on) return; on = Drag.On = false; if (g.IsMouseCaptured) g.ReleaseMouseCapture(); DockSized(); App.AppsChanged(); };
            g.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs a) { if (!g.CaptureMouse()) return; Flyout.CloseAny(); N.GetCursorPos(out from); size = Sc; on = Drag.On = true; foreach (var b in Docks) b.Stretch_(); a.Handled = true; };
            g.MouseMove += delegate { if (!on) return; POINT p; N.GetCursorPos(out p); double tall = T.Height * Mon.Dpi; SizeDocks(size + (from.Y - p.Y) / tall); };
            g.MouseLeftButtonUp += delegate { end(); }; g.LostMouseCapture += delegate { end(); }; return U.Tip(g, T, "Drag up or down to resize");
        }
        FrameworkElement Dock()
        {
            var g = new Grid { MinHeight = Math.Ceiling(Math.Max(T.Height, T.Icon * 1.75 + 19)) }; g.Children.Add(new GlassPanel(T, back) { Height = T.Height, VerticalAlignment = VerticalAlignment.Bottom, Shadow = 10, Own = true, Pictures = true }); Light_(g);
            var bin = new AppButton(this, T, new AppItem { Key = "bin", Name = "Recycle Bin", Icon = Icons.App("shell:RecycleBinFolder", false), Pin = new Pin { Name = "Recycle Bin", Launch = "shell:RecycleBinFolder" } }); ends.Add(bin);
            var r = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(11, 0, 11, 0), VerticalAlignment = VerticalAlignment.Bottom }; if (Store.S.ShowStart) r.Children.Add(StartButton()); if (Store.S.ShowSearch) r.Children.Add(SearchButton()); if (Store.S.Shows("apps")) r.Children.Add(Apps()); r.Children.Add(Divider()); r.Children.Add(bin); g.Children.Add(Swell(r)); return g;
        }
        FrameworkElement MenuBar()
        {
            var g = new Grid { Height = 30, Background = C.B(C.A(Colors.Black, .012)) }; plate = new GlassPanel(T, back) { Flat = true, TopEdge = true, Radius = 0, Shadow = 0 }; g.Children.Add(plate); // a trace of colour, or clicks would fall through to the desktop
            Func<string, string, bool, Action<FrameworkElement>, Tap> mi = delegate(string id, string text, bool bold, Action<FrameworkElement> f) { Tap b = null; b = Chip(id, U.Tx(T, text, 13, bold), null, delegate { f(b); }); b.Margin = new Thickness(0, 3, 0, 3); b.Rad = new CornerRadius(6); return b; };
            Tap logo = null; logo = Chip("system", new Image { Source = WinLogo.Plain(T.Text), Tag = T.Text, Width = 15, Height = 15 }, "System", delegate { Panels.SystemMenu(this, logo); }); logo.Margin = new Thickness(0, 3, 0, 3); logo.Rad = new CornerRadius(6);
            var app = mi("appmenu", "", true, delegate(FrameworkElement a) { Panels.ActiveMenu(this, a); }); ups.Add(delegate { ((TextBlock)app.Content).Text = AppTracker.ForegroundName; });
            var L = U.Row(logo, app, mi("go", "Go", false, delegate(FrameworkElement a) { Panels.GoMenu(this, a); }), mi("window", "Window", false, delegate(FrameworkElement a) { Panels.WindowMenu(this, a); })); L.HorizontalAlignment = HorizontalAlignment.Left; L.Margin = new Thickness(8, 0, 0, 0); g.Children.Add(L);
            var r = new List<UIElement>(); UIElement live = null; foreach (var id in Shown.Where(x => x != "apps" && x != "clock")) { var e = Item(id); if (id == "media") { live = e; ((Tap)e).Bg = C.B(T.Soft); U.M((Tap)e, 4, 0, 4); } r.Add(e); }
            Tap find = null; find = Chip("search", new Ico("magnifier", 16, T.Text), "Search", delegate { Panels.Start(this, find); }); r.Add(find); if (Store.S.Shows("clock")) r.Add(ClockChip()); // the clock ends a Mac menu bar
            foreach (var e in r.OfType<Tap>()) { e.Margin = new Thickness(e.Margin.Left, 2, e.Margin.Right, 2); e.Rad = new CornerRadius(e == live ? 13 : 6); } var R = U.Row(r.ToArray()); R.HorizontalAlignment = HorizontalAlignment.Right; R.Margin = new Thickness(0, 0, 8, 0); g.Children.Add(R); rows = new[] { L, R }; pale = null; shaded = ""; ups.Add(Shade); Plate(false); return g;
        }
        GlassPanel plate; StackPanel[] rows; bool maxed;
        /// The menu bar's frosted strip is there while an app is maximized on its screen. Over the bare desktop the bar is clear.
        public void Maxed(bool on) { if (on == maxed) return; maxed = on; if (plate != null) Plate(true); }
        void Plate(bool ease)
        {
            bool on = maxed || Access.Solid || Access.Stark; U.Anim(plate, OpacityProperty, on ? 1 : 0, ease ? 220 : 1);
            Shade(); if (!ease) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(Shade));
        }
        bool? pale; string shaded = ""; Backdrop shadedOn; readonly List<KeyValuePair<FrameworkElement, double[]>> behind = new List<KeyValuePair<FrameworkElement, double[]>>();
        /// The whole menu bar is written in one colour, white or black, whichever reads better across everything behind it.
        /// Only an item that is still hard to read there (below 3 to 1) gets a faint, wide shadow of the opposite shade.
        void Shade()
        {
            if (rows == null) return; bool light = pale ?? T.Dark; var b = T.Blur ? Backdrops.Edge(Mon, true) : null; Theme day = T.Inked(false), night = T.Inked(true);
            bool strip_ = maxed || Access.Solid || Access.Stark; var items = b == null || b.Near == null ? new List<FrameworkElement>() : rows.SelectMany(r => r.Children.OfType<FrameworkElement>()).Where(x => x.IsVisible && x.ActualWidth >= 2 && IsAncestorOf(x)).ToList();
            var now = strip_ + string.Join(" ", items.Select(x => (int)(x.TranslatePoint(new Point(0, 0), this).X / 4) + "+" + (int)(x.ActualWidth / 4)).ToArray());
            if (items.Count > 0 && (now != shaded || b != shadedOn))
            {
                shaded = now; shadedOn = b; behind.Clear(); var from = strip_ ? b.Far : b.Near; double k = Mon.Dpi / b.Step, sum = 0, all = 0; int tall = Math.Max(1, Math.Min(b.H, (int)(ReserveDip * k)));
                foreach (var x in items)
                {
                    double at = x.TranslatePoint(new Point(0, 0), this).X * k, end = x.TranslatePoint(new Point(x.ActualWidth, 0), this).X * k; var l = new List<double>();
                    for (int y = 0; y < tall; y += 2) for (int i = Math.Max(0, (int)at); i < Math.Min(b.W, end); i += 2) { int p = (y * b.W + i) * 4; var c = Color.FromRgb(from[p + 2], from[p + 1], from[p]); l.Add(C.Lum(strip_ ? C.Mix(c, T.Tint, T.Alpha) : c)); }
                    if (l.Count == 0) continue; l.Sort(); double white = Apart(night.Text, l[(int)((l.Count - 1) * .7)]), black = Apart(day.Text, l[(int)((l.Count - 1) * .3)]); behind.Add(new KeyValuePair<FrameworkElement, double[]>(x, new[] { white, black })); sum += Math.Log(Math.Min(white, 4.5) / Math.Min(black, 4.5)) * x.ActualWidth; all += x.ActualWidth;
                }
                if (all == 0) { shaded = ""; return; } double lean = sum / all; light = lean > ((pale ?? true) ? -.7 : -.55); pale = light; // beyond 4.5 to 1 more contrast counts for nothing; close calls go to white, and a little slack stops it flipping back and forth
            }
            foreach (var r in rows) Ink(r, light ? night : day); var shade = light ? Colors.Black : Colors.White;
            foreach (var x in behind) { var had = x.Key.Effect as System.Windows.Media.Effects.DropShadowEffect; bool need = x.Value[light ? 0 : 1] < (had == null ? 3 : 3.3); if (need == (had != null) && (had == null || had.Color == shade)) continue; x.Key.Effect = need ? Soft(16, shade) : null; }
        }
        static double Apart(Color ink, double behind) { double i = C.Lum(ink); return (Math.Max(i, behind) + .05) / (Math.Min(i, behind) + .05); }
        /// Writes text, icons and gauges in this theme's one ink. Pictures, such as other apps' tray icons, stay as they are.
        static void Ink(DependencyObject o, Theme to)
        {
            var t = o as TextBlock; var i = o as Ico; var g = o as Image; var p = o as Tap; var r = o as Ring; var s = o as Spark; var w = o as Wave;
            if (t != null) { var b = t.Foreground as SolidColorBrush; if (b == null || b.Color != to.Text) t.Foreground = C.B(to.Text); }
            else if (i != null) i.Set(i.Name_, to.Text, to.Text);
            else if (g != null && g.Tag is Color) { if ((Color)g.Tag != to.Text) { g.Tag = to.Text; g.Source = WinLogo.Plain(to.Text); } }
            else if (p != null) p.Over = C.B(to.Hover);
            else if (r != null && r.T != to) { r.T = to; r.InvalidateVisual(); }
            else if (s != null && s.T != to) { s.T = to; s.InvalidateVisual(); }
            else if (w != null && w.T != to) { w.T = to; w.InvalidateVisual(); }
            for (int n = 0; n < VisualTreeHelper.GetChildrenCount(o); n++) Ink(VisualTreeHelper.GetChild(o, n), to);
        }
        static System.Windows.Media.Effects.Effect Soft(double blur, Color c) { return new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 0, BlurRadius = blur, Opacity = .4, Color = c }; }
        public FrameworkElement Anchor(string id) { FrameworkElement e; return anchors.TryGetValue(id, out e) ? e : null; }
        public IntPtr Hwnd { get { return hwnd; } }
    }

    /// The four squares of Windows, for the Start button.
    static class WinLogo
    {
        static ImageSource Draw(Brush b, double inset)
        {
            var g = new GeometryGroup(); foreach (var x in new[] { 0.0, 10.4 }) foreach (var y in new[] { 0.0, 10.4 }) g.Children.Add(new RectangleGeometry(new Rect(x, y, 9.6, 9.6), .7, .7));
            var d = new DrawingGroup(); d.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(-inset, -inset, 20 + inset * 2, 20 + inset * 2)))); d.Children.Add(new GeometryDrawing(b, null, g)); var i = new DrawingImage(d); i.Freeze(); return i;
        }
        public static readonly ImageSource Blue = Draw(new LinearGradientBrush(C.Hex("#7FDBFF"), C.Hex("#0A84E8"), new Point(0, 0), new Point(1, 1)), 1.6);
        public static ImageSource Plain(Color c) { return Draw(C.B(c), 0); }
    }

    /// Moonbar's own mark: a crescent.
    public class Logo : FrameworkElement
    {
        readonly Theme t; readonly double s; public Logo(Theme th, double size) { t = th; s = size; Width = Height = size; VerticalAlignment = VerticalAlignment.Center; HorizontalAlignment = HorizontalAlignment.Center; IsHitTestVisible = false; }
        protected override void OnRender(DrawingContext dc)
        {
            var g = new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(new Point(s * .5, s * .5), s * .5, s * .5), new EllipseGeometry(new Point(s * .72, s * .32), s * .42, s * .42)); bool plain = t.Layout == BarLayout.Mac;
            dc.DrawGeometry(C.B(plain ? t.Text : t.Accent), null, g); dc.DrawEllipse(C.B(plain ? t.Text : C.Mix(t.Accent, t.Dark ? Colors.White : t.Accent2, .55)), null, new Point(s * .78, s * .26), s * .14, s * .14);
        }
    }
}
