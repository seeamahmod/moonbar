// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moonbar
{
    /// What Windows' accessibility settings ask of the glass: Solid when transparency effects are off, Stark in a contrast theme.
    static class Access
    {
        public static bool Solid, Stark;
        public static string Read()
        {
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) Solid = k != null && Convert.ToInt32(k.GetValue("EnableTransparency", 1)) == 0; Stark = SystemParameters.HighContrast; } catch { }
            if (Try.Contains("solid")) Solid = true; if (Try.Contains("stark")) Stark = true; return Solid + "," + Stark;
        }
        public static string Try = ""; // only set for test pictures
    }

    /// Draws one piece of Liquid Glass: the picture behind it, bent near the edge as thick curved glass would,
    /// frosted in the middle, tinted just enough to read on, and lit along the rim from the top left.
    /// It follows Apple's description of the material: lensing defines the shape, bigger pieces are thicker, colour comes
    /// from what is behind and beside the glass, and shadow and tint answer to the content underneath.
    public static class Liquid
    {
        /// What depends only on a piece's size and shape: where each pixel looks, and how much light it catches.
        public class Lens
        {
            public int W, H; public double Big; double q, z; bool dark, lit; public byte[] Cover = new byte[0], Out; public float[] Mix, X, Y, SX, SY, White;
            /// Works out a new size in place, so a Dock that swells under the pointer does not ask for new memory every frame.
            public void Shape(int w, int h, double scale, double radius, double step, bool dark_, bool lit_)
            {
                W = w; H = h; dark = dark_; lit = lit_; q = Math.Min(radius * scale, Math.Min(w, h) / 2.0); int n = w * h;
                if (Cover.Length < n) { int room = n + n / 3; Cover = new byte[room]; Mix = new float[room]; X = new float[room]; Y = new float[room]; SX = new float[room]; SY = new float[room]; White = new float[room]; } else Array.Clear(Cover, 0, n);
                if (Out == null || Out.Length < n * 4) Out = new byte[(n + n / 3) * 4]; Big = Math.Max(0, Math.Min(1, (Math.Min(w, h) / scale - 70) / 230)); z = Math.Max(4, Math.Min(q, (15 + 11 * Big) * scale));
                double hx = w / 2.0, hy = h / 2.0, rim = Math.Max(1, scale), spill = (16 + 14 * Big) * scale / step; var bends = Bends(z * (1.05 + .35 * Big));
                for (int y = 0, p = 0; y < h; y++)
                    for (int x = 0; x < w; x++, p++)
                    {
                        double px = x + .5 - hx, py = y + .5 - hy, sx = px < 0 ? -1 : 1, sy = py < 0 ? -1 : 1, dx = px * sx - (hx - q), dy = py * sy - (hy - q), d, nx, ny;
                        if (dx > 0 && dy > 0) { double l = Math.Sqrt(dx * dx + dy * dy); d = l - q; nx = dx / l * sx; ny = dy / l * sy; } else if (dx > dy) { d = dx - q; nx = sx; ny = 0; } else { d = dy - q; nx = 0; ny = sy; }
                        if (d >= .5) continue; Cover[p] = (byte)(255 * Math.Min(1, .5 - d)); double deep = Math.Max(0, -d), u = Math.Min(1, deep / z), glow = .045 * (1 - y / (double)h);
                        double m = bends[(int)(u * 64)] / step; SX[p] = (float)(nx * spill); SY[p] = (float)(ny * spill); X[p] = (float)(-nx * m); Y[p] = (float)(-ny * m); Mix[p] = (float)(u * u * (3 - 2 * u)); glow += .09 * (1 - u) * (1 - u);
                        double edge = Math.Max(0, 1 - Math.Abs(deep - .8 * rim) / (1.15 * rim)), face = -(nx * .55 + ny * .835); White[p] = (float)Math.Min(1, glow + edge * (.14 + (face > 0 ? .72 : .42) * face * face) * (dark ? 1 : 1.25));
                    }
            }
            /// How far light is moved, from the rim (0) to where the glass turns flat (64): Snell's law through a rounded edge of glass.
            static double[] Bends(double thick)
            {
                var b = new double[65]; for (int i = 0; i < 64; i++)
                {
                    double v = 1 - (i + .5) / 65, lens = Math.Pow(1 - v * v * v * v, .25), slope = v * v * v / Math.Max(.05, lens * lens * lens), a = Math.Atan(slope), into = Math.Asin(Math.Sin(a) / 1.5);
                    b[i] = thick * (.35 + .65 * lens) * Math.Tan(a - into) * 1.5;
                }
                return b;
            }
            public bool Fits(int w, int h, bool d, bool l, double scale, double radius) { return w == W && h == H && d == dark && l == lit && Math.Abs(Math.Min(radius * scale, Math.Min(w, h) / 2.0) - q) < .01; }
        }
        /// The strength of a piece's tint. It eases towards what the background asks for, so moving pictures don't make the glass flicker.
        public class Feel
        {
            public double A = -1, Lift, Shade = 1, Form = 1; public Color Mood = Colors.Black; public bool Settled = true; System.Diagnostics.Stopwatch clock; bool going; double from;
            /// Glass does not fade in and out: it takes shape, bending light a little more each moment.
            public void Appear() { Form = 0; from = 0; going = false; clock = new System.Diagnostics.Stopwatch(); }
            public void Vanish() { from = Form; going = true; clock = System.Diagnostics.Stopwatch.StartNew(); }
            public void Finish() { Form = 1; clock = null; }
            public void Step() { var c = clock; if (c == null) return; if (!c.IsRunning) c.Start(); double t = c.Elapsed.TotalMilliseconds; if (going) { Form = from * Math.Max(0, 1 - t / 130); return; } t = Math.Min(1, t / 300); Form = 1 - (1 - t) * (1 - t) * (1 - t); if (t >= 1) clock = null; }
        }

        public static BitmapSource Make(Backdrop b, Rect at, double scale, double radius, Theme t, bool lit, Feel feel, ref Lens lens, bool ease, bool own = false, bool pictures = false, bool keep = false)
        {
            int w = (int)Math.Round(at.Width), h = (int)Math.Round(at.Height); if (w < 4 || h < 4) return null; double step = b.Step, ox = (at.X - b.Area.Left) / step, oy = (at.Y - b.Area.Top) / step;
            var L = lens; if (L == null || !L.Fits(w, h, t.Dark, lit, scale, radius)) { if (L == null || !own) L = new Lens(); L.Shape(w, h, scale, radius, step, t.Dark, lit); lens = L; }
            double lift = feel.Lift, shade = feel.Shade, a = feel.A; Color mood = feel.Mood; if (!keep) a = Tint(b, ox, oy, w / step, h / step, t, L.Big, pictures, out lift, out shade, out mood); if (ease) feel.Step();
            if (keep) { } else if (feel.A < 0 || !ease) { feel.A = a; feel.Lift = lift; feel.Shade = shade; feel.Mood = mood; feel.Settled = feel.Form >= 1; }
            else { feel.Settled = feel.Form >= 1 && Math.Abs(a - feel.A) + Math.Abs(lift - feel.Lift) + Math.Abs(shade - feel.Shade) * .2 < .012; feel.A += (a - feel.A) * .22; feel.Lift += (lift - feel.Lift) * .22; feel.Shade += (shade - feel.Shade) * .22; feel.Mood = C.Mix(feel.Mood, mood, .22); }
            bool stark = Access.Stark; var tint = lit ? Colors.White : stark ? (t.Dark ? Colors.Black : Colors.White) : C.Mix(t.Tint, Colors.White, feel.Lift); float form = (float)feel.Form, full = (float)(lit ? .88 : feel.A) * form, clear = (float)(1 - .16 * (1 - L.Big)) * form, tb = tint.B, tg = tint.G, tr = tint.R, rich = 1 + .35f * form; if (stark || Access.Solid) clear = form; byte[] o = ease || own ? L.Out : new byte[w * h * 4], far = b.Far, near = b.Near; int bw = b.W, bh = b.H; float inv = (float)(1 / step), fx = (float)ox, fy = (float)oy;
            System.Threading.Tasks.Parallel.For(0, h, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, delegate(int y)
            {
                int p = y * w; float by = fy + y * inv;
                for (int x = 0; x < w; x++, p++)
                {
                    int cv = L.Cover[p], q = p * 4; if (cv == 0) { o[q] = o[q + 1] = o[q + 2] = o[q + 3] = 0; continue; }
                    float bx = fx + x * inv, B, G, R, rim = L.Mix[p], mix = rim * clear, k = full; Pick3(far, bw, bh, bx, by, out B, out G, out R);
                    if (mix < 1)
                    {
                        // light entering near the edge is bent towards the middle, blue a little more than red
                        float ex = L.X[p] * form, ey = L.Y[p] * form, nb = Pick1(near, bw, bh, bx + ex * 1.09f, by + ey * 1.09f, 0), ng = Pick1(near, bw, bh, bx + ex, by + ey, 1), nr = Pick1(near, bw, bh, bx + ex * .91f, by + ey * .91f, 2);
                        B = nb + (B - nb) * mix; G = ng + (G - ng) * mix; R = nr + (R - nr) * mix; if (!lit) k = full * (.8f + .2f * rim);
                        // colour from beside the glass spills onto its edge
                        if (rim < 1) { float sb, sg, sr, on = .34f * (1 - rim) * form; Pick3(far, bw, bh, bx + L.SX[p], by + L.SY[p], out sb, out sg, out sr); B += (sb - B) * on; G += (sg - G) * on; R += (sr - R) * on; }
                    }
                    float l = B * .11f + G * .59f + R * .3f, wh = L.White[p] * form; B = l + (B - l) * rich; G = l + (G - l) * rich; R = l + (R - l) * rich; B += (tb - B) * k; G += (tg - G) * k; R += (tr - R) * k; B += (255 - B) * wh; G += (255 - G) * wh; R += (255 - R) * wh;
                    o[q] = Fit(B, cv); o[q + 1] = Fit(G, cv); o[q + 2] = Fit(R, cv); o[q + 3] = (byte)cv;
                }
            });
            var r = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, o, w * 4); r.Freeze(); return r;
        }
        static byte Fit(float v, int cover) { return (byte)((v < 0 ? 0 : v > 255 ? 255 : (int)v) * cover / 255); }
        static float Pick1(byte[] p, int w, int h, float x, float y, int c)
        {
            if (x < 0) x = 0; else if (x > w - 1.01f) x = w - 1.01f; if (y < 0) y = 0; else if (y > h - 1.01f) y = h - 1.01f; int i = (int)x, j = (int)y; float u = x - i, v = y - j; int a = (j * w + i) * 4 + c, b = a + w * 4; return (p[a] * (1 - u) + p[a + 4] * u) * (1 - v) + (p[b] * (1 - u) + p[b + 4] * u) * v;
        }
        static void Pick3(byte[] p, int w, int h, float x, float y, out float B, out float G, out float R)
        {
            if (x < 0) x = 0; else if (x > w - 1.01f) x = w - 1.01f; if (y < 0) y = 0; else if (y > h - 1.01f) y = h - 1.01f; int i = (int)x, j = (int)y; float u = x - i, v = y - j, c0 = (1 - u) * (1 - v), c1 = u * (1 - v), c2 = (1 - u) * v, c3 = u * v; int a = (j * w + i) * 4, b = a + w * 4;
            B = p[a] * c0 + p[a + 4] * c1 + p[b] * c2 + p[b + 4] * c3; G = p[a + 1] * c0 + p[a + 5] * c1 + p[b + 1] * c2 + p[b + 5] * c3; R = p[a + 2] * c0 + p[a + 6] * c1 + p[b + 2] * c2 + p[b + 6] * c3;
        }
        /// How strong the tint must be: the Glass setting decides, but never so clear that text is lost over a bright (or, in light themes, dark) page.
        /// Bigger pieces are a little less clear. The shadow deepens over busy content such as text and pales over a plain bright page.
        static double Tint(Backdrop b, double x, double y, double w, double h, Theme t, double big, bool pictures, out double lift, out double shade, out Color mood)
        {
            var l = new List<double>(); var c = new double[3]; double busy = 0, mr = 0, mg = 0, mb = 0; for (int j = 0; j < 12; j++) for (int i = 0; i < 12; i++) { double px = x + w * (i + .5) / 12, py = y + h * (j + .5) / 12; Pick(b.Near, b.W, b.H, px, py, c); double near = Light(c[2], c[1], c[0]); Pick(b.Far, b.W, b.H, px, py, c); double v = Light(c[2], c[1], c[0]); l.Add(v); busy += Math.Abs(near - v) / 144; mb += c[0] / 144; mg += c[1] / 144; mr += c[2] / 144; }
            l.Sort(); mood = Color.FromRgb((byte)mr, (byte)mg, (byte)mb); shade = Math.Min(1.7, .8 + busy * 11) * (1 - .45 * Math.Max(0, Math.Min(1, (l[72] - .8) / .15)) * Math.Max(0, 1 - busy * 25)); double worst = l[t.Dark ? 129 : 14], own = Light(t.Tint.R, t.Tint.G, t.Tint.B), goal = t.Dark ? (pictures ? .5 : .36) : pictures ? .5 : .74, need = t.Dark ? (worst - goal) / Math.Max(.01, worst - own) : (goal - worst) / Math.Max(.01, own - worst);
            lift = t.Dark ? .24 * Math.Max(0, 1 - l[72] / .3) : 0; // over something dark, glass catches light and stands out from it
            if (Access.Stark) return .94; double least = (.12 + .56 * Store.S.Glass) * (.86 + .28 * big); return Math.Max(Access.Solid ? .86 : least, Math.Min(.92, need));
        }
        public static double Light(double r, double g, double b) { return (r * .2126 + g * .7152 + b * .0722) / 255; }
        static void Pick(byte[] p, int w, int h, double x, double y, double[] to)
        {
            x = Math.Max(0, Math.Min(w - 1.001, x)); y = Math.Max(0, Math.Min(h - 1.001, y)); int i = (int)x, j = (int)y; double u = x - i, v = y - j; int a = (j * w + i) * 4, b = a + w * 4;
            for (int c = 0; c < 3; c++) to[c] = (p[a + c] * (1 - u) + p[a + 4 + c] * u) * (1 - v) + (p[b + c] * (1 - u) + p[b + 4 + c] * u) * v;
        }
    }
}
