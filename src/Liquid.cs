using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moonbar
{
    /// Draws one piece of Liquid Glass: the picture behind it, bent near the edge as thick curved glass would,
    /// frosted in the middle, tinted just enough to read on, and lit along the rim from the top left.
    public static class Liquid
    {
        /// What depends only on a piece's size and shape: where each pixel looks, and how much light it catches.
        public class Lens
        {
            public readonly int W, H; readonly double q, z; readonly bool dark, lit; public readonly byte[] Cover; public readonly float[] Mix, X, Y, White; public byte[] Out;
            public Lens(int w, int h, double scale, double radius, double step, bool dark_, bool lit_)
            {
                W = w; H = h; dark = dark_; lit = lit_; q = Math.Min(radius * scale, Math.Min(w, h) / 2.0); z = Math.Max(4, Math.Min(q, 18 * scale)); int n = w * h; Cover = new byte[n]; Mix = new float[n]; X = new float[n]; Y = new float[n]; White = new float[n]; Out = new byte[n * 4];
                double hx = w / 2.0, hy = h / 2.0, rim = Math.Max(1, scale), bend = z * 1.25;
                for (int y = 0, p = 0; y < h; y++)
                    for (int x = 0; x < w; x++, p++)
                    {
                        double px = x + .5 - hx, py = y + .5 - hy, sx = px < 0 ? -1 : 1, sy = py < 0 ? -1 : 1, dx = px * sx - (hx - q), dy = py * sy - (hy - q), d, nx, ny;
                        if (dx > 0 && dy > 0) { double l = Math.Sqrt(dx * dx + dy * dy); d = l - q; nx = dx / l * sx; ny = dy / l * sy; } else if (dx > dy) { d = dx - q; nx = sx; ny = 0; } else { d = dy - q; nx = 0; ny = sy; }
                        if (d >= .5) continue; Cover[p] = (byte)(255 * Math.Min(1, .5 - d)); double deep = Math.Max(0, -d), u = Math.Min(1, deep / z), glow = .045 * (1 - y / (double)h);
                        double m = bend * (1 - u) * (1 - u) / step; X[p] = (float)(-nx * m); Y[p] = (float)(-ny * m); Mix[p] = (float)(u * u * (3 - 2 * u)); glow += .09 * (1 - u) * (1 - u);
                        double edge = Math.Max(0, 1 - Math.Abs(deep - .8 * rim) / (1.15 * rim)), face = -(nx * .55 + ny * .835); White[p] = (float)Math.Min(1, glow + edge * (.14 + (face > 0 ? .72 : .42) * face * face) * (dark ? 1 : 1.25));
                    }
            }
            public bool Fits(int w, int h, bool d, bool l, double scale, double radius) { return w == W && h == H && d == dark && l == lit && Math.Abs(Math.Min(radius * scale, Math.Min(w, h) / 2.0) - q) < .01; }
        }
        /// The strength of a piece's tint. It eases towards what the background asks for, so moving pictures don't make the glass flicker.
        public class Feel { public double A = -1, Lift; public bool Settled = true; }

        public static BitmapSource Make(Backdrop b, Rect at, double scale, double radius, Theme t, bool lit, Feel feel, ref Lens lens, bool ease)
        {
            int w = (int)Math.Round(at.Width), h = (int)Math.Round(at.Height); if (w < 4 || h < 4) return null; double step = b.Step, ox = (at.X - b.Area.Left) / step, oy = (at.Y - b.Area.Top) / step;
            var L = lens; if (L == null || !L.Fits(w, h, t.Dark, lit, scale, radius)) lens = L = new Lens(w, h, scale, radius, step, t.Dark, lit);
            double lift, a = Tint(b, ox, oy, w / step, h / step, t, out lift); if (feel.A < 0 || !ease) { feel.A = a; feel.Lift = lift; feel.Settled = true; } else { feel.Settled = Math.Abs(a - feel.A) + Math.Abs(lift - feel.Lift) < .012; feel.A += (a - feel.A) * .22; feel.Lift += (lift - feel.Lift) * .22; }
            var tint = lit ? Colors.White : C.Mix(t.Tint, Colors.White, feel.Lift); float full = (float)(lit ? .88 : feel.A), tb = tint.B, tg = tint.G, tr = tint.R; byte[] o = ease ? L.Out : new byte[w * h * 4], far = b.Far, near = b.Near; int bw = b.W, bh = b.H; float inv = (float)(1 / step), fx = (float)ox, fy = (float)oy;
            System.Threading.Tasks.Parallel.For(0, h, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, delegate(int y)
            {
                int p = y * w; float by = fy + y * inv;
                for (int x = 0; x < w; x++, p++)
                {
                    int cv = L.Cover[p], q = p * 4; if (cv == 0) { o[q] = o[q + 1] = o[q + 2] = o[q + 3] = 0; continue; }
                    float bx = fx + x * inv, B, G, R, mix = L.Mix[p], k = full; Pick3(far, bw, bh, bx, by, out B, out G, out R);
                    if (mix < 1)
                    {
                        // light entering near the edge is bent towards the middle, blue a little more than red
                        float ex = L.X[p], ey = L.Y[p], nb = Pick1(near, bw, bh, bx + ex * 1.09f, by + ey * 1.09f, 0), ng = Pick1(near, bw, bh, bx + ex, by + ey, 1), nr = Pick1(near, bw, bh, bx + ex * .91f, by + ey * .91f, 2);
                        B = nb + (B - nb) * mix; G = ng + (G - ng) * mix; R = nr + (R - nr) * mix; if (!lit) k = full * (.8f + .2f * mix);
                    }
                    float l = B * .11f + G * .59f + R * .3f, wh = L.White[p]; B = l + (B - l) * 1.35f; G = l + (G - l) * 1.35f; R = l + (R - l) * 1.35f; B += (tb - B) * k; G += (tg - G) * k; R += (tr - R) * k; B += (255 - B) * wh; G += (255 - G) * wh; R += (255 - R) * wh;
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
        static double Tint(Backdrop b, double x, double y, double w, double h, Theme t, out double lift)
        {
            var l = new List<double>(); var c = new double[3]; for (int j = 0; j < 12; j++) for (int i = 0; i < 12; i++) { Pick(b.Far, b.W, b.H, x + w * (i + .5) / 12, y + h * (j + .5) / 12, c); l.Add(Light(c[2], c[1], c[0])); }
            l.Sort(); double worst = l[t.Dark ? 129 : 14], own = Light(t.Tint.R, t.Tint.G, t.Tint.B), goal = t.Dark ? .36 : .74, need = t.Dark ? (worst - goal) / Math.Max(.01, worst - own) : (goal - worst) / Math.Max(.01, own - worst);
            lift = t.Dark ? .24 * Math.Max(0, 1 - l[72] / .3) : 0; // over something dark, glass catches light and stands out from it
            return Math.Max(.12 + .56 * Store.S.Glass, Math.Min(.92, need));
        }
        static double Light(double r, double g, double b) { return (r * .2126 + g * .7152 + b * .0722) / 255; }
        static void Pick(byte[] p, int w, int h, double x, double y, double[] to)
        {
            x = Math.Max(0, Math.Min(w - 1.001, x)); y = Math.Max(0, Math.Min(h - 1.001, y)); int i = (int)x, j = (int)y; double u = x - i, v = y - j; int a = (j * w + i) * 4, b = a + w * 4;
            for (int c = 0; c < 3; c++) to[c] = (p[a + c] * (1 - u) + p[a + 4 + c] * u) * (1 - v) + (p[b + c] * (1 - u) + p[b + 4 + c] * u) * v;
        }
    }
}
