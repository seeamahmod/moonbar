// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Moonbar
{
    class RecentFile { public string Name, Path, Link; public DateTime When; public ImageSource Icon; }

    /// What Windows' own Start shows besides the plain list of apps: pins, folders, new apps, recent files, the account.
    static class StartData
    {
        public static List<RecentFile> Recent = new List<RecentFile>(); public static List<string> Settings = new List<string>(); public static string UserName = Environment.UserName; public static ImageSource Picture; public static string Sign = "";
        static readonly string[] System_ = { "Accessories", "Administrative Tools", "System Tools" };
        static string Programs(Environment.SpecialFolder f) { return Path.Combine(Environment.GetFolderPath(f), "Programs"); }

        /// Runs off the interface thread.
        public static void Read(List<StartApp> apps)
        {
            var used = Used(); var links = new List<FileInfo>(); var roots = new[] { Programs(Environment.SpecialFolder.CommonStartMenu), Programs(Environment.SpecialFolder.StartMenu) }; var byName = apps.GroupBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.CurrentCultureIgnoreCase);
            foreach (var r in roots) if (Directory.Exists(r)) foreach (var f in new DirectoryInfo(r).GetFiles("*.lnk", SearchOption.AllDirectories))
            {
                StartApp a; if (!byName.TryGetValue(Path.GetFileNameWithoutExtension(f.Name), out a)) continue; var rel = f.FullName.Substring(r.Length + 1); int cut = rel.IndexOf('\\'); if (cut > 0) a.Folder = rel.Substring(0, cut); else a.Loose = true;
                if (a.Added < f.CreationTime) a.Added = f.CreationTime; a.New = a.Added > DateTime.Now.AddDays(-180) && !used.Contains(a.Path) && !used.Contains(f.FullName);
            }
            foreach (var a in apps) if (System_.Contains(a.Folder)) a.Hidden = true; // Windows keeps these out of the list too; search still finds them
            foreach (var g in apps.Where(a => a.Folder != "").GroupBy(a => a.Folder).Where(g => g.Count() < 2).ToList()) foreach (var a in g) a.Folder = ""; // a folder holding one app is shown as that app
            if (Store.S.StartPins == null) { var p = Pins(apps); if (p != null) App.Ui(delegate { if (Store.S.StartPins == null) { Store.S.StartPins = p; if (!App.Preview) Store.Save(); } }); }
            var files = Files(); ImageSource pic = Picture; string name = UserName;
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI")) { var n = k == null ? null : k.GetValue("LastLoggedOnDisplayName") as string; if (!string.IsNullOrEmpty(n)) name = n; } } catch { }
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\" + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value)) { var f = k == null ? null : k.GetValue("Image96") as string; if (f != null && File.Exists(f)) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(f); b.EndInit(); b.Freeze(); pic = b; } } } catch { }
            var sign = string.Join("|", files.Select(f => f.Path + f.When.Ticks)) + "#" + string.Join("|", apps.Select(a => a.Path + a.Folder + a.New)); App.Ui(delegate { Recent = files; Picture = pic; UserName = name; Sign = sign; });
            if (Settings.Count == 0) { var l = new List<string>(); foreach (dynamic i in Tasks()) l.Add((string)i.Name); App.Ui(delegate { Settings = l.Distinct().ToList(); }); }
        }
        static dynamic Tasks() { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); return sh.NameSpace("shell:::{ED7BA470-8E54-465E-825C-99712043E01C}").Items(); }
        public static void OpenSetting(string name) { ShellApps.Side(delegate { foreach (dynamic i in Tasks()) if ((string)i.Name == name) { i.InvokeVerb(); Thread.Sleep(1500); return; } }); }

        /// The pins of Windows' own Start, in its order.
        static List<string> Pins(List<StartApp> apps)
        {
            var f = Path.Combine(Path.GetTempPath(), "moonbar-start-" + Guid.NewGuid().ToString("N") + ".json"); try
            {
                using (var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -Command \"Export-StartLayout -Path '" + f.Replace("'", "''") + "'\"") { UseShellExecute = false, CreateNoWindow = true })) if (!p.WaitForExit(15000) || !File.Exists(f)) return null;
                var l = new List<string>(); var d = (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(File.ReadAllText(f)); object list; if (!d.TryGetValue("pinnedList", out list)) return null;
                foreach (var o in ((object[])list).OfType<Dictionary<string, object>>()) foreach (var v in o)
                {
                    var s = Environment.ExpandEnvironmentVariables(v.Value as string ?? ""); StartApp a = v.Key == "desktopAppLink" ? apps.FirstOrDefault(x => string.Equals(x.Name, Path.GetFileNameWithoutExtension(s), StringComparison.CurrentCultureIgnoreCase)) : apps.FirstOrDefault(x => string.Equals(x.Path, s, StringComparison.OrdinalIgnoreCase)); if (a != null && !l.Contains(a.Path)) l.Add(a.Path);
                }
                return l;
            }
            catch (Exception e) { Store.Log("start pins: " + e.Message); return null; }
            finally { try { File.Delete(f); } catch { } }
        }
        /// Everything Windows has counted a launch of. An app added lately and not in here is new.
        static HashSet<string> Used()
        {
            var l = new HashSet<string>(StringComparer.OrdinalIgnoreCase); try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist")) if (k != null) foreach (var g in k.GetSubKeyNames()) using (var c = k.OpenSubKey(g + @"\Count")) if (c != null) foreach (var n in c.GetValueNames())
                { var s = new string(n.Select(x => x >= 'a' && x <= 'z' ? (char)('a' + (x - 'a' + 13) % 26) : x >= 'A' && x <= 'Z' ? (char)('A' + (x - 'A' + 13) % 26) : x).ToArray()); l.Add(s); var full = AppTracker.KnownExe(s); if (full != "") l.Add(full); }
            }
            catch { } return l;
        }
        static List<RecentFile> Files()
        {
            var l = new List<RecentFile>(); using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced")) if (k != null && (k.GetValue("Start_TrackDocs") as int? ?? 1) == 0) return l; // the user told Windows not to show these
            dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); var d = new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Recent));
            foreach (var f in d.GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTime).Take(90))
            {
                string t; try { t = sh.CreateShortcut(f.FullName).TargetPath; } catch { continue; } if (string.IsNullOrEmpty(t) || !File.Exists(t) || l.Any(x => string.Equals(x.Path, t, StringComparison.OrdinalIgnoreCase))) continue;
                var had = Recent.FirstOrDefault(x => x.Path == t); l.Add(new RecentFile { Name = Path.GetFileName(t), Path = t, Link = f.FullName, When = f.LastWriteTime, Icon = had != null ? had.Icon : Icons.Load(t, 48) }); if (l.Count >= 30) break;
            }
            return l;
        }
        public static string Ago(DateTime d)
        {
            var s = DateTime.Now - d; if (s.TotalMinutes < 1) return "Just now"; if (s.TotalMinutes < 60) return (int)s.TotalMinutes + "m ago"; if (d.Date == DateTime.Today) return (int)s.TotalHours + "h ago"; var at = d.ToString(Store.S.Hour24 ? "HH:mm" : "h:mm tt", CultureInfo.InvariantCulture);
            return d.Date == DateTime.Today.AddDays(-1) ? "Yesterday at " + at : s.TotalDays < 7 ? d.ToString("dddd", CultureInfo.CurrentCulture) + " at " + at : d.ToString("MMM d", CultureInfo.CurrentCulture);
        }
        /// Files whose name holds this text, from the index Windows search keeps.
        public static List<RecentFile> Find(string term)
        {
            var l = new List<RecentFile>(); try
            {
                using (var c = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows'"))
                {
                    c.Open(); var q = c.CreateCommand(); q.CommandTimeout = 4; var s = term.Replace("'", "''").Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
                    q.CommandText = "SELECT TOP 6 System.ItemPathDisplay, System.DateModified FROM SystemIndex WHERE SCOPE='file:' AND System.FileName LIKE '%" + s + "%' AND System.ItemType <> 'Directory' AND System.ItemType <> '.lnk' ORDER BY System.DateModified DESC";
                    using (var r = q.ExecuteReader()) while (r.Read()) { var p = r[0] as string; if (string.IsNullOrEmpty(p) || !File.Exists(p)) continue; l.Add(new RecentFile { Name = Path.GetFileName(p), Path = p, When = File.GetLastWriteTime(p), Icon = Icons.Load(p, 48) }); }
                }
            }
            catch (Exception e) { Store.Log("file search: " + e.Message); } return l;
        }
    }

    static partial class Panels
    {
        public static FrameworkElement Popped;
        /// A menu on top of an open panel. The panel stays where it is, as Windows' Start does.
        static void Over(Flyout f, List<MI> items, double width = 250, FrameworkElement under = null)
        {
            if (items.Count == 0) return; var t = f.T; if (!App.Preview && t.Liquid && Store.S.LiveGlass) Live.Return(); // the glass holds still under the menu, and captures show both
            var pop = new Popup { AllowsTransparency = true, StaysOpen = App.Preview, Placement = under != null ? PlacementMode.Bottom : PlacementMode.MousePoint, PlacementTarget = under ?? f.Body, PopupAnimation = U.Motion ? PopupAnimation.Fade : PopupAnimation.None }; double r = t.Radius < 8 ? t.Radius : 15;
            var rows = Rows(t, items, i => { pop.IsOpen = false; if (!i.Stay) f.Shut(); });
            var skin = new Border { Width = width, CornerRadius = new CornerRadius(r), Background = C.B(C.A(C.Mix(C.A(t.Tint, 1), Colors.White, t.Dark ? .11 : .5), t.Blur && !Access.Solid && !Access.Stark ? .97 : 1)), BorderBrush = C.B(t.Dark ? C.A(Colors.White, .2) : C.A(Colors.Black, .12)), BorderThickness = new Thickness(1), Child = rows, Margin = new Thickness(14, 4, 14, 18), Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 4, BlurRadius = 16, Opacity = t.Dark ? .5 : .24, Direction = 270 } };
            TextOptions.SetTextFormattingMode(skin, TextFormattingMode.Ideal); double z = Store.S.PanelScale(); if (z != 1) skin.LayoutTransform = new ScaleTransform(z, z); if (under == null) { pop.HorizontalOffset = -14; pop.VerticalOffset = -4; }
            pop.Child = skin; pop.Opened += delegate { rows.Focus(); }; pop.Closed += delegate { if (Popped == skin) Popped = null; }; f.Closed += delegate { pop.IsOpen = false; };
            skin.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Escape) { pop.IsOpen = false; e.Handled = true; } }; Popped = skin; if (App.Preview) { pop.Child = null; skin.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); skin.Arrange(new Rect(skin.DesiredSize)); return; } pop.IsOpen = true;
        }
        static MI Keep(MI i) { i.Stay = true; return i; }

        /// The options Windows' Start gives an app: its own shortcuts and recent files first, then what Windows can do with it.
        static List<MI> AppOptions(StartApp a, Action changed)
        {
            var l = new List<MI>(); var id = a.Path; var verbs = ShellApps.Verbs(id); var pins = Store.S.StartPins ?? new List<string>(); string group = null; int left = 12;
            foreach (var x in ShellApps.Jumps(id)) { if (left-- <= 0) break; var j = x; if (j.Group != group) l.Add(new MI { Text = group = j.Group }); l.Add(new MI { Text = j.Name, Img = j.File != "" ? Icons.App(j.File, true) ?? a.Icon : a.Icon, Do = delegate { ShellApps.Open(id, j); } }); } if (l.Count > 0) l.Add(Line());
            Action save = delegate { Store.S.StartPins = pins; Store.Save(); changed(); }; int at = pins.IndexOf(id);
            if (at > 0) l.Add(Keep(It("arrow-up", "Move to front", delegate { pins.Remove(id); pins.Insert(0, id); save(); })));
            if (at > 0) l.Add(Keep(It("chevron-left", "Move left", delegate { pins.Remove(id); pins.Insert(at - 1, id); save(); }))); if (at >= 0 && at < pins.Count - 1) l.Add(Keep(It("chevron-right", "Move right", delegate { pins.Remove(id); pins.Insert(at + 1, id); save(); })));
            l.Add(Keep(It("pin", at >= 0 ? "Unpin from Start" : "Pin to Start", delegate { if (at >= 0) pins.Remove(id); else pins.Add(id); save(); })));
            var bar = AppTracker.PinOf(a); l.Add(Keep(It("window", bar != null ? "Unpin from taskbar" : "Pin to taskbar", delegate { if (bar != null) { Store.S.Pins.Remove(bar); Store.Save(); AppTracker.Refresh(); } else AppTracker.PinApp(a); })));
            if (verbs.Contains("runas")) l.Add(It("shield", "Run as administrator", delegate { ShellApps.Do(id, "runas"); }));
            if (verbs.Contains("openfilelocation")) l.Add(It("folder", "Open file location", delegate { ShellApps.Do(id, "openfilelocation"); }));
            if (ShellApps.Packaged(id))
            {
                var family = id.Substring(0, id.IndexOf('!')); l.Add(It("gear", "App settings", delegate { AppTracker.LaunchSoon("ms-settings:appsfeatures-app?" + family); }));
                if (ShellApps.FromStore(id)) l.Add(It("star", "Rate and review", delegate { AppTracker.LaunchSoon("ms-windows-store://review/?PFN=" + family); }));
            }
            if (verbs.Contains("uninstall")) l.Add(ShellApps.Packaged(id) ? Keep(It("trash", "Uninstall", delegate { var f = Flyout.Open; if (f != null) Over(f, new List<MI> { new MI { Text = "Uninstall " + a.Name + " and its data?" }, It("trash", "Uninstall", delegate { ShellApps.Do(id, "uninstall"); }), Keep(It("xmark", "Cancel", delegate { })) }, 290); })) : It("trash", "Uninstall", delegate { ShellApps.Do(id, "uninstall"); }));
            return l;
        }
        /// For checks: opens an app's options without a pointer, and writes them to the log.
        public static void AppOptionsOf(string name) { var f = Flyout.Open; var a = StartMenu.Apps.FirstOrDefault(x => x.Name == name); if (f == null || a == null) { Store.Log("no app " + name); return; } var w = Stopwatch.StartNew(); var l = AppOptions(a, delegate { }); Store.Log("options of " + name + " in " + w.ElapsedMilliseconds + " ms: " + ShellApps.Verbs(a.Path).Count + " commands, " + l.Count(x => x.Do != null) + " lines"); Over(f, l); }
        static void OpenApp(StartApp a) { AppTracker.LaunchSoon(ShellApps.Folder(a.Path)); }
        static void Reveal(string file) { Process.Start("explorer.exe", "/select,\"" + file + "\""); }

        public static void Start(BarWindow b, FrameworkElement a)
        {
            StartMenu.Load(); double width = Math.Min(832, b.Mon.Rc.W / b.Mon.Dpi / Store.S.PanelScale() - 40); Flyout.Show(b, a, "start", width, delegate(Flyout f)
            {
                var t = f.T; double inner = width - 72; int across = Math.Max(4, (int)(inner / 94)); double cell = Math.Floor(inner / across); var round = new CornerRadius(Math.Min(10, t.Radius));
                var s = new DockPanel { Height = Math.Min(800, b.Mon.Rc.H / b.Mon.Dpi / Store.S.PanelScale() - 200) }; var q = U.Input(t, "Search for apps, settings, and documents", 14.5);
                var bar = new DockPanel(); bar.Children.Add(U.M(new Ico("magnifier", 17, t.Accent), 4, 0, 12)); bar.Children.Add(q); var card = new Border { Background = C.B(t.Soft), BorderBrush = C.B(t.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(t.Radius < 8 ? t.Radius : 18), Padding = new Thickness(10, 8, 10, 8), Child = bar };
                var phone = IcoBtn(t, "mobile", "Phone Link", 18, delegate { f.Shut(); AppTracker.LaunchSoon("ms-phone:"); }); phone.Margin = new Thickness(12, 0, 0, 0); var top = U.M(U.Split(card, phone), 24, 18, 20, 6); DockPanel.SetDock(top, Dock.Top); s.Children.Add(top);

                // the account and power, along the bottom
                bool demo = Demo.On; var pic = demo ? null : StartData.Picture; FrameworkElement face = pic != null ? (FrameworkElement)new System.Windows.Shapes.Ellipse { Width = 32, Height = 32, Fill = new ImageBrush(pic) { Stretch = Stretch.UniformToFill } } : new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = C.B(t.Hover), Child = new Ico("user", 17, t.Text, t.Accent) };
                Tap who = null; who = U.Named(new Tap(t, U.Row(face, U.M(U.Tx(t, demo ? "Moonbar" : StartData.UserName, 13), 12)), delegate { Over(f, new List<MI> { It("user", "Account settings", delegate { AppTracker.LaunchSoon("ms-settings:yourinfo"); }), Line(), It("lock", "Lock", delegate { N.LockWorkStation(); }), It("door-open", "Sign out", delegate { Shell("/l"); }) }, 220, who); }) { Padding = new Thickness(8, 6, 12, 6), Rad = round, HorizontalAlignment = HorizontalAlignment.Left }, "Account");
                Tap pw = null; pw = IcoBtn(t, "power-off", "Power", 18, delegate { Over(f, PowerItems().ToList(), 190, pw); }); pw.VerticalAlignment = VerticalAlignment.Center;
                var foot = new Border { BorderBrush = C.B(t.Line), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(28, 9, 32, 10), Child = U.Split(who, pw) }; DockPanel.SetDock(foot, Dock.Bottom); s.Children.Add(foot);

                var body = new StackPanel { Margin = new Thickness(36, 4, 28, 14) }; var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = body, Focusable = false }; U.SoftEdges(sv); s.Children.Add(sv);
                var waiting = new List<KeyValuePair<Image, StartApp>>(); var opened = new HashSet<string>(); Action enter = null, fill = null; bool all = false; string seen = null; int asked = 0; var found = new List<RecentFile>(); string foundFor = "";
                Func<StartApp, double, Image> icon = (x, z) => { var i = new Image { Source = x.Icon, Width = z, Height = z }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); if (x.Icon == null) waiting.Add(new KeyValuePair<Image, StartApp>(i, x)); return i; };
                Action<FrameworkElement, StartApp> menu = (e, x) => { e.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs ev) { ev.Handled = true; Over(f, AppOptions(x, fill)); }; e.KeyDown += delegate(object o, KeyEventArgs ev) { if (ev.Key == Key.Apps) { ev.Handled = true; Over(f, AppOptions(x, fill), 250, e); } }; };
                Func<StartApp, UIElement> tile = x => { var n = U.Tx(t, x.Name, 11.5); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(0, 8, 0, 0); var tp = U.Named(new Tap(t, U.Col(icon(x, 34), n), delegate { f.Shut(); OpenApp(x); }) { Width = cell, Height = 84, Padding = new Thickness(5, 8, 5, 6), Rad = round }, x.Name); menu(tp, x); return tp; };
                Func<FrameworkElement, string, string, bool, Action, double, Tap> line = (pic_, n, sub, accent, go, w) => { var tx = U.Tx(t, n, 12.5); var sb = sub == "" ? null : U.Tx(t, sub, 11.5, false, true); if (sb != null && accent) sb.Foreground = C.B(t.Accent); var c = U.Col(tx, sb); c.VerticalAlignment = VerticalAlignment.Center; c.Margin = new Thickness(13, 0, 4, 0); var d = new DockPanel(); d.Children.Add(pic_); d.Children.Add(c); return U.Named(new Tap(t, d, go) { Width = w, Height = sub == "" ? 40 : 52, Padding = new Thickness(8, 3, 6, 3), Rad = round, HorizontalAlignment = HorizontalAlignment.Left }, n); };
                Func<StartApp, UIElement> row = x => { var l = line(icon(x, 26), x.Name, x.New ? "New" : "", true, delegate { f.Shut(); OpenApp(x); }, inner); menu(l, x); return l; };
                Func<RecentFile, double, UIElement> file = (x, w) =>
                {
                    var im = new Image { Source = x.Icon, Width = 32, Height = 32 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); var l = line(im, x.Name, StartData.Ago(x.When), false, delegate { f.Shut(); AppTracker.LaunchSoon(x.Path); }, w);
                    l.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs ev) { ev.Handled = true; var m = new List<MI> { It("window", "Open", delegate { AppTracker.LaunchSoon(x.Path); }), It("folder", "Open file location", delegate { Reveal(x.Path); }) }; if (x.Link != null) m.Add(Keep(It("xmark", "Remove from list", delegate { try { File.Delete(x.Link); } catch (Exception e) { Store.Log(e); } StartData.Recent.Remove(x); fill(); }))); Over(f, m); }; return l;
                };
                Action<string, UIElement> head = (n, more) => { var h = U.Tx(t, n, 13.5, true); h.Margin = new Thickness(8, 0, 0, 0); var g = U.M(U.Split(h, more ?? new Border()), 0, body.Children.Count == 0 ? 8 : 22, 0, 8); body.Children.Add(g); };
                Func<string, string, Action, Tap> link = (n, ic, go) => { Tap x = null; x = U.Named(new Tap(t, U.Row(U.Tx(t, n, 12.5), U.M(new Ico(ic, 12, t.Muted), 9)), go) { Padding = new Thickness(10, 5, 10, 5), Rad = round }, n); return x; };
                Func<string, string> letter = n => { var c = n == "" ? '#' : char.ToUpper(n[0]); return char.IsLetter(c) ? c.ToString() : "#"; };

                Action search = delegate
                {
                    var term = q.Text.Trim(); var hits = StartMenu.Apps.Where(x => x.Name.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderBy(x => x.Name.StartsWith(term, StringComparison.CurrentCultureIgnoreCase) ? 0 : x.Name.IndexOf(" " + term, StringComparison.CurrentCultureIgnoreCase) >= 0 ? 1 : 2).Take(16).ToList();
                    if (hits.Count > 0) { var first = hits[0]; enter = delegate { OpenApp(first); }; head("Apps", null); var w = new WrapPanel(); foreach (var h in hits) w.Children.Add(tile(h)); body.Children.Add(w); }
                    var set = StartData.Settings.Where(x => x.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderBy(x => x.StartsWith(term, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1).Take(5).ToList();
                    if (set.Count > 0) { head("Settings", null); foreach (var x in set) { var n = x; Action go = delegate { StartData.OpenSetting(n); }; if (enter == null) enter = go; body.Children.Add(line(new Ico("gear", 20, t.Text, t.Accent), n, "", false, delegate { f.Shut(); go(); }, inner)); } }
                    if (found.Count > 0 && foundFor == term) { head("Documents", null); var w = new WrapPanel(); foreach (var x in found) w.Children.Add(file(x, Math.Floor(inner / 2))); body.Children.Add(w); }
                    Action web = delegate { AppTracker.LaunchSoon("https://www.google.com/search?q=" + Uri.EscapeDataString(term)); }; if (enter == null) enter = web; body.Children.Add(U.M(line(new Ico("globe", 20, t.Text, t.Accent), "Search the web for \u201C" + term + "\u201D", "", false, delegate { f.Shut(); web(); }, inner), 0, 14));
                };
                Action home = delegate
                {
                    var byId = StartMenu.Apps.GroupBy(x => x.Path).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase); var pins = (Store.S.StartPins != null ? Store.S.StartPins.Where(byId.ContainsKey).Select(p => byId[p]) : StartMenu.Apps.Where(x => AppTracker.PinOf(x) != null)).ToList();
                    if (pins.Count > 0) { head("Pinned", null); var w = new WrapPanel(); foreach (var p in pins) w.Children.Add(tile(p)); body.Children.Add(w); }
                    var fresh = demo ? new List<StartApp>() : StartMenu.Apps.Where(x => x.Added > DateTime.Now.AddDays(-7)).OrderByDescending(x => x.Added).Take(3).ToList(); var files = demo ? new List<RecentFile>() : StartData.Recent; double third = Math.Floor(inner / 3);
                    if (fresh.Count + files.Count > 0)
                    {
                        head("Recent", files.Count + fresh.Count > 6 ? link("Show all", "chevron-right", delegate { all = true; fill(); sv.ScrollToTop(); }) : null); var w = new WrapPanel(); foreach (var x in fresh) { var ap = x; var l = line(icon(ap, 32), ap.Name, "Recently added", false, delegate { f.Shut(); OpenApp(ap); }, third); menu(l, ap); w.Children.Add(l); } foreach (var x in files.Take(6 - fresh.Count)) w.Children.Add(file(x, third)); body.Children.Add(w);
                    }
                    bool grid = Store.S.StartView == "Grid"; Tap view = null; Func<string, MI> pick = n => Keep(It((grid ? "Grid" : "List") == n ? "check" : null, n, delegate { Store.S.StartView = n; Store.Save(); fill(); })); view = link("View: " + (grid ? "Grid" : "List"), "chevron-down", delegate { Over(f, new List<MI> { pick("List"), pick("Grid") }, 150, view); });
                    head(StartMenu.Ready ? "All" : "Loading apps\u2026", view); string last = null; WrapPanel cells = null;
                    var entries = StartMenu.Apps.Where(x => (x.Folder == "" || x.Loose) && !x.Hidden).Select(x => new KeyValuePair<string, StartApp>(x.Name, x)).Concat(StartMenu.Apps.Where(x => x.Folder != "" && !x.Hidden).Select(x => x.Folder).Distinct().Select(n => new KeyValuePair<string, StartApp>(n, null))).OrderBy(x => letter(x.Key) == "#" ? 0 : 1).ThenBy(x => x.Key, StringComparer.CurrentCultureIgnoreCase);
                    foreach (var e in entries)
                    {
                        var n = e.Key; var l = letter(n); if (l != last) { last = l; body.Children.Add(U.M(U.Tx(t, l, 12.5, true), 9, 12, 0, 6)); if (grid) { cells = new WrapPanel(); body.Children.Add(cells); } }
                        if (e.Value != null) { if (grid) cells.Children.Add(tile(e.Value)); else body.Children.Add(row(e.Value)); continue; }
                        bool open = opened.Contains(n); Action flip = delegate { if (!opened.Remove(n)) opened.Add(n); double y = sv.VerticalOffset; fill(); sv.UpdateLayout(); sv.ScrollToVerticalOffset(y); }; var fi = new Image { Source = Icons.App(Environment.GetFolderPath(Environment.SpecialFolder.Windows), false), Width = grid ? 34 : 26, Height = grid ? 34 : 26 }; RenderOptions.SetBitmapScalingMode(fi, BitmapScalingMode.HighQuality);
                        var inside = StartMenu.Apps.Where(x => x.Folder == n).ToList();
                        if (grid) { var tx = U.Tx(t, n, 11.5); tx.HorizontalAlignment = HorizontalAlignment.Center; tx.Margin = new Thickness(0, 8, 0, 0); cells.Children.Add(U.Named(new Tap(t, U.Col(fi, tx), flip) { Width = cell, Height = 84, Padding = new Thickness(5, 8, 5, 6), Rad = round, Bg = open ? C.B(t.Soft) : Brushes.Transparent }, n)); if (open) foreach (var x in inside) cells.Children.Add(tile(x)); }
                        else { var fr = line(fi, n, inside.Any(x => x.New) ? "New" : "", true, flip, inner); var ch = new Ico(open ? "chevron-up" : "chevron-down", 12, t.Muted); DockPanel.SetDock(ch, Dock.Right); ((DockPanel)fr.Content).Children.Insert(0, ch); body.Children.Add(fr); if (open) foreach (var x in inside) body.Children.Add(U.M((FrameworkElement)row(x), 26, 0)); }
                    }
                };
                fill = delegate
                {
                    seen = StartMenu.Apps.Count + StartData.Sign; body.Children.Clear(); waiting.Clear(); enter = null; if (q.Text.Trim() != "") { search(); return; }
                    if (all) { head("Recent", link("Back", "chevron-left", delegate { all = false; fill(); sv.ScrollToTop(); })); foreach (var x in StartMenu.Apps.Where(x => x.Added > DateTime.Now.AddDays(-7)).OrderByDescending(x => x.Added)) { var ap = x; var l = line(icon(ap, 32), ap.Name, "Recently added", false, delegate { f.Shut(); OpenApp(ap); }, inner); menu(l, ap); body.Children.Add(l); } foreach (var x in StartData.Recent) body.Children.Add(file(x, inner)); return; }
                    home();
                };
                var pause = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) }; pause.Tick += delegate { pause.Stop(); var term = q.Text.Trim(); if (term.Length < 2 || demo) return; int n = ++asked; ThreadPool.QueueUserWorkItem(delegate { var l = StartData.Find(term); App.Ui(delegate { if (n != asked || f.Gone || q.Text.Trim() != term) return; found = l; foundFor = term; if (l.Count > 0) fill(); }); }); }; f.Closed += delegate { pause.Stop(); };
                q.TextChanged += delegate { fill(); sv.ScrollToTop(); pause.Stop(); pause.Start(); }; q.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter && enter != null) { var go = enter; f.Shut(); go(); } }; f.ContentRendered += delegate { q.Focus(); };
                f.Tick = delegate { if (seen != StartMenu.Apps.Count + StartData.Sign && Popped == null) { double y = sv.VerticalOffset; fill(); sv.UpdateLayout(); sv.ScrollToVerticalOffset(y); } foreach (var w in waiting) if (w.Key.Source == null) w.Key.Source = w.Value.Icon; }; fill(); return s;
            }, false, false, null, false, 0);
        }
    }
}
