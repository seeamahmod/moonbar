// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Moonbar
{
    /// Shown once, the first time Moonbar runs.
    class Welcome : Window
    {
        const int W = 416, H = 330, Pad = 30;
        public Welcome()
        {
            var t = Theme.Cur; var m = Mon.All().First(z => z.Primary); double k = m.Dpi; int w = (int)((W + Pad * 2) * k), h = (int)((H + Pad * 2) * k), x = m.Rc.Left + (m.Rc.W - w) / 2, y = m.Rc.Top + (m.Rc.H - h) / 2;
            Title = "Welcome to Moonbar"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; WindowStartupLocation = WindowStartupLocation.Manual; FontFamily = t.Face; UseLayoutRounding = true; Left = x / k; Top = y / k; Width = w / k; Height = h / k; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            var say = U.Tx(t, "A Dock or a floating bar instead of the taskbar, and a theme that reaches the rest of Windows.", 13, false, true); say.TextWrapping = TextWrapping.Wrap; say.Margin = new Thickness(0, 7, 0, 20);
            Func<string, string, UIElement> line = (icon, text) => { var r = U.Row(new Ico(icon, 17, t.Accent), U.M(U.Tx(t, text, 13), 12)); r.Margin = new Thickness(0, 0, 0, 12); return r; };
            var logo = new Logo(t, 38) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 16) };
            var top = U.Col(logo, U.Tx(t, "This is Moonbar", 21, true), say, line("keyboard", "The Windows key opens Start and search"), line("shield", "No account and no tracking"), line("arrow-rotate-anticlockwise", "Quit at any time and your taskbar comes back"));
            var buttons = U.Row(Button(t, "Choose a theme", false, delegate { Close(); App.OpenSettings(); }), Button(t, "Get started", true, Close)); buttons.HorizontalAlignment = HorizontalAlignment.Right; buttons.VerticalAlignment = VerticalAlignment.Bottom;
            var glass = new GlassPanel(t, t.Liquid ? Backdrops.Pane(m, x, w) : t.Blur ? Backdrops.Wall(m) : null) { Radius = t.Radius < 8 ? t.Radius : 24, Shadow = 18, Panel = true }; var inner = new Grid { Margin = new Thickness(28, 26, 24, 22) }; inner.Children.Add(top); inner.Children.Add(buttons);
            var g = new Grid { Margin = new Thickness(Pad) }; g.Children.Add(glass); g.Children.Add(inner); var root = new Grid(); root.Children.Add(g); Content = root;
            SourceInitialized += delegate { N.SetWindowPos(new WindowInteropHelper(this).Handle, N.TOPMOST, x, y + (App.Preview ? App.Away : 0), w, h, N.NOACTIVATE); };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Close(); }; if (App.Preview) ShowActivated = false;
        }
        static Tap Button(Theme t, string text, bool main, Action a)
        {
            if (main) { var b = Panels.Solid(t, text, a); b.Margin = new Thickness(8, 0, 0, 0); return b; }
            var x = U.Tx(t, text, 13, true); return new Tap(t, x, a) { Bg = C.B(t.Hover), Padding = new Thickness(16, 8, 16, 8), Rad = new CornerRadius(Math.Min(10, t.Radius)) };
        }
    }
}
