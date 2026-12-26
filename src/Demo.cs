// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moonbar
{
    /// "Moonbar.exe --demo <folder> <dark wallpaper> <light wallpaper>" draws the pictures in the README, off screen.
    /// Everything shown is a sample: no names, windows, music, tray icons or wallpaper from this PC.
    static class Demo
    {
        public static bool On; public static string Wall = "";
        public static readonly DateTime Now = DateTime.Today.AddHours(10).AddMinutes(24);
        static readonly string[] apps = { "File Explorer", "Google Chrome", "Visual Studio Code", "Figma", "Discord", "WhatsApp", "VLC media player" }, open = { "File Explorer", "Google Chrome", "Visual Studio Code", "WhatsApp" };
        static readonly string[] listed = { "Calculator", "Calendar", "Camera", "Clock", "Discord", "Figma", "File Explorer", "Google Chrome", "Microsoft Edge", "Microsoft Store", "Notepad", "Paint", "Photos", "Settings", "Snipping Tool", "Terminal", "Visual Studio Code", "VLC media player", "Weather", "WhatsApp" };

        public class Scene { public string Name, Theme, Panel; public bool Light, Desktop; public int Hover = -1; }
        public static List<Scene> Scenes()
        {
            var l = new List<Scene>
            {
                new Scene { Name = "desktop", Theme = "glass-dark", Panel = "weather", Desktop = true }, new Scene { Name = "gate-quick-settings", Theme = "gate-night", Panel = "control" }, new Scene { Name = "gate-side-panel", Theme = "gate-night", Panel = "panel" },
                new Scene { Name = "gate-dock", Theme = "gate-night", Hover = 3 }, new Scene { Name = "gate-day", Theme = "gate-day", Panel = "control", Light = true }, new Scene { Name = "glass-light-hub", Theme = "glass-light", Panel = "hub", Light = true }, new Scene { Name = "glass-start", Theme = "glass-dark", Panel = "start" }
            };
            foreach (var t in Theme.All) l.Add(new Scene { Name = "theme-" + t.Id, Theme = t.Id, Light = !t.Dark });
            return l;
        }
        public static Scene Current;
        /// The opening picture has a shorter bar: weather and clock, music, apps, network.
        public static void Arrange(Scene s)
        {
            var d = new Settings(); Store.S.Order = s.Desktop ? new List<string> { "weather", "status", "clock", "media", "apps", "net", "disk", "memory", "cpu", "tray", "panel" } : d.Order; Store.S.Hidden = s.Desktop ? new List<string> { "disk", "memory", "cpu", "tray", "panel" } : d.Hidden;
        }
        /// Sample desktop icons down the left side.
        public static void Icons(DrawingContext dc)
        {
            var folder = Moonbar.Icons.Load(Environment.GetFolderPath(Environment.SpecialFolder.Windows), 96); var note = Path.Combine(Path.GetTempPath(), "moonbar-sample.txt"); File.WriteAllText(note, ""); var text = Moonbar.Icons.Load(note, 96); File.Delete(note); var bin = Moonbar.Icons.Load("shell:RecycleBinFolder", 96);
            string[] names = { "Recycle Bin", "Projects", "Client work", "Photography", "Fonts", "Travel 2027", "ideas.txt", "Invoices", "reading list.txt" };
            for (int i = 0; i < names.Length; i++)
            {
                dc.DrawImage(i == 0 ? bin : names[i].EndsWith(".txt") ? text : folder, new Rect(28, 14 + i * 86, 44, 44));
                foreach (var shade in new[] { true, false }) { var f = new FormattedText(names[i], System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, shade ? C.B(C.A(Colors.Black, .7)) : Brushes.White, 1) { TextAlignment = TextAlignment.Center, MaxTextWidth = 96 }; dc.DrawText(f, new Point(2 + (shade ? 1 : 0), 62 + i * 86 + (shade ? 1 : 0))); }
            }
        }
        public static void Fill()
        {
            Store.S = new Settings { Place = "Lisbon", Lat = 38.72, Lon = -9.14, Hour24 = false, PinnedOnly = true };
            Store.S.Todos.Add(new Todo { Text = "Send the invoice", Done = true }); Store.S.Todos.Add(new Todo { Text = "Water the plants" }); Store.S.Todos.Add(new Todo { Text = "Book train tickets" });
            Weather.Temp = 19; Weather.Feels = 18; Weather.Wind = 11; Weather.Humidity = 62; Weather.Code = 2; Weather.Day = true; Weather.Ready = true;
            double[] h = { 19, 21, 22, 21, 18, 16, 15 }; int[] hc = { 2, 1, 0, 1, 0, 2, 3 };
            for (int i = 0; i < 7; i++) { var t = DateTime.Today.AddHours(10 + i * 2); Weather.Hours.Add(new Hour { T = t, Temp = h[i], Code = hc[i], Day = t.Hour >= 7 && t.Hour < 18 && t.Date == DateTime.Today }); }
            double[] lo = { 13, 12, 14, 11, 10 }, hi = { 22, 21, 19, 17, 18 }; int[] dc = { 2, 0, 61, 3, 1 }; for (int i = 0; i < 5; i++) Weather.Days.Add(new DayFc { D = DateTime.Today.AddDays(i), Lo = lo[i], Hi = hi[i], Code = dc[i] });
            NowPlaying.Has = NowPlaying.Playing = true; NowPlaying.Title = "Slow Tide"; NowPlaying.Artist = "Sample Artist"; NowPlaying.Len = TimeSpan.FromSeconds(228); NowPlaying.Pos = TimeSpan.FromSeconds(84); NowPlaying.posAt = DateTime.Now.AddSeconds(-1); NowPlaying.Art = Cover();
            Audio.Device = "Speakers"; Audio.Volume = .62f; Audio.Ok = true;
            Stats.Cpu = .18; Stats.Mem = .46; Stats.MemUsedGb = 7.4; Stats.DiskUsed = .39; Stats.DiskFreeGb = 312; Stats.Down = 2.4 * 1048576; Stats.Up = 186 * 1024; Stats.Online = Stats.Wifi = true; Stats.NetName = "Wi-Fi"; for (int i = 0; i < 24; i++) Stats.CpuHist.Add(.16 + .1 * Math.Sin(i * .7) * Math.Cos(i * .31));
            Badges.Sample = "3";
        }
        static BitmapSource Cover()
        {
            var v = new DrawingVisual(); using (var dc = v.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(C.Hex("#2A1B6B"), C.Hex("#F08A5D"), 90), null, new Rect(0, 0, 160, 160)); dc.DrawEllipse(C.B(C.Hex("#FFD9A0")), null, new Point(80, 92), 30, 30);
                for (int i = 0; i < 5; i++) dc.DrawRectangle(C.B(C.A(C.Hex("#1B1147"), .35 + i * .14)), null, new Rect(0, 96 + i * 13, 160, 14));
            }
            var b = new RenderTargetBitmap(160, 160, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
        }
        public static List<AppItem> Pick(List<AppItem> all)
        {
            var l = apps.Select(n => all.FirstOrDefault(i => i.Name == n)).Where(i => i != null).ToList(); foreach (var i in l) { i.Wins.Clear(); if (open.Contains(i.Name)) i.Wins.Add((IntPtr)1); i.Active = i.Name == "File Explorer"; } return l;
        }
        public static List<StartApp> Listed(List<StartApp> all) { return listed.Select(n => all.FirstOrDefault(a => a.Name == n)).Where(a => a != null).ToList(); }
        public static List<TrayIcon> Tray() { return AppTracker.Items.Where(i => (i.Name == "Discord" || i.Name == "WhatsApp" || i.Name == "VLC media player") && i.Icon != null).Select(i => new TrayIcon { Img = i.Icon, App = i.Name, Exe = i.Name }).ToList(); }
        public static Mon Screen(Mon real) { return new Mon { Handle = real.Handle, Rc = new RECT(0, 0, 1920, 1080), Work = new RECT(0, 0, 1920, 1080), Primary = true, Dpi = 1, Name = "demo" }; }
    }
}
