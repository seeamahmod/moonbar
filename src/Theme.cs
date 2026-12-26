// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace Moonbar
{
    public enum BarLayout { Islands, Bar, Full, Mac }
    public enum Mark { Dot, Line, Glow, Block }

    static class C
    {
        public static Color Hex(string s) { return (Color)ColorConverter.ConvertFromString(s); }
        public static Color A(Color c, double a) { return Color.FromArgb((byte)(Math.Max(0, Math.Min(1, a)) * 255), c.R, c.G, c.B); }
        public static Color Mix(Color a, Color b, double t)
        {
            return Color.FromArgb((byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }
        public static double Lum(Color c) { return (0.2126 * F(c.R) + 0.7152 * F(c.G) + 0.0722 * F(c.B)); }
        static double F(byte b) { double v = b / 255.0; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        public static Color On(Color bg) { return Lum(bg) > 0.2 ? Color.FromRgb(16, 14, 22) : Colors.White; }
        public static SolidColorBrush B(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    }

    public class Theme
    {
        public string Id, Name, Blurb, Pair = "", Group = "";
        public BarLayout Layout; public bool Dark = true;
        public Color Tint, Text, BaseAccent, Accent2; public double TintAlpha = 0.6;
        public double Radius = 17, Height = 42, Icon = 24, Gap = 8, Margin = 8;
        public string Font = "Segoe UI Variable Text, Segoe UI";
        public Mark Mark = Mark.Dot;
        public bool Sheen, Blur = true, Neon, Retro, Mono, Magnify;
        public double Edge = 0.12;

        public Color Accent { get { if (OneInk) return Text; var a = Store.S.Accent; if (!string.IsNullOrEmpty(a)) try { return C.Hex(a); } catch { } return BaseAccent; } }
        public Color OnAccent { get { return C.On(Accent); } }
        /// Panels in these themes are made of Liquid Glass.
        public bool Liquid { get { return Sheen && Blur; } }
        /// The same theme written in nothing but white or black.
        bool OneInk;
        public Theme Inked(bool dark) { Theme n; if (!inked.TryGetValue(Id + dark, out n)) { n = (Theme)MemberwiseClone(); n.Dark = dark; n.Text = dark ? C.Hex("#F5F5F7") : C.Hex("#1D1D1F"); n.Accent2 = n.Text; n.OneInk = true; inked[Id + dark] = n; } return n; }
        static readonly Dictionary<string, Theme> inked = new Dictionary<string, Theme>();
        public Color OnDot { get { return Liquid && C.Lum(Accent) < .3 ? Colors.White : OnAccent; } }
        public Color Muted { get { return C.A(Text, Dark ? 0.62 : 0.66); } }
        public Color Soft { get { return C.A(Dark ? Colors.White : (Sheen ? Colors.White : Colors.Black), Dark ? 0.08 : (Sheen ? 0.42 : 0.05)); } }
        public Color Hover { get { return C.A(Dark ? Colors.White : Colors.Black, Dark ? 0.14 : 0.08); } }
        public Color Line { get { return C.A(Dark ? Colors.White : Colors.Black, Dark ? 0.12 : 0.12); } }
        public double Alpha
        {
            get
            {
                if (!Blur) return 1; if (Access.Solid || Access.Stark) return .96; double g = Store.S.Glass;
                return g < 0.5 ? TintAlpha * (0.35 + 0.65 * g * 2) : TintAlpha + (0.97 - TintAlpha) * (g - 0.5) * 2;
            }
        }
        public double BlurPx { get { return 8 + 40 * Store.S.Glass; } }
        public FontFamily Face { get { return new FontFamily(Font); } }

        const string Mac = "SF Pro Display, Inter Tight, Segoe UI Variable Text, Segoe UI";

        public static readonly List<Theme> All = new List<Theme> {
            new Theme { Id="glass-dark", Name="Glass Dark", Group="Glass", Pair="glass-light", Blurb="Smoked violet glass, one island per thing", Layout=BarLayout.Islands,
                Tint=C.Hex("#0E0A1C"), TintAlpha=.62, Text=C.Hex("#F4F1FF"), BaseAccent=C.Hex("#9B74F5"), Accent2=C.Hex("#F2B84B"), Sheen=true, Magnify=true },
            new Theme { Id="glass-light", Name="Glass Light", Group="Glass", Pair="glass-dark", Blurb="The same islands in frosted white", Layout=BarLayout.Islands, Dark=false,
                Tint=C.Hex("#FBF9FF"), TintAlpha=.74, Text=C.Hex("#1B1530"), BaseAccent=C.Hex("#7A4FE0"), Accent2=C.Hex("#E08A1E"), Sheen=true, Magnify=true },
            new Theme { Id="gate-day", Name="Golden Gate", Group="macOS", Pair="gate-night", Blurb="macOS 27 style: clear glass Dock and menu bar", Layout=BarLayout.Mac, Dark=false,
                Tint=C.Hex("#FFFFFF"), TintAlpha=.50, Text=C.Hex("#1D1D1F"), BaseAccent=C.Hex("#0A7AFF"), Accent2=C.Hex("#FF9F0A"), Radius=26, Height=82, Icon=48, Font=Mac, Sheen=true, Magnify=true, Edge=.4 },
            new Theme { Id="gate-night", Name="Golden Gate Night", Group="macOS", Pair="gate-day", Blurb="The Dock and menu bar after dark", Layout=BarLayout.Mac,
                Tint=C.Hex("#1C1C22"), TintAlpha=.42, Text=C.Hex("#F5F5F7"), BaseAccent=C.Hex("#0A84FF"), Accent2=C.Hex("#FFB340"), Radius=26, Height=82, Icon=48, Font=Mac, Sheen=true, Magnify=true, Edge=.2 },
            new Theme { Id="gate-sunset", Name="Golden Gate Sunset", Group="macOS", Pair="gate-day", Blurb="The Dock and menu bar in coral dusk", Layout=BarLayout.Mac,
                Tint=C.Hex("#3A1420"), TintAlpha=.40, Text=C.Hex("#FFF3EC"), BaseAccent=C.Hex("#FF6A4D"), Accent2=C.Hex("#FFC857"), Radius=26, Height=82, Icon=48, Font=Mac, Sheen=true, Magnify=true, Edge=.24 },
            new Theme { Id="obsidian", Name="Obsidian", Blurb="True black, one bar, nothing extra", Layout=BarLayout.Bar,
                Tint=C.Hex("#000000"), Text=C.Hex("#EDEDED"), BaseAccent=C.Hex("#E8E8E8"), Accent2=C.Hex("#8C8C8C"), Radius=12, Height=44, Blur=false, Mark=Mark.Line, Edge=.16 },
            new Theme { Id="paper", Name="Paper", Blurb="Warm white with ink-thin lines", Layout=BarLayout.Bar, Dark=false,
                Tint=C.Hex("#FBF8F1"), Text=C.Hex("#23201B"), BaseAccent=C.Hex("#C2452D"), Accent2=C.Hex("#2F6B5E"), Radius=6, Height=44, Blur=false, Mark=Mark.Line, Edge=.2, Font="Sitka Text, Georgia" },
            new Theme { Id="aurora", Name="Aurora", Blurb="Deep green glass with a mint glow", Layout=BarLayout.Islands,
                Tint=C.Hex("#041A1C"), TintAlpha=.55, Text=C.Hex("#E9FFF8"), BaseAccent=C.Hex("#3DE0A8"), Accent2=C.Hex("#6FA8FF"), Radius=21, Mark=Mark.Glow, Sheen=true, Magnify=true },
            new Theme { Id="sakura", Name="Sakura", Blurb="Blossom pink, soft and round", Layout=BarLayout.Bar, Dark=false,
                Tint=C.Hex("#FFF1F5"), TintAlpha=.78, Text=C.Hex("#4A1F33"), BaseAccent=C.Hex("#E2588A"), Accent2=C.Hex("#8E6BD8"), Radius=23, Height=46, Sheen=true, Magnify=true },
            new Theme { Id="synthwave", Name="Synthwave", Blurb="Midnight islands with neon outlines", Layout=BarLayout.Islands,
                Tint=C.Hex("#12052B"), TintAlpha=.78, Text=C.Hex("#FDF0FF"), BaseAccent=C.Hex("#FF4FD0"), Accent2=C.Hex("#25E0FF"), Radius=10, Neon=true, Mark=Mark.Glow },
            new Theme { Id="ember", Name="Ember", Blurb="Charcoal glass with a banked fire", Layout=BarLayout.Bar,
                Tint=C.Hex("#1A0F0B"), TintAlpha=.62, Text=C.Hex("#FFEFE6"), BaseAccent=C.Hex("#FF7A3D"), Accent2=C.Hex("#FFC36B"), Radius=16, Height=46, Mark=Mark.Line, Sheen=true, Magnify=true },
            new Theme { Id="phosphor", Name="Phosphor", Blurb="A green terminal, edge to edge", Layout=BarLayout.Full,
                Tint=C.Hex("#020A05"), Text=C.Hex("#7CFFA6"), BaseAccent=C.Hex("#39FF7A"), Accent2=C.Hex("#C8FF5A"), Radius=0, Height=38, Icon=20, Margin=0, Blur=false, Mono=true, Mark=Mark.Block, Font="Cascadia Mono, Consolas", Edge=.3 },
            new Theme { Id="fluent", Name="Fluent", Blurb="Close to Windows, but calmer glass", Layout=BarLayout.Full,
                Tint=C.Hex("#1B2430"), TintAlpha=.66, Text=C.Hex("#FFFFFF"), BaseAccent=C.Hex("#5CB8FF"), Accent2=C.Hex("#9BE0C8"), Radius=0, Height=48, Margin=0, Mark=Mark.Line, Edge=.14 },
            new Theme { Id="retro", Name="Ninety-Eight", Blurb="Grey bevels and a proper Start button", Layout=BarLayout.Full, Dark=false,
                Tint=C.Hex("#C3C3C3"), Text=C.Hex("#000000"), BaseAccent=C.Hex("#000080"), Accent2=C.Hex("#008080"), Radius=0, Height=34, Icon=18, Margin=0, Blur=false, Retro=true, Mark=Mark.Block, Font="Tahoma, Microsoft Sans Serif", Edge=0 },
        };
        public static Theme Get(string id) { return All.FirstOrDefault(t => t.Id == id) ?? All[0]; }
        public static Theme Cur { get { return Get(Store.S.Theme); } }
    }
}
