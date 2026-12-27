// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
[assembly: System.Reflection.AssemblyTitle("Moonbar")]
[assembly: System.Reflection.AssemblyProduct("Moonbar")]
[assembly: System.Reflection.AssemblyDescription("Moonbar")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 Seeam Ahmod")]
[assembly: System.Reflection.AssemblyVersion("1.2.3.0")]

namespace Moonbar
{
    class App : Application
    {
        public static readonly string Exe = Process.GetCurrentProcess().MainModule.FileName;
        public static readonly List<BarWindow> Bars = new List<BarWindow>(); static SettingsWindow settings; static HwndSource ipc; static string monSig = ""; static bool quitting;
        static int shellHook, taskbarCreated;
        [DllImport("user32")] static extern bool RegisterShellHookWindow(IntPtr h);
        [DllImport("user32")] static extern bool ChangeWindowMessageFilterEx(IntPtr h, int m, int a, IntPtr s);

        /// Preview mode draws themes far off screen and changes nothing on the PC.
        public static DateTime Now { get { return Demo.On ? Demo.Now : DateTime.Now; } }
        public static bool Preview; public const int Away = 12000;

        public static void Ui(Action a) { var c = Current; if (c != null) c.Dispatcher.BeginInvoke(a); }

        [STAThread]
        static void Main(string[] args)
        {
            Store.Load(); Mark("settings");
            if (args.Length > 1 && args[0] == "--watch") { Watchdog.Run(int.Parse(args[1])); return; }
            if (args.Length > 0 && args[0] == "--restore") { Send("quit"); Thread.Sleep(800); WinTaskbar.Restore(); if (Store.S.Original.Saved) DeviceTheme.Restore(); return; }
            string cmd = args.Length > 1 && args[0] == "--do" ? args[1] : args.Length > 0 && args[0] == "--quit" ? "quit" : args.Contains("--boot") ? "" : Store.First ? "open:welcome" : "open:settings";
            if (args.Length > 3 && args[0] == "--demo") { SetErrorMode(3); Preview = Demo.On = true; Demo.Fill(); DemoRun(args[1], args[2], args[3], args.Length > 4 ? args[4] : ""); return; }
            if (args.Length > 1 && args[0] == "--preview") { SetErrorMode(3); Preview = true; if (args.Length > 3) Store.S.DockScale = double.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture); if (args.Length > 4) Badges.Sample = args[4]; PreviewRun(args[1], args.Length > 2 ? args[2].Split(',') : null); return; }
            bool mine; var mutex = new Mutex(true, "Local\\MoonbarOne", out mine);
            if (!mine) { if (cmd != "") Send(cmd); return; }
            if (cmd == "quit") return;
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Store.Log(e.ExceptionObject); };
            var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Store.Log(e.Exception); e.Handled = true; };
            // Signing out or shutting down leaves the taskbar hidden on purpose, so it stays hidden at the next sign-in.
            app.SessionEnding += delegate { quitting = true; Watchdog.Bye(); Store.Save(); };
            app.Startup += delegate { Begin(cmd); };
            app.Run(); GC.KeepAlive(mutex); End();
        }
        static void Send(string s)
        {
            var h = N.FindWindow(null, "MoonbarIpc"); if (h == IntPtr.Zero) return; var p = Marshal.StringToHGlobalUni(s);
            var c = new COPYDATASTRUCT { dwData = (IntPtr)0x4D42, cbData = (s.Length + 1) * 2, lpData = p }; N.SendMessage(h, 0x4A, IntPtr.Zero, ref c); Marshal.FreeHGlobal(p);
        }

        static void Mark(string what) { if (Environment.GetCommandLineArgs().Contains("--boot")) Store.Log("start: " + what + " " + (int)(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds + " ms"); }
        static void Begin(string cmd)
        {
            Mark("wpf"); WinTaskbar.Hide(); Mark("taskbar hidden"); Watchdog.Launch(); Mark("watchdog");
            ipc = new HwndSource(new HwndSourceParameters("MoonbarIpc", 0, 0) { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 }); ipc.AddHook(Wnd);
            shellHook = N.RegisterWindowMessage("SHELLHOOK"); taskbarCreated = N.RegisterWindowMessage("TaskbarCreated"); RegisterShellHookWindow(ipc.Handle); ChangeWindowMessageFilterEx(ipc.Handle, taskbarCreated, 1, IntPtr.Zero);
            Backdrops.CheckChanged(); Mark("wallpaper"); BuildBars(); Mark("bars"); WinTaskbar.PeekChanged += CheckFull;
            Ui(delegate
            {
                Mark("first frame"); AppTracker.Start(); Mark("apps"); Audio.Poll(); DeviceTheme.Apply(Theme.Cur); Mark("theme"); if (Backdrops.CheckChanged()) foreach (var b in Bars) b.Build();
                WinKey.Tapped = delegate { var b = BarAtMouse(); if (b != null) Panels.Start(b, b.Anchor("start")); }; WinKey.Set(Store.S.WinKey); DesktopClicks.Start(); Tray.Start(); Shortcut(); StartMenu.Load();
                if (Store.S.Place == "" && Store.S.Shows("weather")) { var z = TimeZoneInfo.Local.DisplayName; int i = z.IndexOf(')'); var c = z.Substring(i + 1).Split(',')[0].Trim(); if (c != "" && !c.Contains("Time")) Weather.Find(c, null); }
                var warm = Theme.Cur; ThreadPool.QueueUserWorkItem(delegate { Autostart.Apply(Store.S.Autostart); if (warm.Liquid) Live.Warm(warm); });
                if (cmd != "") Run(cmd);
            });
            int n = 0; bool sampling = false; var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            tick.Tick += delegate
            {
                n++; Countdown.Tick(); NowPlaying.Poll(); Audio.Poll(); Weather.Poll();
                if (n % 2 == 0 && !sampling) { sampling = true; ThreadPool.QueueUserWorkItem(delegate { try { Stats.Poll(); } finally { sampling = false; } Ui(Changed); }); } else if (Countdown.Running || Countdown.Rang) Changed();
                if (Flyout.Open != null && Flyout.Open.Tick != null) Flyout.Open.Tick();
                if (n % 3 == 1) Badges.Poll(); if (n % 10 == 5) ThreadPool.QueueUserWorkItem(delegate { Tray.ReadChoices(); Tray.Find(); });
                if (n % 4 == 0) { if (Mon.Signature() != monSig) Rebuild(true); else { if (Backdrops.CheckChanged()) foreach (var b in Bars) b.Build(); if (!WinTaskbar.Peeking) foreach (var m in Mon.All()) foreach (var b in Bars) if (b.Mon.Name == m.Name) b.Keep(m); } }
            }; tick.Start(); Tidy(20);
            var full = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; full.Tick += delegate { CheckFull(); }; full.Start();
        }
        static IntPtr Wnd(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done)
        {
            if (msg == 0x4A) { var c = (COPYDATASTRUCT)Marshal.PtrToStructure(l, typeof(COPYDATASTRUCT)); if (c.dwData != (IntPtr)0x4D42) return IntPtr.Zero; var s = Marshal.PtrToStringUni(c.lpData, Math.Max(0, c.cbData / 2 - 1)); Ui(delegate { Run(s); }); done = true; return (IntPtr)1; }
            if (msg == shellHook && ((int)w & 0xFFFF) == 0x8006) AppTracker.Flash(l);
            if (msg == taskbarCreated && !Tray.Asking) { WinTaskbar.Hide(); foreach (var b in Bars) b.Forget(); } // Explorer restarted; the next check asks for the space again, once apps have put their icons back
            if (msg == 0x7E) Ui(delegate { Rebuild(true); });
            return IntPtr.Zero;
        }
        /// Commands from "Moonbar.exe --do ...": theme:<id>, open:<panel>, close, shot:<folder>, quit
        static void Run(string c)
        {
            int i = c.IndexOf(':'); string a = i < 0 ? c : c.Substring(0, i), v = i < 0 ? "" : c.Substring(i + 1);
            if (a == "quit") Quit(); else if (a == "theme") SetTheme(v); else if (a == "close") { Flyout.CloseAny(); if (settings != null) settings.Close(); } else if (a == "shot") Shot(v); else if (a == "traylog") Tray.Dump(); else if (a == "capture") { Live.Return(); Store.Log("panel back in captures: " + Live.Took); } else if (a == "liveglass") Store.Log("live glass: " + Live.Frames + " frames, " + Live.Looks + " looks, " + (Live.Looks == 0 ? 0 : Live.Busy / Live.Looks).ToString("0.0") + " ms each" + (Flyout.Open == null ? ", no panel" : ", panel opacity " + Flyout.Open.Body.Opacity.ToString("0.00") + " at " + Flyout.Open.Body.TranslatePoint(new Point(), Flyout.Open) + " " + Flyout.Open.Body.RenderSize + ", window " + Flyout.Open.RenderSize + ", waits " + (Live.Waits / Math.Max(1, Live.Looks)).ToString("0") + " ms")); else if (a == "dock") { double z; if (double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out z) && Bars.Any(x => x.Menu)) { BarWindow.SizeDocks(z); BarWindow.DockSized(); } }
            else if (a == "open")
            {
                var b = Bars.FirstOrDefault(x => x.Mon.Primary && x.Menu) ?? Bars.First(x => x.Mon.Primary); var d = Bars.First(x => x.Mon.Primary && !x.Menu);
                if (v == "welcome") new Welcome().Show(); else if (v == "start") Panels.Start(d, d.Anchor("start")); else if (v.StartsWith("appmenu-")) { var n = v.Substring(8); var e = d.AppRow.OfType<AppButton>().FirstOrDefault(x => x.Item.Name == n); if (e != null) Panels.AppMenu(d, e, e.Item); else Store.Log("no " + n + " on the bar"); } else if (v.StartsWith("options-")) Panels.AppOptionsOf(v.Substring(8)); else if (v == "hub") Panels.Hub(b, b.Anchor("hub") ?? b.Anchor("media")); else if (v == "control") Panels.Control(b, b.Anchor("control")); else if (v == "weather") Panels.WeatherPanel(b, b.Anchor("weather")); else if (v == "panel") Panels.Side(b); else if (v == "desktop") Panels.Desktop(new POINT { X = Mon.All().First(x => x.Primary).Rc.Left + 700, Y = 300 }); else if (v == "menu") Panels.BarMenu(b); else if (v == "tray") Panels.TrayPanel(b, b.Anchor("tray") ?? b.Anchor("control")); else if (v == "system") Panels.SystemMenu(b, b.Anchor("system")); else OpenSettings(v == "settings" ? "Themes" : v);
            }
        }
        public static void OpenSide() { var b = Bars.FirstOrDefault(x => x.Mon.Primary && x.Menu) ?? Bars.First(x => x.Mon.Primary); Panels.Side(b); }
        /// One small Start menu entry, so Moonbar can be opened again after quitting.
        static void Shortcut()
        {
            try
            {
                var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Moonbar.lnk"); dynamic l = ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"))).CreateShortcut(f);
                if (string.Equals((string)l.TargetPath, Exe, StringComparison.OrdinalIgnoreCase)) return; l.TargetPath = Exe; l.WorkingDirectory = Path.GetDirectoryName(Exe); l.Save();
            }
            catch (Exception e) { Store.Log(e); }
        }
        public static BarWindow BarAtMouse() { POINT p; N.GetCursorPos(out p); return Bars.FirstOrDefault(b => !b.Menu && p.X >= b.Mon.Rc.Left && p.X < b.Mon.Rc.Right && p.Y >= b.Mon.Rc.Top && p.Y < b.Mon.Rc.Bottom) ?? Bars.FirstOrDefault(b => !b.Menu && b.Mon.Primary); }

        static void BuildBars()
        {
            foreach (var b in Bars) b.Discard(); Bars.Clear(); monSig = Mon.Signature();
            foreach (var m in Mon.All().Where(m => m.Primary || Store.S.AllMonitors)) { if (Theme.Cur.Layout == BarLayout.Mac) { var top = new BarWindow(m, true); top.Maxed(Preview ? Environment.GetCommandLineArgs().Contains("maxed") : !Demo.On && HasMaxed(m.Rc)); Bars.Add(top); } Bars.Add(new BarWindow(m, false)); } foreach (var b in Bars) b.Show();
        }
        public static void Rebuild(bool windows = false) { Store.Save(); Flyout.CloseAny(); if (windows || Bars.Any(b => b.Menu) != (Theme.Cur.Layout == BarLayout.Mac)) { Backdrops.CheckChanged(); BuildBars(); } else foreach (var b in Bars) { b.T = Theme.Cur; b.Place(); b.Build(); } }
        public static void ApplyDevice() { DeviceTheme.Apply(Theme.Cur); Backdrops.CheckChanged(); Rebuild(); }
        public static void SetTheme(string id) { if (Theme.All.All(t => t.Id != id)) return; Store.S.Theme = id; Store.S.Accent = ""; ApplyDevice(); if (settings != null) settings.Rebuild(); }
        public static void FlipDark() { var p = Theme.Cur.Pair; if (p != "" && Theme.Get(p).Dark != Theme.Cur.Dark) SetTheme(p); else { DeviceTheme.SetMode(!DeviceTheme.WindowsIsDark()); DeviceTheme.Broadcast(); } }
        public static void Changed() { foreach (var b in Bars) if (!b.Hidden_) b.Refresh(); }
        public static void AppsChanged() { if (!Preview && !Demo.On) foreach (var b in Bars) if (b.Menu) b.Maxed(HasMaxed(b.Mon.Rc)); foreach (var b in Bars) { b.RefreshApps(); if (b.Menu) b.Refresh(); } }
        public static void OpenSettings(string page = "Themes") { if (settings == null) { settings = new SettingsWindow(page); settings.Closed += delegate { settings = null; }; settings.Show(); } else settings.GoTo(page); settings.Activate(); }
        static DispatcherTimer tidy;
        /// Starting up and drawing panels need large pictures for a moment. Once things are quiet, that memory goes back to Windows.
        public static void Tidy(int after)
        {
            if (Preview) return; if (tidy == null) { tidy = new DispatcherTimer(DispatcherPriority.ApplicationIdle); tidy.Tick += delegate { if (Flyout.Open != null) return; tidy.Stop(); System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; ThreadPool.QueueUserWorkItem(delegate { GC.Collect(); }); }; }
            tidy.Stop(); tidy.Interval = TimeSpan.FromSeconds(after); tidy.Start();
        }
        static readonly uint Me = (uint)Process.GetCurrentProcess().Id;
        static void CheckFull() { foreach (var g in Bars.GroupBy(b => b.Mon.Name)) { bool full = WinTaskbar.Peeking || IsFull(g.First().Mon.Rc); foreach (var b in g) { b.Hide_(full); if (b.Menu) b.Maxed(HasMaxed(b.Mon.Rc)); } } }
        /// Whether any app is maximized on this screen.
        static bool HasMaxed(RECT m)
        {
            bool yes = false; N.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!N.IsZoomed(h) || !N.IsWindowVisible(h) || N.IsIconic(h)) return true; int cl; if (N.DwmGetWindowAttribute(h, 14, out cl, 4) == 0 && cl != 0) return true;
                RECT r; N.GetWindowRect(h, out r); int x = (r.Left + r.Right) / 2, y = (r.Top + r.Bottom) / 2; yes = x >= m.Left && x < m.Right && y >= m.Top && y < m.Bottom; return !yes;
            }, IntPtr.Zero); return yes;
        }
        /// Whether the front window on this screen fills it. Each screen is judged alone, so a full-screen video
        /// stays clear of the bar while another screen is in use.
        static bool IsFull(RECT m)
        {
            var front = N.GetForegroundWindow(); bool full = false;
            N.EnumWindows(delegate(IntPtr h, IntPtr l) // front to back
            {
                if (!N.IsWindowVisible(h) || N.IsIconic(h)) return true;
                int cl; if (N.DwmGetWindowAttribute(h, 14, out cl, 4) == 0 && cl != 0) return true; // on another desktop, or suspended
                RECT r; N.GetWindowRect(h, out r); if (r.Right <= r.Left || r.Bottom <= r.Top) return true;
                bool active = h == front, covers = r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom; int x = (r.Left + r.Right) / 2, y = (r.Top + r.Bottom) / 2;
                if (!covers && (x < m.Left || x >= m.Right || y < m.Top || y >= m.Bottom)) return true; // belongs to another screen
                var c = N.Class(h); if (c == "Progman" || c == "WorkerW") return false; // nothing but the desktop
                uint pid; N.GetWindowThreadProcessId(h, out pid);
                if (pid == Me || c == "Windows.UI.Core.CoreWindow") return !active; // one of our panels, or Start, is in use here
                if (c == "XamlExplorerHostIslandWindow" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return true;
                int ex = N.GetWindowLong(h, -20); bool aside = (ex & 0x080000A0) != 0 || (!covers && ((ex & 8) != 0 || N.GetWindow(h, 4) != IntPtr.Zero || N.Title(h) == "")); // overlays, picture-in-picture, tooltips, menus
                if (aside && !(active && covers)) return true;
                full = covers && !(N.IsZoomed(h) && (N.GetWindowLong(h, -16) & 0xC00000) == 0xC00000); return false;
            }, IntPtr.Zero);
            return full;
        }
        public static string WallAccent()
        {
            var b = Backdrops.Wall(Mon.All().First(m => m.Primary)); if (b == null) return ""; var px = new byte[b.Img.PixelWidth * b.Img.PixelHeight * 4]; b.Img.CopyPixels(px, b.Img.PixelWidth * 4, 0); double best = -1; Color c = Colors.White;
            for (int i = 0; i < px.Length; i += 4 * 37) { int mx = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])), mn = Math.Min(px[i], Math.Min(px[i + 1], px[i + 2])); double s = (mx - mn) * (mx / 255.0 + .3); if (s > best) { best = s; c = Color.FromRgb(px[i + 2], px[i + 1], px[i]); } }
            int top = Math.Max((int)c.R, Math.Max((int)c.G, (int)c.B)); if (best < 20) return "#8C93A3"; double k = 235.0 / Math.Max(1, top); c = Color.FromRgb((byte)Math.Min(255, c.R * k), (byte)Math.Min(255, c.G * k), (byte)Math.Min(255, c.B * k)); if (C.Lum(c) < .15) c = C.Mix(c, Colors.White, .3); return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }
        [DllImport("kernel32")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32")] static extern bool TerminateProcess(IntPtr p, uint code);
        [DllImport("kernel32")] static extern uint SetErrorMode(uint m);
        /// Every way out ends here, once all is saved. In an orderly exit Windows can still call our hooks after .NET has
        /// gone, which shows an "Application Error" box (0xc0020001), and it can wait many seconds on other programs.
        static void End() { TerminateProcess(GetCurrentProcess(), 0); }
        public static void Quit()
        {
            if (quitting) return; quitting = true; Watchdog.Bye(); WinKey.Set(false); try { foreach (var b in Bars) b.Discard(); Bars.Clear(); } catch (Exception e) { Store.Log(e); }
            WinTaskbar.Restore(); DeviceTheme.Restore(); DeviceTheme.Told.WaitOne(1500); // let open windows hear about the colours
            End();
        }
        public static ImageSource IconImage() { try { using (var s = typeof(App).Assembly.GetManifestResourceStream("moonbar.ico")) { var f = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); return f; } } catch { return null; } }

        /// Saves pictures of Moonbar's own windows over the theme's wallpaper. Nothing else on screen is captured.
        static void PreviewRun(string dir, string[] only)
        {
            Access.Try = string.Join(" ", Environment.GetCommandLineArgs().Where(x => x == "stark" || x == "solid")); var s = Store.S; s.ThemeBorders = s.ThemeMode = false; s.AllMonitors = false; s.Accent = ""; s.Hidden.Clear(); var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.DispatcherUnhandledException += delegate(object o, DispatcherUnhandledExceptionEventArgs e) { Store.Log(e.Exception); e.Handled = true; };
            app.Startup += delegate
            {
                Badges.Poll(); AppTracker.Start(); Audio.Poll(); Stats.Poll(); NowPlaying.Poll(); Weather.Poll(); StartMenu.Load(); var jobs = new Queue<Action>(); string[] kinds = { "", "start", "hub", "control", "weather", "panel", "desktop" }; var ask = Environment.GetCommandLineArgs().FirstOrDefault(x => x.StartsWith("kinds=")); if (ask != null) kinds = ask.Substring(6).Split(','); if (Environment.GetCommandLineArgs().Contains("grid")) s.StartView = "Grid";
                foreach (var t in Theme.All.Where(x => only == null || only.Contains(x.Id))) { var id = t.Id; jobs.Enqueue(delegate { Flyout.CloseAny(); s.Theme = id; Backdrops.CheckChanged(); BuildBars(); }); foreach (var k in kinds) { var kind = k; if (kind != "" && id != "glass-dark" && id != "glass-light" && id != "gate-day" && id != "gate-night" && kind != "control") continue; jobs.Enqueue(delegate { if (kind.StartsWith("options-")) Run("open:start"); if (kind != "") Run("open:" + kind); }); jobs.Enqueue(delegate { Stats.Poll(); Changed(); if (Flyout.Open != null && Flyout.Open.Tick != null) Flyout.Open.Tick(); }); jobs.Enqueue(delegate { Shot(dir, ask != null ? id + "-" + kind : null); Panels.Popped = null; Flyout.CloseAny(); }); } }
                jobs.Enqueue(delegate { Current.Shutdown(); }); int wait = 0; var d = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; d.Tick += delegate { if (wait++ < 20) return; if (jobs.Count > 0) jobs.Dequeue()(); }; d.Start();
            }; app.Run(); End();
        }
        static void DemoRun(string dir, string dark, string light, string only)
        {
            Demo.Wall = Path.GetFullPath(dark); var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.DispatcherUnhandledException += delegate(object o, DispatcherUnhandledExceptionEventArgs e) { Store.Log(e.Exception); e.Handled = true; };
            app.Startup += delegate
            {
                AppTracker.Start(); StartMenu.Load(); var jobs = new Queue<Action>();
                foreach (var s in Demo.Scenes().Where(z => z.Name.StartsWith(only)))
                {
                    var c = s; jobs.Enqueue(delegate { Flyout.CloseAny(); foreach (var o in Current.Windows.OfType<Welcome>().ToList()) o.Close(); Demo.Current = c; Demo.Arrange(c); Store.S.Theme = c.Theme; Demo.Wall = Path.GetFullPath(c.Light ? light : dark); Backdrops.CheckChanged(); BuildBars(); AppTracker.Refresh(); foreach (var b in Bars) b.RefreshApps(); });
                    jobs.Enqueue(delegate { if (c.Desktop) Run("open:welcome"); if (c.Panel != null) Run("open:" + c.Panel); if (c.Hover >= 0) Bars.First(b => !b.Menu).PointAt(c.Hover); Changed(); }); jobs.Enqueue(delegate { }); jobs.Enqueue(delegate { if (Flyout.Open != null && Flyout.Open.Tick != null) Flyout.Open.Tick(); }); jobs.Enqueue(delegate { Shot(dir, c.Name); });
                }
                jobs.Enqueue(delegate { Current.Shutdown(); }); int wait = 0; var d = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; d.Tick += delegate { if (wait++ < 24) return; if (jobs.Count > 0) jobs.Dequeue()(); }; d.Start();
            }; app.Run(); End();
        }
        static void Shot(string dir, string name = null)
        {
            Directory.CreateDirectory(dir); var m = Mon.All().First(x => x.Primary); double k = m.Dpi, w = m.Rc.W / k, h = m.Rc.H / k; var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
            {
                dc.DrawImage(Backdrops.Sharp(m), new Rect(0, 0, w, h)); if (Demo.Current != null && Demo.Current.Desktop) Demo.Icons(dc);
                foreach (var win in Current.Windows.OfType<Window>().Where(x => x.IsVisible && (x is Flyout || x is BarWindow || x is Welcome)))
                { RECT r; N.GetWindowRect(new WindowInteropHelper(win).Handle, out r); if (Preview) { r.Top -= Away; r.Bottom -= Away; } var e = (FrameworkElement)win.Content; if (e == null || r.Left < m.Rc.Left - 60 || r.Left >= m.Rc.Right) continue; var at = new Rect((r.Left - m.Rc.Left) / k, (r.Top - m.Rc.Top) / k, e.ActualWidth, e.ActualHeight); dc.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, at.Width, at.Height) }, null, at); }
                var pop = Panels.Popped; if (pop != null) { var p = Preview ? new Point(m.Rc.Left + 900 * k, m.Rc.Top + 230 * k) : pop.PointToScreen(new Point()); dc.DrawRectangle(new VisualBrush(pop) { Stretch = Stretch.None }, null, new Rect((p.X - m.Rc.Left) / k, (p.Y - m.Rc.Top) / k, pop.ActualWidth, pop.ActualHeight)); }
            }
            Save(v, (int)w, (int)h, Path.Combine(dir, name != null ? name + ".png" : Theme.Cur.Id + (Flyout.Open != null ? "-" + Flyout.Open.Kind : "") + ".png"));
            if (settings != null) { var e = (FrameworkElement)settings.Content; var sv = new DrawingVisual(); using (var dc = sv.RenderOpen()) { var r = new Rect(0, 0, e.ActualWidth, e.ActualHeight); dc.DrawRectangle(settings.Background, null, r); dc.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None }, null, r); } Save(sv, (int)e.ActualWidth, (int)e.ActualHeight, Path.Combine(dir, "settings.png")); }
        }
        static void Save(Visual v, int w, int h, string f) { var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var s = File.Create(f)) e.Save(s); }
    }
}
