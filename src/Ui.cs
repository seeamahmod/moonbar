// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Moonbar
{
    /// Nucleo icons, drawn from the SVG bodies in assets/icons.txt.
    public class Ico : FrameworkElement
    {
        class Part { public Geometry G; public double Stroke; public bool Fill, Second; }
        static Dictionary<string, List<Part>> all;
        public string Name_; public Color Col, Col2; public double Size;
        public Ico(string name, double size, Color c, Color? second = null) { Name_ = name; Size = size; Col = c; Col2 = second ?? c; Width = Height = size; IsHitTestVisible = false; VerticalAlignment = VerticalAlignment.Center; SnapsToDevicePixels = false; }
        public void Set(string n, Color c, Color c2) { if (n == Name_ && c == Col && c2 == Col2) return; Name_ = n; Col = c; Col2 = c2; InvalidateVisual(); }
        static double D(System.Xml.XmlElement e, string a) { double d; return double.TryParse(e.GetAttribute(a), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0; }
        static void Load()
        {
            all = new Dictionary<string, List<Part>>();
            using (var r = new StreamReader(typeof(Ico).Assembly.GetManifestResourceStream("icons.txt")))
                foreach (var line in r.ReadToEnd().Split('\n'))
                {
                    var p = line.Split('\t'); if (p.Length < 2) continue; var x = new System.Xml.XmlDocument(); x.LoadXml("<g>" + p[1].Trim() + "</g>"); var l = new List<Part>();
                    foreach (var e in x.GetElementsByTagName("*").OfType<System.Xml.XmlElement>())
                    {
                        Geometry g = null;
                        switch (e.Name)
                        {
                            case "path": g = Geometry.Parse(Clean(e.GetAttribute("d"))); break;
                            case "circle": g = new EllipseGeometry(new Point(D(e, "cx"), D(e, "cy")), D(e, "r"), D(e, "r")); break;
                            case "ellipse": g = new EllipseGeometry(new Point(D(e, "cx"), D(e, "cy")), D(e, "rx"), D(e, "ry")); break;
                            case "line": g = new LineGeometry(new Point(D(e, "x1"), D(e, "y1")), new Point(D(e, "x2"), D(e, "y2"))); break;
                            case "rect": g = new RectangleGeometry(new Rect(D(e, "x"), D(e, "y"), D(e, "width"), D(e, "height")), D(e, "rx"), D(e, "rx")); break;
                            case "polyline": g = Geometry.Parse("M" + e.GetAttribute("points")); break;
                        }
                        if (g == null) continue;
                        if (e.HasAttribute("transform"))
                        {
                            // SVG applies a list of transforms right to left
                            var all_ = Matrix.Identity;
                            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(e.GetAttribute("transform"), @"(rotate|translate|matrix)\(([^)]*)\)"))
                            {
                                var v = m.Groups[2].Value.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray(); var one = Matrix.Identity;
                                if (m.Groups[1].Value == "rotate") one.RotateAt(v[0], v.Length > 1 ? v[1] : 0, v.Length > 2 ? v[2] : 0); else if (m.Groups[1].Value == "matrix") one = new Matrix(v[0], v[1], v[2], v[3], v[4], v[5]); else one.Translate(v[0], v.Length > 1 ? v[1] : 0);
                                all_.Prepend(one);
                            }
                            g = g.Clone(); g.Transform = new MatrixTransform(all_);
                        }
                        g.Freeze(); bool st = e.GetAttribute("stroke") != "" && e.GetAttribute("stroke") != "none";
                        l.Add(new Part { G = g, Stroke = st ? Math.Max(1, D(e, "stroke-width")) : 0, Fill = e.GetAttribute("fill") != "none" && !(st && !e.HasAttribute("fill")), Second = e.GetAttribute("data-color") == "color-2" });
                    }
                    all[p[0]] = l;
                }
        }
        /// SVG lets arc flags run together ("a1 1 0 012 2"); WPF does not, so separate them.
        static string Clean(string d)
        {
            var o = new StringBuilder(); int i = 0, n = 0; char cmd = ' ';
            while (i < d.Length)
            {
                char c = d[i];
                if (char.IsLetter(c) && c != 'e') { cmd = c; n = 0; o.Append(c); i++; continue; }
                if (c == ' ' || c == ',' || c == '\n') { i++; continue; }
                if ((cmd == 'a' || cmd == 'A') && (n % 7 == 3 || n % 7 == 4)) { o.Append(c).Append(' '); i++; n++; continue; }
                int s = i; if (c == '-' || c == '+') i++; bool dot = false;
                while (i < d.Length) { c = d[i]; if (char.IsDigit(c)) i++; else if (c == '.' && !dot) { dot = true; i++; } else if (c == 'e') { i++; if (d[i] == '-') i++; } else break; }
                if (i == s) { i++; continue; }
                o.Append(d, s, i - s).Append(' '); n++;
            }
            return o.ToString();
        }
        protected override void OnRender(DrawingContext dc) { Paint(dc, Name_, Size, Col, Col2); }
        /// The icon as a picture, for places that take an app icon.
        public static ImageSource Picture(string name, Color c, Color c2) { var d = new DrawingGroup(); using (var dc = d.Open()) { dc.DrawRectangle(Brushes.Transparent, null, new Rect(-1, -1, 20, 20)); Paint(dc, name, 18, c, c2); } var i = new DrawingImage(d); i.Freeze(); return i; }
        static void Paint(DrawingContext dc, string name, double size, Color Col, Color Col2)
        {
            if (all == null) Load(); List<Part> l; if (name == null || !all.TryGetValue(name, out l)) return;
            dc.PushTransform(new ScaleTransform(size / 18, size / 18));
            foreach (var p in l) { var b = C.B(p.Second ? Col2 : Col); dc.DrawGeometry(p.Fill ? b : null, p.Stroke > 0 ? new Pen(b, p.Stroke) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round } : null, p.G); }
            dc.Pop();
        }
    }

    public class Tap : Button
    {
        static DependencyProperty Dp(string n, Type t, object d) { return DependencyProperty.Register(n, t, typeof(Tap), new PropertyMetadata(d)); }
        public static readonly DependencyProperty BgProperty = Dp("Bg", typeof(Brush), Brushes.Transparent), OverProperty = Dp("Over", typeof(Brush), Brushes.Transparent), RadProperty = Dp("Rad", typeof(CornerRadius), new CornerRadius(8)), RingProperty = Dp("Ring", typeof(Brush), Brushes.White), LineProperty = Dp("Line", typeof(Brush), Brushes.Transparent);
        public Brush Bg { get { return (Brush)GetValue(BgProperty); } set { SetValue(BgProperty, value); } }
        public Brush Over { get { return (Brush)GetValue(OverProperty); } set { SetValue(OverProperty, value); } }
        public Brush Ring { get { return (Brush)GetValue(RingProperty); } set { SetValue(RingProperty, value); } }
        public Brush Line { get { return (Brush)GetValue(LineProperty); } set { SetValue(LineProperty, value); } }
        public CornerRadius Rad { get { return (CornerRadius)GetValue(RadProperty); } set { SetValue(RadProperty, value); } }
        public Action Held; static ControlTemplate tpl;
        public Tap(Theme t, object content, Action click)
        {
            if (tpl == null) tpl = (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:m='clr-namespace:Moonbar;assembly=Moonbar' TargetType='{x:Type m:Tap}'><Grid Background='Transparent'><Border Background='{TemplateBinding Bg}' BorderBrush='{TemplateBinding Line}' BorderThickness='1' CornerRadius='{TemplateBinding Rad}'/><Border x:Name='o' Opacity='0' Background='{TemplateBinding Over}' CornerRadius='{TemplateBinding Rad}'/><Border x:Name='f' Opacity='0' BorderThickness='2' BorderBrush='{TemplateBinding Ring}' CornerRadius='{TemplateBinding Rad}'/><ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/></Grid><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='o' Property='Opacity' Value='1'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='o' Property='Opacity' Value='.6'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='f' Property='Opacity' Value='1'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
            Template = tpl; Content = content; FocusVisualStyle = null; Over = C.B(t.Hover); Ring = C.B(t.Accent); Foreground = C.B(t.Text); HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Center;
            if (t.Radius < 8) Rad = new CornerRadius(t.Radius); if (click != null) Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; click(); }; // a button inside another must not press both
        }
    }

    public class Slide : FrameworkElement
    {
        public Theme T; public double Value; public string Icon; public Action<double> Changed; public bool Thin, Glass; public bool Dragging;
        static readonly DependencyProperty HeldProperty = DependencyProperty.Register("Held", typeof(double), typeof(Slide), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public Slide(Theme t, string icon, double v, Action<double> f) { T = t; Icon = icon; Value = v; Changed = f; Height = 32; Focusable = true; FocusVisualStyle = null; Cursor = Cursors.Hand; AutomationProperties.SetName(this, icon.StartsWith("vol") ? "Volume" : icon == "sun" ? "Brightness" : "Position"); }
        void At(MouseEventArgs e) { double pad = Thin ? 0 : Glass ? 13 : Height / 2; Value = Math.Max(0, Math.Min(1, (e.GetPosition(this).X - pad) / Math.Max(1, ActualWidth - pad * 2))); InvalidateVisual(); if (!Thin) Changed(Value); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { CaptureMouse(); Dragging = true; At(e); if (Glass) U.Anim(this, HeldProperty, 1, 160); }
        protected override void OnMouseMove(MouseEventArgs e) { if (Dragging) At(e); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!Dragging) return; Dragging = false; ReleaseMouseCapture(); if (Glass) U.Anim(this, HeldProperty, 0, 260); if (Thin) Changed(Value); }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { if (!Thin) { Step(e.Delta > 0 ? .02 : -.02); e.Handled = true; } }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.Key == Key.Left || e.Key == Key.Down) { Step(-.02); e.Handled = true; } if (e.Key == Key.Right || e.Key == Key.Up) { Step(.02); e.Handled = true; } }
        void Step(double d) { Value = Math.Max(0, Math.Min(1, Value + d)); InvalidateVisual(); Changed(Value); }
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { InvalidateVisual(); }
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { InvalidateVisual(); }
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight; dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            if (Thin) { double y = h / 2 - 1.5; dc.DrawRoundedRectangle(C.B(T.Hover), null, new Rect(0, y, w, 3), 1.5, 1.5); dc.DrawRoundedRectangle(C.B(T.Accent), null, new Rect(0, y, w * Value, 3), 1.5, 1.5); dc.DrawEllipse(C.B(T.Accent), null, new Point(w * Value, h / 2), 5, 5); return; }
            if (Glass)
            {
                double y = h / 2 - 3, x = 13 + (w - 26) * Value; dc.DrawRoundedRectangle(C.B(C.A(T.Text, .24)), null, new Rect(0, y, w, 6), 3, 3); dc.DrawRoundedRectangle(C.B(T.Dark ? C.A(Colors.White, .95) : T.Accent), null, new Rect(0, y, x, 6), 3, 3);
                // held, the knob lifts into clear glass and shows the track underneath, larger
                double k = (double)GetValue(HeldProperty), kw = 26 + 12 * k, kh = 17 + 9 * k; var knob = new Rect(x - kw / 2, h / 2 - kh / 2, kw, kh); double kq = kh / 2;
                for (int i = 3; i > 0; i--) dc.DrawRoundedRectangle(C.B(C.A(Colors.Black, .09)), null, new Rect(knob.X - i * .7, knob.Y + .1 - i * .4, kw + i * 1.4, kh + i * 1.4), kq + .5, kq + .5);
                if (k > 0) { dc.PushClip(new RectangleGeometry(knob, kq, kq)); dc.DrawRectangle(C.B(C.Mix(T.Tint, Colors.White, T.Dark ? .22 : .5)), null, knob); dc.DrawRectangle(C.B(C.A(T.Text, .24)), null, new Rect(knob.X, h / 2 - 5, kw, 10)); dc.DrawRectangle(C.B(T.Dark ? C.A(Colors.White, .95) : T.Accent), null, new Rect(knob.X, h / 2 - 5, kw * Value, 10)); dc.Pop(); }
                dc.DrawRoundedRectangle(C.B(C.A(Colors.White, 1 - .84 * k)), IsKeyboardFocused && k < .5 ? new Pen(C.B(T.Accent), 2) : null, knob, kq, kq);
                if (k > 0) { var e = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(.6, 1) }; e.GradientStops.Add(new GradientStop(C.A(Colors.White, .95 * k), 0)); e.GradientStops.Add(new GradientStop(C.A(Colors.White, .25 * k), .5)); e.GradientStops.Add(new GradientStop(C.A(Colors.White, .8 * k), 1)); dc.DrawRoundedRectangle(null, new Pen(e, 1.2), new Rect(knob.X + .6, knob.Y + .6, kw - 1.2, kh - 1.2), kq - .6, kq - .6); }
                return;
            }
            double q = Math.Min(h / 2, T.Radius < 8 ? T.Radius : 99); dc.DrawRoundedRectangle(C.B(T.Hover), IsKeyboardFocused ? new Pen(C.B(T.Accent), 2) : null, new Rect(0, 0, w, h), q, q);
            dc.DrawRoundedRectangle(C.B(T.Accent), null, new Rect(0, 0, h + (w - h) * Value, h), q, q);
        }
    }

    public class Ring : FrameworkElement
    {
        public Theme T; public double V, Thick = 2.4; public Ring(Theme t) { T = t; Width = Height = 18; VerticalAlignment = VerticalAlignment.Center; }
        protected override void OnRender(DrawingContext dc)
        {
            double r = Width / 2 - Thick * .62; var c = new Point(Width / 2, Width / 2); dc.DrawEllipse(null, new Pen(C.B(T.Line), Thick), c, r, r); double a = Math.Max(.01, Math.Min(.999, V)) * Math.PI * 2;
            var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(new Point(c.X, c.Y - r), false, false); x.ArcTo(new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)), new Size(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true, true); }
            dc.DrawGeometry(null, new Pen(C.B(V > .9 ? T.Accent2 : T.Accent), Thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
        }
    }
    public class Spark : FrameworkElement
    {
        public Theme T; public Spark(Theme t) { T = t; Width = 40; Height = 16; VerticalAlignment = VerticalAlignment.Center; }
        protected override void OnRender(DrawingContext dc)
        {
            double[] h; lock (Stats.CpuHist) h = Stats.CpuHist.ToArray(); if (h.Length < 2) return; var g = new StreamGeometry();
            using (var x = g.Open()) for (int i = 0; i < h.Length; i++) { var p = new Point(Width - (h.Length - 1 - i) * Width / 23, Height - 1.5 - h[i] * (Height - 3)); if (i == 0) x.BeginFigure(p, false, false); else x.LineTo(p, true, true); }
            dc.DrawGeometry(null, new Pen(C.B(T.Accent), 1.4) { LineJoin = PenLineJoin.Round }, g);
        }
    }
    /// Five bars that follow the loudness of whatever is playing.
    public class Wave : FrameworkElement
    {
        public Theme T; readonly double[] v = new double[5]; double t; string drawn = ""; DispatcherTimer tm;
        public Wave(Theme th) { T = th; Width = 22; Height = 14; VerticalAlignment = VerticalAlignment.Center; tm = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(66) }; tm.Tick += delegate { Step(); }; IsVisibleChanged += delegate { Run(); }; Unloaded += delegate { tm.Stop(); }; }
        public void Run() { if (NowPlaying.Playing && IsVisible) tm.Start(); }
        void Step()
        {
            double p = NowPlaying.Playing ? Math.Pow(Audio.Peak(), .7) : 0; t += .5; bool still = true;
            for (int i = 0; i < 5; i++) { double k = p * (.45 + .55 * Math.Abs(Math.Sin(t * (1 + i * .37) + i * 1.9))); v[i] += (k - v[i]) * .5; if (v[i] > .02) still = false; }
            var now = string.Join(",", v.Select(x => (int)Math.Round(Math.Max(3, x * Height) * 2))); if (now != drawn) { drawn = now; InvalidateVisual(); } // silence costs nothing
            if (!NowPlaying.Playing && still) tm.Stop();
        }
        protected override void OnRender(DrawingContext dc) { for (int i = 0; i < 5; i++) { double h = Math.Max(3, v[i] * Height); dc.DrawRoundedRectangle(C.B(T.Accent), null, new Rect(i * 4.5, (Height - h) / 2, 2.6, h), 1.3, 1.3); } }
    }

    static class U
    {
        public static TextBlock Tx(Theme t, string s, double size, bool bold = false, bool muted = false)
        {
            return new TextBlock { Text = s, FontSize = size, FontFamily = t.Face, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = C.B(muted ? t.Muted : t.Text), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        }
        public static T M<T>(T e, double l, double t = 0, double r = 0, double b = 0) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
        public static StackPanel Row(params UIElement[] c) { var s = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (var e in c) if (e != null) s.Children.Add(e); return s; }
        public static StackPanel Col(params UIElement[] c) { var s = new StackPanel(); foreach (var e in c) if (e != null) s.Children.Add(e); return s; }
        /// Left content fills, right content hugs.
        public static Grid Split(UIElement a, UIElement b)
        {
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.Children.Add(a); Grid.SetColumn(b, 1); g.Children.Add(b); return g;
        }
        public static UniformGrid_ Cols(int n, params UIElement[] c) { var g = new UniformGrid_ { Columns = n }; foreach (var e in c) g.Children.Add(e); return g; }
        public static T Named<T>(T e, string name) where T : FrameworkElement { AutomationProperties.SetName(e, name); return e; }
        public static T Tip<T>(T e, Theme t, string s) where T : FrameworkElement
        {
            Named(e, s); e.ToolTip = new ToolTip { Content = Tx(t, s, 12), Background = C.B(C.A(C.Mix(t.Tint, t.Dark ? Colors.White : Colors.White, t.Dark ? .08 : .3), 1)), Foreground = C.B(t.Text), BorderBrush = C.B(t.Line), Padding = new Thickness(9, 5, 9, 6), HasDropShadow = false };
            ToolTipService.SetInitialShowDelay(e, 350); ToolTipService.SetPlacement(e, Store.S.Top ? System.Windows.Controls.Primitives.PlacementMode.Bottom : System.Windows.Controls.Primitives.PlacementMode.Top); return e;
        }
        public static bool Motion { get { return SystemParameters.ClientAreaAnimation; } }
        public static void Anim(IAnimatable e, DependencyProperty p, double to, int ms, IEasingFunction f = null)
        {
            if (!Motion) ms = 1; e.BeginAnimation(p, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = f ?? new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        public static TextBox Input(Theme t, string hint, double size = 13)
        {
            var x = (TextBox)XamlReader.Parse("<TextBox xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'><TextBox.Template><ControlTemplate TargetType='TextBox'><Grid><TextBlock x:Name='h' Text='{TemplateBinding Tag}' Opacity='.6' IsHitTestVisible='False' VerticalAlignment='Center' Margin='2,0,0,0' Visibility='Collapsed'/><ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center'/></Grid><ControlTemplate.Triggers><Trigger Property='Text' Value=''><Setter TargetName='h' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate></TextBox.Template></TextBox>");
            x.Tag = hint; x.FontSize = size; x.FontFamily = t.Face; x.Foreground = C.B(t.Text); x.CaretBrush = C.B(t.Accent); x.SelectionBrush = C.B(t.Accent); x.Background = Brushes.Transparent; x.FocusVisualStyle = null; AutomationProperties.SetName(x, hint); return x;
        }
        public static Border Card(Theme t, UIElement c, double pad = 12) { return new Border { Background = C.B(t.Soft), CornerRadius = new CornerRadius(Math.Min(t.Liquid ? 10 : 14, t.Radius)), Padding = new Thickness(pad), Child = c, BorderThickness = new Thickness(t.Radius < 8 ? 1 : 0), BorderBrush = C.B(t.Line) }; }
        /// Content dissolves as it scrolls under what is above and below, instead of being cut off.
        public static void SoftEdges(ScrollViewer v)
        {
            v.ScrollChanged += delegate
            {
                double h = v.ViewportHeight, up = Math.Min(1, v.VerticalOffset / 24), down = Math.Min(1, Math.Max(0, v.ScrollableHeight - v.VerticalOffset) / 24); if (h < 60 || up + down < .02) { v.OpacityMask = null; return; }
                var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; g.GradientStops.Add(new GradientStop(C.A(Colors.Black, 1 - up), 0)); g.GradientStops.Add(new GradientStop(Colors.Black, 26 / h)); g.GradientStops.Add(new GradientStop(Colors.Black, 1 - 26 / h)); g.GradientStops.Add(new GradientStop(C.A(Colors.Black, 1 - down), 1)); v.OpacityMask = g;
            };
        }
        public static string Time(DateTime d) { return d.ToString(Store.S.Hour24 ? "HH:mm" : "h:mm tt", CultureInfo.InvariantCulture); }
        public static ResourceDictionary ScrollStyle()
        {
            return (ResourceDictionary)XamlReader.Parse("<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'><Style TargetType='ScrollBar'><Setter Property='Width' Value='8'/><Setter Property='MinWidth' Value='8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='#808080' Opacity='.55' CornerRadius='2' Margin='3,2,1,2'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter></Style></ResourceDictionary>");
        }
    }
    public class UniformGrid_ : System.Windows.Controls.Primitives.UniformGrid { }
}
