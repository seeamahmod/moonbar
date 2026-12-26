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

namespace Moonbar
{
    /// Picks an icon up after a few pixels of movement. The icon itself fades and a copy follows the pointer,
    /// so it can travel between the bar and a panel.
    static class Drag
    {
        public static bool On; static Window ghost; static IntPtr hwnd; static int half;

        public static void Enable(FrameworkElement e, ImageSource pic, double size, Action begin, Action<POINT> over, Action<POINT, bool> end)
        {
            var from = new POINT(); bool armed = false, mine = false; Action<bool> finish = delegate(bool ok)
            {
                mine = On = false; if (ghost != null) ghost.Hide(); e.Opacity = 1; ToolTipService.SetIsEnabled(e, true); if (e.IsMouseCaptured) e.ReleaseMouseCapture(); POINT p; N.GetCursorPos(out p); end(p, ok);
            };
            e.PreviewMouseLeftButtonDown += delegate { N.GetCursorPos(out from); armed = true; };
            e.PreviewMouseMove += delegate(object s, MouseEventArgs a)
            {
                POINT p; N.GetCursorPos(out p);
                if (!mine)
                {
                    if (!armed || a.LeftButton != MouseButtonState.Pressed) { armed = false; return; }
                    if (Math.Abs(p.X - from.X) + Math.Abs(p.Y - from.Y) < 8) return;
                    armed = false; if (!e.CaptureMouse()) return; mine = On = true; ToolTipService.SetIsEnabled(e, false); begin(); e.BeginAnimation(UIElement.OpacityProperty, null); e.Opacity = 0; Ghost(e, pic, size);
                }
                N.SetWindowPos(hwnd, N.TOPMOST, p.X - half, p.Y - half, 0, 0, N.NOSIZE | N.NOACTIVATE | N.SHOWWINDOW); over(p); a.Handled = true;
            };
            e.PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs a) { armed = false; if (!mine) return; a.Handled = true; finish(true); };
            e.LostMouseCapture += delegate { if (mine && !e.IsMouseCaptured) finish(false); };
        }
        static void Ghost(FrameworkElement e, ImageSource pic, double size)
        {
            if (ghost == null)
            {
                ghost = new Window { Title = "Moonbar drag", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, ShowActivated = false, Topmost = true, IsHitTestVisible = false, ResizeMode = ResizeMode.NoResize };
                ghost.SourceInitialized += delegate { hwnd = new WindowInteropHelper(ghost).Handle; N.SetWindowLong(hwnd, -20, N.GetWindowLong(hwnd, -20) | 0x08000000 | 0x80 | 0x20); };
            }
            var im = new Image { Source = pic }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); ghost.Content = im; double s = size * e.TransformToAncestor(Window.GetWindow(e)).TransformBounds(new Rect(0, 0, 1, 1)).Width * 1.15; ghost.Width = ghost.Height = s;
            var k = PresentationSource.FromVisual(e).CompositionTarget.TransformToDevice.M11; half = (int)(s * k / 2); POINT p; N.GetCursorPos(out p); ghost.Left = p.X / k - s / 2; ghost.Top = p.Y / k - s / 2; ghost.Show();
        }
        public static bool Over(FrameworkElement e, POINT p, double slack) { if (e == null || !e.IsVisible || PresentationSource.FromVisual(e) == null) return false; var a = e.PointToScreen(new Point(-slack, -slack)); var b = e.PointToScreen(new Point(e.ActualWidth + slack, e.ActualHeight + slack)); return p.X >= a.X && p.X <= b.X && p.Y >= a.Y && p.Y <= b.Y; }
    }

    /// Where each icon in a row sat when a drag began, and the gap that opens as the pointer passes them.
    class Slots
    {
        readonly List<FrameworkElement> all; readonly List<Point> at; readonly int from; readonly double w, h; readonly bool wraps; int last = -1;
        public Slots(IEnumerable<FrameworkElement> row, FrameworkElement moving, double width, bool wrap = false)
        {
            all = row.ToList(); from = all.IndexOf(moving); w = width; wraps = wrap; at = all.Select(e => e.PointToScreen(new Point(e.ActualWidth / 2, e.ActualHeight / 2))).ToList(); h = all.Count == 0 ? 0 : all[0].PointToScreen(new Point(0, all[0].ActualHeight)).Y - all[0].PointToScreen(new Point(0, 0)).Y;
        }
        /// The place among the other icons.
        public int Index(POINT p) { int n = 0; for (int i = 0; i < all.Count; i++) if (i != from && (wraps && Math.Abs(at[i].Y - p.Y) > h / 2 ? at[i].Y < p.Y : at[i].X < p.X)) n++; return n; }
        public void Open(int idx)
        {
            if (wraps || idx == last) return; last = idx; int k = 0;
            for (int i = 0; i < all.Count; i++) { if (i == from) continue; double to = idx < 0 ? 0 : from < 0 ? (k < idx ? -w / 2 : w / 2) : ((k < idx ? k : k + 1) - i) * w; k++; var t = all[i].RenderTransform as TranslateTransform; if (t == null || t.IsFrozen) all[i].RenderTransform = t = new TranslateTransform(); U.Anim(t, TranslateTransform.XProperty, to, 150); }
        }
        public void Reset() { foreach (var e in all) { var t = e.RenderTransform as TranslateTransform; if (t != null && !t.IsFrozen) { t.BeginAnimation(TranslateTransform.XProperty, null); t.X = 0; } } }
    }
}
