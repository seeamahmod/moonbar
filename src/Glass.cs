// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moonbar
{
    public class Backdrop { public BitmapSource Img; public RECT Area; public byte[] Near, Far; public int W, H; public double Step = 1; }

    /// Supplies the blurred picture behind each piece of glass. The bar sits in space it reserves, so what is
    /// behind it is always the wallpaper; panels photograph the screen at the moment they open.
    static class Backdrops
    {
        const int Q = 4; // work at quarter size: the result is blurred anyway
        static readonly Dictionary<string, Backdrop> cache = new Dictionary<string, Backdrop>(); static string sig = "";

        public static Backdrop Wall(Mon m)
        {
            string k = m.Name + m.Rc.W + "x" + m.Rc.H + "/" + (int)Theme.Cur.BlurPx; Backdrop b;
            if (cache.TryGetValue(k, out b)) return b;
            try { b = Make(m); } catch (Exception e) { Store.Log(e); b = null; }
            return cache[k] = b;
        }
        public static bool CheckChanged()
        {
            var s = Signature(); if (s == sig) return false; sig = s; cache.Clear(); return true;
        }
        static string Signature()
        {
            string s = Mon.Signature() + Demo.Wall + Access.Read();
            DeviceTheme.Walls(delegate(IDesktopWallpaper w)
            {
                uint n, bg; int pos; w.GetMonitorDevicePathCount(out n); w.GetPosition(out pos); w.GetBackgroundColor(out bg); s += pos + "," + bg;
                for (uint i = 0; i < n; i++) { IntPtr p; if (w.GetWallpaper(DeviceTheme.IdAt(w, i), out p) == 0) { var f = DeviceTheme.Take(p); s += "|" + f; if (f != "" && File.Exists(f)) s += File.GetLastWriteTimeUtc(f).Ticks; } }
            });
            return s;
        }
        /// The wallpaper as it appears on a monitor, unblurred and small, for theme previews.
        public static BitmapSource Sharp(Mon m) { string k = "sharp" + m.Name; Backdrop b; if (!cache.TryGetValue(k, out b)) { try { b = new Backdrop { Img = Draw(m, Demo.On ? 1 : Q) }; } catch (Exception e) { Store.Log(e); } cache[k] = b; } return b == null ? null : b.Img; }
        /// The wallpaper along one edge of a monitor, once nearly sharp and once frosted: what the Dock and islands are looking through.
        public static Backdrop Edge(Mon m, bool top)
        {
            string k = "edge" + (int)(Store.S.Glass * 100) + m.Name + m.Rc.W + "x" + m.Rc.H; Backdrop b; if (cache.TryGetValue(k + top, out b)) return b;
            try
            {
                var all = new FormatConvertedBitmap(Draw(m, 2), PixelFormats.Bgr32, null, 0); int tall = Math.Min(all.PixelHeight, (int)(130 * m.Dpi)); double step = m.Rc.W / (double)all.PixelWidth;
                foreach (var up in new[] { top })
                {
                    int y = up ? 0 : all.PixelHeight - tall; var p = new Backdrop { W = all.PixelWidth, H = tall, Step = step, Near = new byte[all.PixelWidth * tall * 4] }; int t0 = up ? m.Rc.Top : m.Rc.Bottom - (int)(tall * step); p.Area = new RECT(m.Rc.Left, t0, m.Rc.Right, t0 + (int)(tall * step));
                    all.CopyPixels(new Int32Rect(0, y, p.W, tall), p.Near, p.W * 4, 0); Frost(p, new byte[p.Near.Length]); cache[k + up] = p;
                }
                return cache[k + top];
            }
            catch (Exception e) { Store.Log(e); return Wall(m); }
        }
        static Backdrop Make(Mon m) { return new Backdrop { Area = m.Rc, Img = Blur(Draw(m), Theme.Cur.BlurPx) }; }
        static BitmapImage picture; static string pictureOf = ""; static double pictureFor; static System.Windows.Threading.DispatcherTimer forget;
        /// Reading a large wallpaper is the slowest part of drawing the bars, so one reading serves every bar and screen drawn in the next moments.
        static BitmapImage Decode(Stream fs, string file, double iw, double want)
        {
            string k = file + File.GetLastWriteTimeUtc(file).Ticks; want = Math.Max(1, Math.Min(iw, want)); if (picture != null && pictureOf == k && pictureFor >= want - 1) return picture;
            var im = new BitmapImage(); im.BeginInit(); im.CacheOption = BitmapCacheOption.OnLoad; im.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; im.StreamSource = fs; im.DecodePixelWidth = (int)want; im.EndInit(); im.Freeze(); picture = im; pictureOf = k; pictureFor = want;
            if (forget == null) { forget = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) }; forget.Tick += delegate { forget.Stop(); picture = null; }; } forget.Stop(); forget.Start(); return im;
        }
        static BitmapSource Draw(Mon m, int Q = Backdrops.Q)
        {
            string file = ""; int pos = 4; uint bg = 0; RECT span = m.Rc;
            DeviceTheme.Walls(delegate(IDesktopWallpaper w)
            {
                uint n; w.GetMonitorDevicePathCount(out n); w.GetPosition(out pos); w.GetBackgroundColor(out bg);
                for (uint i = 0; i < n; i++)
                {
                    var id = DeviceTheme.IdAt(w, i); RECT r; if (id == "" || w.GetMonitorRECT(id, out r) != 0) continue;
                    span = new RECT(Math.Min(span.Left, r.Left), Math.Min(span.Top, r.Top), Math.Max(span.Right, r.Right), Math.Max(span.Bottom, r.Bottom));
                    if (r.Left == m.Rc.Left && r.Top == m.Rc.Top) { IntPtr p; if (w.GetWallpaper(id, out p) == 0) file = DeviceTheme.Take(p); }
                }
            });
            if (Demo.On) { file = Demo.Wall; pos = 4; bg = 0; span = m.Rc; }
            int W = Math.Max(1, m.Rc.W / Q), H = Math.Max(1, m.Rc.H / Q);
            var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (var dc = v.RenderOpen())
            {
                dc.DrawRectangle(C.B(Color.FromRgb((byte)bg, (byte)(bg >> 8), (byte)(bg >> 16))), null, new Rect(0, 0, W, H));
                if (file != "" && File.Exists(file))
                {
                    BitmapImage im = null; using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        double iw, ih; var f = BitmapFrame.Create(fs, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None); iw = f.PixelWidth; ih = f.PixelHeight; fs.Position = 0; im = Decode(fs, file, iw, Math.Max(Math.Max(W * 2.0, H * 2.0 * iw / ih), Mon.All().Max(z => Math.Max(z.Rc.W, z.Rc.H * iw / ih))));
                        double sw = W, sh = H, ox = 0, oy = 0, tw = W, th = H;
                        if (pos == 5) { sw = span.W / (double)Q; sh = span.H / (double)Q; ox = (span.Left - m.Rc.Left) / (double)Q; oy = (span.Top - m.Rc.Top) / (double)Q; }
                        if (pos == 0 || pos == 1) { tw = iw / Q; th = ih / Q; }
                        else if (pos == 2) { tw = W; th = H; }
                        else { double s = pos == 3 ? Math.Min(sw / iw, sh / ih) : Math.Max(sw / iw, sh / ih); tw = iw * s; th = ih * s; }
                        if (pos == 1) for (double y = 0; y < H; y += th) for (double x = 0; x < W; x += tw) dc.DrawImage(im, new Rect(x, y, tw, th));
                        else dc.DrawImage(im, new Rect(ox + (sw - tw) / 2, oy + (sh - th) / 2, tw, th));
                    }
                }
            }
            var rt = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32); rt.Render(v);
            rt.Freeze(); return rt;
        }
        public static Backdrop Screen(Mon m)
        {
            try
            {
                int W = m.Rc.W / Q, H = m.Rc.H / Q; IntPtr s = N.GetDC(IntPtr.Zero), d = N.CreateCompatibleDC(s), b = N.CreateCompatibleBitmap(s, W, H), o = N.SelectObject(d, b);
                N.SetStretchBltMode(d, 4); N.StretchBlt(d, 0, 0, W, H, s, m.Rc.Left, m.Rc.Top, m.Rc.W, m.Rc.H, 0x00CC0020); N.SelectObject(d, o);
                var src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(b, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                N.DeleteObject(b); N.DeleteDC(d); N.ReleaseDC(IntPtr.Zero, s);
                return new Backdrop { Area = m.Rc, Img = Blur(src, Theme.Cur.BlurPx + 14) };
            }
            catch (Exception e) { Store.Log(e); return Wall(m); }
        }
        /// What is on screen in the strip a panel is about to cover, once nearly sharp and once frosted.
        public static Backdrop Pane(Mon m, int left, int width)
        {
            try
            {
                int l = Math.Max(m.Rc.Left, left - 40), r = Math.Min(m.Rc.Right, left + width + 40); var p = new Backdrop(); if (!App.Preview) { Grab(p, new RECT(l, m.Rc.Top, r, m.Rc.Bottom)); Frost(p, new byte[p.Near.Length]); return p; }
                var all = Draw(m, 2); int x = (l - m.Rc.Left) / 2; var src = new CroppedBitmap(all, new Int32Rect(x, 0, Math.Min((r - l) / 2, all.PixelWidth - x), all.PixelHeight)); var f = new FormatConvertedBitmap(src, PixelFormats.Bgr32, null, 0);
                p.Area = new RECT(l, m.Rc.Top, r, m.Rc.Bottom); p.W = f.PixelWidth; p.H = f.PixelHeight; p.Step = (r - l) / (double)p.W; p.Near = new byte[p.W * p.H * 4]; f.CopyPixels(p.Near, p.W * 4, 0); Frost(p, new byte[p.Near.Length]); return p;
            }
            catch (Exception e) { Store.Log(e); return Wall(m); }
        }
        /// Reads part of the screen at half size into b, reusing its memory when the size is unchanged.
        public static void Grab(Backdrop b, RECT a)
        {
            int W = Math.Max(2, a.W / 2), H = Math.Max(2, a.H / 2); if (b.Near == null || b.W != W || b.H != H) { b.W = W; b.H = H; b.Near = new byte[W * H * 4]; b.Far = null; } b.Area = a; b.Step = a.W / (double)W;
            IntPtr s = N.GetDC(IntPtr.Zero), d = N.CreateCompatibleDC(s), p = N.CreateCompatibleBitmap(s, W, H), o = N.SelectObject(d, p);
            try { N.SetStretchBltMode(d, 4); N.StretchBlt(d, 0, 0, W, H, s, a.Left, a.Top, a.W, a.H, 0x00CC0020); N.SelectObject(d, o); var i = new BITMAPINFO { biSize = 40, biWidth = W, biHeight = -H, biPlanes = 1, biBitCount = 32 }; N.GetDIBits(d, p, 0, H, b.Near, ref i, 0); }
            finally { N.DeleteObject(p); N.DeleteDC(d); N.ReleaseDC(IntPtr.Zero, s); }
        }
        public static void Frost(Backdrop b, byte[] spare)
        {
            if (b.Far == null) b.Far = new byte[b.Near.Length]; Buffer.BlockCopy(b.Near, 0, b.Far, 0, b.Near.Length); Soften(b.Near, spare, b.W, b.H, 1); Soften(b.Far, spare, b.W, b.H, 4 + (int)(8 * Store.S.Glass));
        }
        static void Soften(byte[] a, byte[] t, int w, int h, int r) { for (int i = 0; i < 3; i++) { Box(a, t, w, h, r, 4, w * 4); Box(t, a, h, w, r, w * 4, 4); } }
        static BitmapSource Blur(BitmapSource src, double radius)
        {
            var f = new FormatConvertedBitmap(src, PixelFormats.Bgr32, null, 0); int w = f.PixelWidth, h = f.PixelHeight; var a = new byte[w * h * 4]; f.CopyPixels(a, w * 4, 0);
            var t = new byte[a.Length]; int r = Math.Max(1, (int)Math.Round(radius / Q / 1.7));
            for (int i = 0; i < 3; i++) { Box(a, t, w, h, r, 4, w * 4); Box(t, a, h, w, r, w * 4, 4); }
            for (int i = 0; i < a.Length; i += 4)
            {   // glass looks livelier with a little extra saturation
                double l = a[i] * .11 + a[i + 1] * .59 + a[i + 2] * .3;
                for (int c = 0; c < 3; c++) { double x = l + (a[i + c] - l) * 1.25; a[i + c] = (byte)(x < 0 ? 0 : x > 255 ? 255 : x); }
                a[i + 3] = 255;
            }
            var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, a, w * 4); b.Freeze(); return b;
        }
        static void Box(byte[] s, byte[] d, int n, int lines, int r, int step, int line)
        {
            int div = r * 2 + 1;
            for (int y = 0; y < lines; y++)
                for (int c = 0; c < 3; c++)
                {
                    int b = y * line + c, sum = 0;
                    for (int i = -r; i <= r; i++) sum += s[b + Math.Max(0, Math.Min(n - 1, i)) * step];
                    for (int x = 0; x < n; x++) { d[b + x * step] = (byte)(sum / div); sum += s[b + Math.Min(n - 1, x + r + 1) * step] - s[b + Math.Max(0, x - r) * step]; }
                }
        }
    }

    /// The light inside a piece of glass: it starts under the pointer when pressed, spreads, and reaches glass close by.
    public class Glow : FrameworkElement
    {
        static readonly DependencyProperty PowerProperty = DependencyProperty.Register("Power", typeof(double), typeof(Glow), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        readonly Theme t; readonly double radius; Point at; double goal; public Glow(Theme th, double r) { t = th; radius = r; IsHitTestVisible = false; }
        void To(double v, int ms) { if (Math.Abs(v - goal) < .01) return; goal = v; U.Anim(this, PowerProperty, v, ms); }
        /// Lets every glow in the list answer to the pointer over a window.
        public static void Follow(Window w, List<Glow> all)
        {
            bool down = false; Action<MouseEventArgs> move = delegate(MouseEventArgs e) { foreach (var g in all) if (g.IsVisible) g.Near(e.GetPosition(g), down); };
            w.PreviewMouseMove += delegate(object s, MouseEventArgs e) { down = down && e.LeftButton == MouseButtonState.Pressed; move(e); }; w.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { down = true; move(e); };
            w.PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { down = false; move(e); }; w.MouseLeave += delegate { down = false; foreach (var g in all) g.To(0, 320); };
        }
        void Near(Point p, bool down)
        {
            double w = ActualWidth, h = ActualHeight, dx = Math.Max(0, Math.Max(-p.X, p.X - w)), dy = Math.Max(0, Math.Max(-p.Y, p.Y - h)), far = Math.Sqrt(dx * dx + dy * dy), reach = down ? 90 : 30, v = far > reach ? 0 : (1 - far / reach) * (down ? 1 : Math.Min(w, h) > 200 ? 0 : .42);
            at = p; To(Math.Round(v, 1), down ? 110 : 280); if (goal > 0) InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc)
        {
            double k = (double)GetValue(PowerProperty), w = ActualWidth, h = ActualHeight; if (k < .01 || w < 2) return; double q = Math.Min(radius, h / 2), size = 70 + 90 * k;
            var b = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = at, GradientOrigin = at, RadiusX = size, RadiusY = size }; double top = (t.Dark ? .26 : .5) * k; b.GradientStops.Add(new GradientStop(C.A(Colors.White, top), 0)); b.GradientStops.Add(new GradientStop(C.A(Colors.White, top * .4), .45)); b.GradientStops.Add(new GradientStop(C.A(Colors.White, 0), 1));
            dc.DrawRoundedRectangle(b, null, new Rect(0, 0, w, h), q, q); b = b.Clone(); b.GradientStops[0].Color = C.A(Colors.White, .75 * k); b.GradientStops[1].Color = C.A(Colors.White, .3 * k); dc.DrawRoundedRectangle(null, new Pen(b, 1), new Rect(.5, .5, w - 1, h - 1), q - .5, q - .5);
        }
    }

    public class GlassPanel : FrameworkElement
    {
        /// Pictures: it carries icons and no text, so it can stay clearer.
        public Theme T; public double Radius; public Backdrop Back; public double Shadow = 10; public bool Flat, TopEdge, Sunken, Panel, Lit, Own, Pictures; Rect last; public TranslateTransform Slide; // the panel's opening movement, left out when working out where the glass will rest
        public GlassPanel(Theme t, Backdrop b) { T = t; Back = b; Radius = t.Radius; LayoutUpdated += delegate { if (Back != null && ActualWidth > 0 && PresentationSource.FromVisual(this) != null) { var r = Px(); if (Math.Abs(r.X - last.X) > 1 || Math.Abs(r.Y - last.Y) > 1) { last = r; InvalidateVisual(); } } }; }
        Rect Px() { try { var a = PointToScreen(new Point(0, 0)); var b = PointToScreen(new Point(ActualWidth, ActualHeight)); if (App.Preview) { a.Y -= App.Away; b.Y -= App.Away; } if (Slide != null) { var v = Zoom() * new Vector(Slide.X, Slide.Y); a -= v; b -= v; } return new Rect(a, b); } catch { return last; } }
        // live glass: pictures made by Live while the panel is open
        BitmapSource ready; Rect readyAt; public readonly Liquid.Feel Feel = new Liquid.Feel(); public Liquid.Lens Lens; public Rect At { get { return last; } }
        /// Leaves the glass fully formed, whatever it was in the middle of.
        public void Settle() { Feel.Finish(); ready = null; InvalidateVisual(); }
        public void Take(BitmapSource pic, Rect at, Backdrop b) { ready = pic; readyAt = at; Back = b; InvalidateVisual(); }
        double Zoom() { var s = PresentationSource.FromVisual(this); return s == null ? 1 : s.CompositionTarget.TransformToDevice.M11; }
        Brush Behind(Rect r, double dy)
        {
            if (Back == null || Back.Img == null || r.Width < 1) return null; var A = Back.Area;
            return new ImageBrush(Back.Img) { Stretch = Stretch.Fill, TileMode = TileMode.None, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox, Viewbox = new Rect((r.X - A.Left) / A.W, (r.Y + dy - A.Top) / A.H, r.Width / A.W, r.Height / A.H) };
        }
        // A long piece on a still background, like the Dock: away from its ends the glass at a given place on the screen looks the same however long
        // the piece is. That middle is made once for the whole width of the screen, and only the ends are made again while the piece grows.
        BitmapSource middle, headPic, tailPic; string middleOf = ""; Backdrop middleOn; double middleFor, middleY, headAt = double.NaN, tailAt = double.NaN; int end; Liquid.Lens endLens;
        bool Long(double w, double h)
        {
            if (!Own || Flat || Lit || ready != null || Feel.Form < 1) return false; double k = Exact(); int tall = (int)Math.Round(last.Height), e = Math.Max(tall, (int)Math.Ceiling(Math.Max(Radius, 27) * k * 2)) + 4; if (tall < 4 || last.Width < e * 2) return false;
            string key = tall + "," + e + "," + k + "," + Radius + "," + T.Id + "," + Store.S.Glass + "," + Access.Solid + Access.Stark;
            if (middle == null || middleOn != Back || middleOf != key || Math.Abs(last.Y - middleY) > 2 || Math.Abs(last.Width / middleFor - 1) > .4)
            {
                Liquid.Lens l = null, whole = null; Liquid.Make(Back, last, k, Radius, T, false, Feel, ref whole, false, false, Pictures); // how strong the tint must be here
                middle = Liquid.Make(Back, new Rect(Back.Area.Left - e, last.Y, Back.Area.W + e * 2, last.Height), k, Radius, T, false, Feel, ref l, false, false, Pictures, true); middleOn = Back; middleOf = key; middleFor = last.Width; middleY = last.Y; end = e; headAt = tailAt = double.NaN;
            }
            if (headAt != last.X) { headPic = End(last.X, k); headAt = last.X; } if (tailAt != last.Right) { tailPic = End(last.Right - end, k); tailAt = last.Right; } return middle != null && headPic != null && tailPic != null;
        }
        /// Pixels per unit here. Measured positions are whole pixels, too coarse to work it out from.
        double Exact() { var v = PresentationSource.FromVisual(this); return v == null ? 1 : Math.Round(TransformToAncestor(v.RootVisual).TransformBounds(new Rect(0, 0, 1000, 1)).Width / 1000 * Zoom(), 4); }
        BitmapSource End(double x, double k) { return Liquid.Make(Back, new Rect(x, middleY, end, last.Height), k, Radius, T, false, Feel, ref endLens, false, true, Pictures, true); }
        void DrawLong(DrawingContext dc, double w, double h)
        {   // the parts overlap by two pixels where they are the same, so no seam shows
            double k = Exact(), e = end / k, half = e / 2, lap = 1 / k; dc.PushClip(new RectangleGeometry(new Rect(half - lap, 0, w - e + lap * 2, h))); dc.DrawImage(middle, new Rect((Back.Area.Left - end - last.X) / k, 0, middle.PixelWidth / k, h)); dc.Pop();
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, half + lap, h))); dc.DrawImage(headPic, new Rect(0, 0, e, h)); dc.Pop(); dc.PushClip(new RectangleGeometry(new Rect(w - half - lap, 0, half + lap, h))); dc.DrawImage(tailPic, new Rect(w - e, 0, e, h)); dc.Pop();
        }
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 2 || h < 2) return; var r = new Rect(0, 0, w, h); double q = Math.Min(Radius, h / 2);
            if (T.Retro)
            {
                dc.DrawRectangle(C.B(T.Tint), null, r); Bevel(dc, r, Sunken); return;
            }
            last = Px(); BitmapSource pane = null; double deep = 1; var dusk = Colors.Black; bool liquid = Back != null && Back.Near != null;
            if (liquid && Long(w, h)) { deep = Feel.Shade * Feel.Form; dusk = C.Mix(Colors.Black, Feel.Mood, .22); }
            else if (liquid) { pane = ready != null && readyAt == last ? ready : Liquid.Make(Back, last, last.Width / w, Radius, T, Lit, Feel, ref Lens, false, Own, Pictures); if (pane == null) return; deep = Feel.Shade * Feel.Form; dusk = C.Mix(Colors.Black, Feel.Mood, .22); }
            if (Shadow > 0 && !Flat)
                for (int i = 1; i <= 7; i++) { double e = Shadow * i / 7; dc.DrawRoundedRectangle(C.B(C.A(dusk, deep * (T.Dark ? .055 : liquid ? .034 : .026) * (1.15 - i / 7.0))), null, new Rect(-e, -e * .55, w + e * 2, h + e * 1.7), q + e, q + e); }
            if (T.Neon) for (int i = 4; i > 0; i--) dc.DrawRoundedRectangle(null, new Pen(C.B(C.A(T.Accent, .09)), i * 3.2), r, q, q);
            if (liquid)
            {
                if (!T.Dark) dc.DrawRoundedRectangle(null, new Pen(C.B(C.A(Colors.Black, .10 * Feel.Form)), 1), new Rect(-.5, -.5, w + 1, h + 1), q + .5, q + .5); if (pane != null) dc.DrawImage(pane, r); else DrawLong(dc, w, h);
                if (Access.Stark) dc.DrawRoundedRectangle(null, new Pen(C.B(T.Dark ? Colors.White : Colors.Black), 1.5), new Rect(.75, .75, w - 1.5, h - 1.5), Math.Max(0, q - .75), Math.Max(0, q - .75)); return;
            }
            if (T.Blur)
            {
                var b = Behind(last, 0);
                dc.DrawRoundedRectangle(b ?? C.B(C.Mix(T.Tint, T.Accent, .12)), null, r, q, q);
                dc.DrawRoundedRectangle(C.B(C.A(T.Tint, Panel ? T.Alpha + (1 - T.Alpha) * (T.Dark ? .38 : .55) : T.Alpha)), null, r, q, q);
            }
            else dc.DrawRoundedRectangle(C.B(T.Tint), null, r, q, q);
            var hair = new Rect(.5, .5, w - 1, h - 1); double hq = Math.Max(0, q - .5);
            if (T.Sheen)
            {
                double k = 1 - Store.S.Glass * .55, m = T.Dark ? 1 : 2.2;
                var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                double band = Math.Min(.5, 26 / h);
                g.GradientStops.Add(new GradientStop(C.A(Colors.White, .13 * k * m), 0)); g.GradientStops.Add(new GradientStop(C.A(Colors.White, .02 * m), band)); g.GradientStops.Add(new GradientStop(C.A(Colors.White, 0), .8)); g.GradientStops.Add(new GradientStop(C.A(Colors.White, .05 * k * m), 1));
                dc.DrawRoundedRectangle(g, null, r, q, q);
                // the rim bends what is behind it: draw the backdrop again, displaced, in a thin band
                var lens = T.Blur ? Behind(last, -26) : null;
                if (lens != null && !TopEdge) { lens.Opacity = .5 * k; dc.DrawRoundedRectangle(null, new Pen(lens, 2.4), new Rect(1.4, 1.4, w - 2.8, h - 2.8), Math.Max(0, q - 1.4), Math.Max(0, q - 1.4)); }
                var e = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) }; double s = T.Edge * (T.Dark ? 2.1 : 1.6);
                e.GradientStops.Add(new GradientStop(C.A(Colors.White, s * 1.3), 0)); e.GradientStops.Add(new GradientStop(C.A(Colors.White, s * .4), .45)); e.GradientStops.Add(new GradientStop(C.A(Colors.White, s), 1));
                if (!TopEdge) { if (!T.Dark) dc.DrawRoundedRectangle(null, new Pen(C.B(C.A(Colors.Black, .10)), 1), new Rect(-.5, -.5, w + 1, h + 1), q + .5, q + .5); dc.DrawRoundedRectangle(null, new Pen(e, 1), hair, hq, hq); }
            }
            else if (T.Neon) dc.DrawRoundedRectangle(null, new Pen(new LinearGradientBrush(T.Accent, T.Accent2, 0), 1.5), hair, hq, hq);
            else if (Flat) dc.DrawRectangle(C.B(C.A(T.Mono ? T.Accent : T.Dark ? Colors.White : Colors.Black, T.Edge)), null, new Rect(0, 0, w, 1));
            else dc.DrawRoundedRectangle(null, new Pen(C.B(C.A(T.Mono ? T.Accent : T.Dark ? Colors.White : Colors.Black, T.Edge)), 1), hair, hq, hq);
        }
        public static void Bevel(DrawingContext dc, Rect r, bool sunken)
        {
            Brush lt = Brushes.White, dk = C.B(C.Hex("#808080")), bk = Brushes.Black; if (sunken) { var x = lt; lt = dk; dk = x; bk = x; }
            dc.DrawRectangle(lt, null, new Rect(r.X, r.Y, r.Width, 1)); dc.DrawRectangle(lt, null, new Rect(r.X, r.Y, 1, r.Height));
            if (!sunken) { dc.DrawRectangle(dk, null, new Rect(r.X + 1, r.Bottom - 2, r.Width - 2, 1)); dc.DrawRectangle(dk, null, new Rect(r.Right - 2, r.Y + 1, 1, r.Height - 2)); }
            dc.DrawRectangle(bk, null, new Rect(r.X, r.Bottom - 1, r.Width, 1)); dc.DrawRectangle(bk, null, new Rect(r.Right - 1, r.Y, 1, r.Height));
        }
    }
}
