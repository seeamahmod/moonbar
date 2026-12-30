// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Moonbar
{
    public class AppItem
    {
        public string Key = "", Name = "", Exe = "", Aumid = "", Command = ""; public IntPtr Last; public Pin Pin; public ImageSource Icon;
        public List<IntPtr> Wins = new List<IntPtr>(); public bool Active, Alert; public string Badge = ""; public ImageSource Overlay;
        public bool Running { get { return Wins.Count > 0; } }
    }
    class WinInfo { public string Key, Exe, Aumid, Own = ""; public DateTime Seen; }
    public class StartApp { public string Name, Path, Folder = ""; public DateTime Added; public bool New, Hidden, Loose; public ImageSource Icon; }

    static class AppTracker
    {
        public static List<AppItem> Items = new List<AppItem>(); public static IntPtr Foreground; public static string ForegroundName = "Desktop";
        static readonly Dictionary<IntPtr, WinInfo> cache = new Dictionary<IntPtr, WinInfo>(); static readonly HashSet<IntPtr> alerts = new HashSet<IntPtr>();
        static readonly List<string> order = new List<string>(); static readonly Dictionary<string, string> names = new Dictionary<string, string>();
        static N.WinEventProc hook; static DispatcherTimer debounce, slow; static uint me; static string sig = "";

        public static void Start()
        {
            me = (uint)Process.GetCurrentProcess().Id;
            debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) }; debounce.Tick += delegate { debounce.Stop(); Refresh(); };
            slow = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3000) }; slow.Tick += delegate { Refresh(); }; slow.Start();
            hook = delegate(IntPtr hk, uint ev, IntPtr h, int obj, int child, uint t, uint tm)
            {
                if (obj != 0 && ev != 3) return;
                if (ev == 3) { alerts.Remove(h); }
                if (!debounce.IsEnabled) debounce.Start();
            };
            N.SetWinEventHook(3, 3, IntPtr.Zero, hook, 0, 0, 2); N.SetWinEventHook(0x16, 0x17, IntPtr.Zero, hook, 0, 0, 2); N.SetWinEventHook(0x8001, 0x8003, IntPtr.Zero, hook, 0, 0, 2);
            if (Store.S.PinsFrom < 3) ImportPins();
            Refresh();
        }
        public static void Flash(IntPtr h) { if (h != N.GetForegroundWindow()) { alerts.Add(h); Refresh(); } }

        static bool IsAppWindow(IntPtr h)
        {
            if (!N.IsWindowVisible(h)) return false; int ex = N.GetWindowLong(h, -20);
            if ((ex & 0x80) != 0 && (ex & 0x40000) == 0) return false;
            if (N.GetWindow(h, 4) != IntPtr.Zero && (ex & 0x40000) == 0) return false;
            int cl; if (N.DwmGetWindowAttribute(h, 14, out cl, 4) == 0 && cl != 0) return false;
            var c = N.Class(h); if (c == "Progman" || c == "WorkerW" || c == "Windows.UI.Core.CoreWindow") return false;
            return N.Title(h) != "";
        }
        static WinInfo Info(IntPtr h)
        {
            WinInfo i; if (cache.TryGetValue(h, out i) && (i.Own != "" || (i.Seen != DateTime.MinValue && (DateTime.UtcNow - i.Seen).TotalSeconds > 8))) return i; var seen = i == null ? DateTime.UtcNow : i.Seen; // a new window may still be about to say what it belongs to
            uint pid; N.GetWindowThreadProcessId(h, out pid); var exe = N.ProcessPath(pid); string au = "", key;
            if (exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) au = N.WindowAumid(h); else au = N.ProcessAumid(pid);
            var own = N.WindowAumid(h); key = own != "" ? own.ToLowerInvariant() : au != "" ? au.ToLowerInvariant() : exe.ToLowerInvariant(); if (key == "") key = "pid" + pid;
            if (au == "" && exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) return new WinInfo { Key = key + h, Exe = exe, Aumid = au }; // a Store app still opening; ask again next time
            return cache[h] = new WinInfo { Key = key, Exe = exe, Aumid = au, Own = own, Seen = seen };
        }
        static readonly Dictionary<string, string> pinIds = new Dictionary<string, string>();
        /// The id a pin carries, if it has one of its own.
        static string PinId(Pin p)
        {
            string s, at = p.Launch ?? ""; if (!at.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return (p.Aumid ?? "").StartsWith("{") || (p.Aumid ?? "").Contains("\\") ? "" : p.Aumid ?? ""; return pinIds.TryGetValue(at, out s) ? s : pinIds[at] = ShellApps.LinkId(at);
        }
        static bool Match(Pin p, WinInfo w)
        {
            if (!string.IsNullOrEmpty(p.Aumid) && (string.Equals(p.Aumid, w.Aumid, StringComparison.OrdinalIgnoreCase) || string.Equals(p.Aumid, w.Own, StringComparison.OrdinalIgnoreCase))) return true;
            if (w.Own != "") { var id = PinId(p); if (id != "") return string.Equals(id, w.Own, StringComparison.OrdinalIgnoreCase); } // a web app or a second browser profile gets an icon of its own, as in Windows
            if (string.IsNullOrEmpty(p.Exe) || w.Exe == "") return false;
            if (string.Equals(p.Exe, w.Exe, StringComparison.OrdinalIgnoreCase)) return true;
            // Updater-style shortcuts (Discord, Figma...) point at a folder above versioned copies of the exe.
            return p.Exe.StartsWith("*") && w.Exe.StartsWith(Path.GetDirectoryName(p.Exe.Substring(1)), StringComparison.OrdinalIgnoreCase) && string.Equals(Path.GetFileName(p.Exe.Substring(1)), Path.GetFileName(w.Exe), StringComparison.OrdinalIgnoreCase);
        }
        static string NameOf(WinInfo w, IntPtr h)
        {
            string n; if (names.TryGetValue(w.Key, out n)) return n; if (w.Own != "") { var o = StartMenu.Apps.FirstOrDefault(a => string.Equals(a.Path, w.Own, StringComparison.OrdinalIgnoreCase)); if (o != null) return names[w.Key] = o.Name; n = N.WindowText(h, 4); if (n != "" && !n.StartsWith("@")) return names[w.Key] = n; if (!StartMenu.Ready) return N.Title(h); }
            if (w.Aumid != "") { var s = StartMenu.Apps.FirstOrDefault(a => string.Equals(a.Path, w.Aumid, StringComparison.OrdinalIgnoreCase)); if (s != null) return names[w.Key] = s.Name; if (!StartMenu.Ready) return N.Title(h); }
            try { n = FileVersionInfo.GetVersionInfo(w.Exe).FileDescription; } catch { }
            if (string.IsNullOrWhiteSpace(n)) n = w.Exe != "" ? Path.GetFileNameWithoutExtension(w.Exe) : N.Title(h);
            return names[w.Key] = n.Trim();
        }

        public static void Refresh()
        {
            var wins = new List<IntPtr>(); N.EnumWindows(delegate(IntPtr h, IntPtr l) { if (IsAppWindow(h)) { uint pid; N.GetWindowThreadProcessId(h, out pid); if (pid != me) wins.Add(h); } return true; }, IntPtr.Zero);
            foreach (var k in cache.Keys.Where(k => !N.IsWindow(k)).ToList()) { cache.Remove(k); alerts.Remove(k); }
            var fg = N.GetForegroundWindow(); uint fp; N.GetWindowThreadProcessId(fg, out fp); if (fp != me) { Foreground = fg; for (var f = fg; f != IntPtr.Zero; f = N.GetWindow(f, 4)) if (wins.Contains(f)) { Foreground = f; break; } } // a dialog counts as its window
            var items = new List<AppItem>();
            foreach (var p in Store.S.Pins) items.Add(new AppItem { Key = "pin:" + p.Launch, Name = p.Name, Exe = p.Exe ?? "", Aumid = p.Aumid ?? "", Pin = p, Icon = Icons.App(Program(p.Launch), false), Badge = Badges.Of(p.Aumid) });
            var loose = new List<AppItem>();
            foreach (var h in wins)
            {
                var w = Info(h); var it = items.FirstOrDefault(x => Match(x.Pin, w)) ?? loose.FirstOrDefault(x => x.Key == w.Key);
                if (it == null) { loose.Add(it = new AppItem { Key = w.Key, Name = NameOf(w, h), Exe = w.Exe, Aumid = w.Aumid, Icon = Icons.App(w.Aumid != "" ? "shell:AppsFolder\\" + w.Aumid : w.Exe, false) ?? Icons.App(w.Exe, false) }); if (w.Own != "" && !string.Equals(w.Own, w.Aumid, StringComparison.OrdinalIgnoreCase)) Own(it, w, h); if (w.Aumid == "" && !Icons.Has(w.Exe)) it.Icon = Icons.OfWindow(h) ?? it.Icon; }
                if (it.Wins.Count == 0) it.Last = h; it.Wins.Add(h); if (h == Foreground) it.Active = true; if (alerts.Contains(h)) it.Alert = true; if (it.Badge == "") it.Badge = Badges.Of(w.Aumid); if (it.Overlay == null && Store.S.Badges) it.Overlay = Tray.Overlay(h);
            }
            foreach (var l in loose) if (!order.Contains(l.Key)) order.Add(l.Key);
            order.RemoveAll(k => loose.All(l => l.Key != k));
            if (!Store.S.PinnedOnly) items.AddRange(loose.OrderBy(l => order.IndexOf(l.Key)));
            foreach (var i in items) i.Wins.Sort((a, b) => a.ToInt64().CompareTo(b.ToInt64()));
            if (Store.S.AppOrder.Count > 0) items = items.OrderBy(i => { int x = Store.S.AppOrder.IndexOf(i.Key); return x < 0 ? int.MaxValue : x; }).ToList();
            if (Demo.On) items = Demo.Pick(items);
            Items = items; var act = items.FirstOrDefault(i => i.Active); ForegroundName = act != null ? act.Name : "Desktop";
            Borders.Update(wins);
            var s = string.Join(";", items.Select(i => i.Key + i.Name + string.Join(",", i.Wins) + i.Active + i.Alert + i.Badge + (i.Overlay == null ? 0 : i.Overlay.GetHashCode()) + (i.Icon != null) + (Theme.Cur.Retro && i.Wins.Count > 0 ? N.Title(i.Wins[0]) : "")).ToArray());
            if (s != sig) { sig = s; App.AppsChanged(); } Peek.Sync();
        }

        /// A window with an id of its own is listed under it, with its own picture and its own way to start.
        static void Own(AppItem it, WinInfo w, IntPtr h)
        {
            var s = StartMenu.Apps.FirstOrDefault(a => string.Equals(a.Path, w.Own, StringComparison.OrdinalIgnoreCase)); if (s != null) { it.Aumid = s.Path; it.Icon = Icons.App("shell:AppsFolder\\" + s.Path, false) ?? it.Icon; return; }
            var c = N.WindowText(h, 2); if (c != "") { it.Aumid = w.Own; it.Command = c.StartsWith("\"") ? c : "\"" + (c.IndexOf(".exe ", StringComparison.OrdinalIgnoreCase) > 0 ? c.Insert(c.IndexOf(".exe ", StringComparison.OrdinalIgnoreCase) + 4, "\"") : c + "\""); it.Icon = Icons.OfWindow(h) ?? it.Icon; }
        }
        /// The program in a line such as "C:\\x.exe" --profile; anything else stays as it is.
        static string Program(string line) { int e = line != null && line.StartsWith("\"") ? line.IndexOf('"', 1) : -1; return e < 0 ? line : line.Substring(1, e - 1); }

        public static void Activate(IntPtr h)
        {
            if (N.IsIconic(h)) N.ShowWindowAsync(h, 9); else if (!N.IsWindowEnabled(h)) { var p = N.GetLastActivePopup(h); if (p != IntPtr.Zero && N.IsWindowVisible(p)) h = p; } // a dialog is waiting for an answer
            if (!N.SetForegroundWindow(h)) { N.Keys(0xE8); N.SetForegroundWindow(h); }
        }
        /// The same request the window's own close button makes.
        public static void Close(IntPtr h) { N.PostMessage(h, 0x112, (IntPtr)0xF060, IntPtr.Zero); }
        public static void Minimize(IntPtr h) { if ((N.GetWindowLong(h, -16) & 0x20000) != 0) N.ShowWindowAsync(h, 6); }
        /// What a click on an app's icon does, as on the Windows taskbar. Returns true when its windows should be shown to choose from.
        public static bool Click(AppItem i, bool shift, bool ctrl)
        {
            var w = i.Wins; if (shift && ctrl) { NewAdmin(i); return false; } if (shift || w.Count == 0) { LaunchSoon(LaunchPath(i)); return false; }
            if (w.Count == 1) { if (w[0] == Foreground && !N.IsIconic(w[0])) Minimize(w[0]); else Activate(w[0]); return false; }
            if (ctrl) { int at = w.IndexOf(Foreground); Activate(at < 0 ? (w.Contains(i.Last) ? i.Last : w[0]) : w[(at + 1) % w.Count]); return false; } return true;
        }
        /// A new window of the app with administrator rights, after Windows asks.
        public static void NewAdmin(AppItem i) { var p = LaunchPath(i); if (p.StartsWith("\"") || File.Exists(p)) { Admin(p); return; } var id = Ids(i).FirstOrDefault() ?? ""; ShellApps.Side(delegate { if (ShellApps.Verbs(id).Contains("runas")) ShellApps.Do(id, "runas"); else Launch(p); }); }
        /// The names Windows may keep this app's list under, likeliest first.
        public static List<string> Ids(AppItem i)
        {
            var l = new List<string>(); var exe = (i.Exe ?? "").TrimStart('*'); if (exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)) return new List<string> { "Microsoft.Windows.Explorer" };
            if (i.Running) l.Add(N.WindowAumid(i.Wins[0])); l.Add(i.Aumid); if (i.Pin != null && (i.Pin.Launch ?? "").EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) l.Add(ShellApps.LinkId(i.Pin.Launch));
            if (exe != "") l.AddRange(StartMenu.Apps.Where(a => string.Equals(a.Path, exe, StringComparison.OrdinalIgnoreCase) || string.Equals(KnownExe(a.Path), exe, StringComparison.OrdinalIgnoreCase)).Select(a => a.Path)); l.AddRange(StartMenu.Apps.Where(a => a.Name == i.Name).Select(a => a.Path)); l.Add(exe);
            return l.Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        [DllImport("user32")] static extern bool EndTask(IntPtr h, bool off, bool force);
        [DllImport("user32")] static extern short CascadeWindows(IntPtr p, int how, IntPtr r, int n, IntPtr[] l);
        [DllImport("user32")] static extern short TileWindows(IntPtr p, int how, IntPtr r, int n, IntPtr[] l);
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern bool SHObjectProperties(IntPtr h, int kind, string path, string page);
        /// Windows offers this only when it is switched on in its developer settings.
        public static bool CanEnd { get { try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings")) return k != null && (k.GetValue("TaskbarEndTask") as int? ?? 0) == 1; } catch { return false; } } }
        public static void End(List<IntPtr> wins) { ShellApps.Side(delegate { foreach (var w in wins) EndTask(w, false, true); }); }
        /// 0 cascades, 1 stacks and 2 sets side by side.
        public static void Lay(List<IntPtr> wins, int how) { var l = wins.ToArray(); ShellApps.Side(delegate { foreach (var w in l) if (N.IsIconic(w) || N.IsZoomed(w)) N.ShowWindowAsync(w, 9); Thread.Sleep(120); if (how == 0) CascadeWindows(IntPtr.Zero, 0, IntPtr.Zero, l.Length, l); else TileWindows(IntPtr.Zero, how == 1 ? 1 : 0, IntPtr.Zero, l.Length, l); }); }
        public static void Properties(string path) { SHObjectProperties(IntPtr.Zero, 2, path, null); }
        public static void Admin(string path) { ShellApps.Side(delegate { try { var exe = Program(path); Process.Start(new ProcessStartInfo(exe, exe == path ? "" : path.Substring(exe.Length + 2)) { UseShellExecute = true, Verb = "runas" }); } catch (System.ComponentModel.Win32Exception) { } }); } // the person said no
        public static string LaunchPath(AppItem i) { return i.Pin != null ? i.Pin.Launch : i.Command != "" ? i.Command : i.Aumid != "" ? "shell:AppsFolder\\" + i.Aumid : i.Exe; }
        /// Starts an app without holding up the bar: Windows can take a second or more over it.
        public static void LaunchSoon(string path) { var t = new System.Threading.Thread(() => Launch(path)) { IsBackground = true }; t.SetApartmentState(System.Threading.ApartmentState.STA); t.Start(); }
        public static bool Launch(string path, string args = "")
        {
            try
            {
                var exe = Program(path); if (exe != path) { args = path.Substring(exe.Length + 2).Trim() + (args == "" ? "" : " " + args); path = exe; }
                if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) Process.Start("explorer.exe", path);
                else
                {
                    var psi = new ProcessStartInfo(path, args) { UseShellExecute = true };
                    if (File.Exists(path) && !path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) psi.WorkingDirectory = Path.GetDirectoryName(path);
                    Process.Start(psi);
                }
                return true;
            }
            catch (Exception e) { Store.Log("launch " + path + ": " + e.Message); return false; }
        }

        public static void TogglePin(AppItem i)
        {
            if (i.Pin != null) Store.S.Pins.Remove(i.Pin);
            else Store.S.Pins.Add(new Pin { Name = i.Name, Launch = LaunchPath(i), Exe = i.Aumid != "" ? "" : i.Exe, Aumid = i.Aumid });
            int at = Store.S.AppOrder.IndexOf(i.Key); if (at >= 0) Store.S.AppOrder[at] = i.Pin == null ? "pin:" + Store.S.Pins.Last().Launch : (i.Wins.Count > 0 ? Info(i.Wins[0]).Key : i.Key);
            Store.Save(); Refresh();
        }
        /// Puts the icons in this order, pinned or not, and remembers it.
        public static void Arrange(List<string> keys)
        {
            Store.S.AppOrder = keys; Store.S.Pins = Store.S.Pins.OrderBy(p => { int x = keys.IndexOf("pin:" + p.Launch); return x < 0 ? int.MaxValue : x; }).ToList(); Store.Save(); Refresh(); App.AppsChanged();
        }
        public static Pin PinOf(StartApp a) { var exe = KnownExe(a.Path); return Store.S.Pins.FirstOrDefault(p => string.Equals(p.Aumid, a.Path, StringComparison.OrdinalIgnoreCase) || (exe != "" && string.Equals((p.Exe ?? "").TrimStart('*'), exe, StringComparison.OrdinalIgnoreCase)) || p.Name == a.Name); }
        public static void PinApp(StartApp a)
        {
            if (Store.S.Pins.Any(p => p.Name == a.Name)) return;
            Store.S.Pins.Add(new Pin { Name = a.Name, Launch = "shell:AppsFolder\\" + a.Path, Exe = File.Exists(a.Path) ? a.Path : KnownExe(a.Path), Aumid = a.Path }); Store.Save(); Refresh();
        }
        public static string KnownExe(string aumid)
        {   // AppsFolder writes desktop apps as {known-folder-guid}\path
            if (!aumid.StartsWith("{")) return ""; int e = aumid.IndexOf('}'); Guid g; if (e < 0 || !Guid.TryParse(aumid.Substring(0, e + 1), out g)) return "";
            IntPtr p; if (SHGetKnownFolderPath(ref g, 0, IntPtr.Zero, out p) != 0) return ""; return DeviceTheme.Take(p) + aumid.Substring(e + 1);
        }
        [DllImport("shell32")] static extern int SHGetKnownFolderPath(ref Guid g, int f, IntPtr t, out IntPtr p);
        public static void Move(AppItem i, int by)
        {
            var l = Items.Select(x => x.Key).ToList(); int a = l.IndexOf(i.Key), b = a + by; if (a < 0 || b < 0 || b >= l.Count) return;
            l.RemoveAt(a); l.Insert(b, i.Key); Arrange(l);
        }

        /// Puts the bar's pins in line with the ones on the Windows taskbar, same order. Pins added in Moonbar stay, at the end.
        public static void ImportPins()
        {
            try
            {
                var had = Store.S.Pins; var now = new List<Pin>(); dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                foreach (var w in WindowsPins())
                {
                    string name = w.Key, at = w.Value; bool link = at.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase); if (link ? !File.Exists(at) : !Installed(at)) continue; // Windows keeps the pins of apps that were removed
                    var old = had.FirstOrDefault(p => link ? string.Equals(p.Launch, at, StringComparison.OrdinalIgnoreCase) : string.Equals(p.Aumid, at, StringComparison.OrdinalIgnoreCase));
                    now.Add(old ?? (link ? FromLink(sh, at) : new Pin { Name = name, Launch = "shell:AppsFolder\\" + at, Exe = KnownExe(at), Aumid = at }));
                }
                now.AddRange(had.Where(p => !now.Contains(p) && (string.IsNullOrEmpty(p.Aumid) || Installed(p.Aumid))));
                if (now.Count == 0) { var ex = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"); now.Add(new Pin { Name = "File Explorer", Launch = ex, Exe = ex, Aumid = "" }); }
                Store.S.Pins = now;
            }
            catch (Exception e) { Store.Log(e); }
            Store.S.PinsImported = true; Store.S.PinsFrom = 3; Store.Save();
        }
        static bool Installed(string aumid) { Guid iid = typeof(IShellItemImageFactory).GUID; IShellItemImageFactory f; if (N.SHCreateItemFromParsingName("shell:AppsFolder\\" + aumid, IntPtr.Zero, ref iid, out f) != 0) return false; Marshal.ReleaseComObject(f); return true; }
        static Pin FromLink(dynamic sh, string f)
        {
            dynamic l = sh.CreateShortcut(f); string target = l.TargetPath, args = l.Arguments ?? "", exe = target ?? "", name = Path.GetFileNameWithoutExtension(f); int ps = args.IndexOf("--processStart", StringComparison.OrdinalIgnoreCase);
            if (ps >= 0) exe = "*" + Path.Combine(Path.GetDirectoryName(target), args.Substring(ps + 14).Trim(' ', '"', '=').Split(' ')[0].Trim('"'));
            else if (name == "Figma" || File.Exists(Path.Combine(Path.GetDirectoryName(target + "x") ?? "", "Update.exe"))) exe = "*" + target;
            if (name == "File Explorer" && string.IsNullOrEmpty(target)) exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            return new Pin { Name = name, Launch = f, Exe = exe, Aumid = "" };
        }
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHGetNameFromIDList(IntPtr p, uint kind, out IntPtr s);
        static string IdName(IntPtr p, uint kind) { IntPtr s; return SHGetNameFromIDList(p, kind, out s) == 0 ? DeviceTheme.Take(s) : ""; }
        /// Name and location of each Windows pin, in order: a shortcut file, or a Store app's id.
        static List<KeyValuePair<string, string>> WindowsPins()
        {
            var l = new List<KeyValuePair<string, string>>(); byte[] b; using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband")) b = k == null ? null : k.GetValue("Favorites") as byte[];
            for (int i = 0; b != null && i + 5 < b.Length && b[i] != 0xFF; ) // each entry: a zero byte, a length, then the shell's own item id
            {
                int n = BitConverter.ToInt32(b, i + 1); if (n <= 0 || i + 5 + n > b.Length) break; var p = Marshal.AllocHGlobal(n + 2); Marshal.Copy(b, i + 5, p, n); Marshal.WriteInt16(p, n, 0);
                string name = IdName(p, 0), at = IdName(p, 0x80028000); Marshal.FreeHGlobal(p); if (name != "" && at != "") l.Add(new KeyValuePair<string, string>(name, at)); i += 5 + n;
            }
            if (l.Count > 0) return l; var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*.lnk").OrderBy(f => File.GetCreationTimeUtc(f))) l.Add(new KeyValuePair<string, string>(Path.GetFileNameWithoutExtension(f), f)); return l;
        }
    }

    static class StartMenu
    {
        public static List<StartApp> Apps = new List<StartApp>(); public static bool Ready; static bool loading;
        public static void Load()
        {
            if (loading) return; loading = true;
            var t = new Thread(delegate()
            {
                var l = new List<StartApp>();
                try
                {
                    dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic items = sh.NameSpace("shell:AppsFolder").Items();
                    foreach (dynamic i in items) { string n = i.Name, p = i.Path; if (!string.IsNullOrEmpty(n) && !p.StartsWith("http", StringComparison.OrdinalIgnoreCase) && n.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) < 0) l.Add(new StartApp { Name = n, Path = p }); }
                }
                catch (Exception e) { Store.Log(e); }
                l = l.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                if (Demo.On) l = Demo.Listed(l);
                var old = Apps.GroupBy(a => a.Path).ToDictionary(g => g.Key, g => g.First().Icon); foreach (var a in l) { ImageSource had; if (old.TryGetValue(a.Path, out had)) a.Icon = had; } if (!Ready && !Demo.On) App.Ui(delegate { Apps = l; Ready = true; AppTracker.Refresh(); App.Changed(); }); // names first, the extras a moment later
                if (!Demo.On) try { var w = Stopwatch.StartNew(); bool first = StartData.Sign == ""; StartData.Read(l); if (first) Store.Log("start list: " + l.Count + " apps, extras in " + w.ElapsedMilliseconds + " ms"); } catch (Exception e) { Store.Log(e); }
                App.Ui(delegate { Apps = l; Ready = true; AppTracker.Refresh(); App.Changed(); });
                foreach (var a in l.Where(x => x.Icon == null).ToList()) { var s = a; var ic = Icons.Load("shell:AppsFolder\\" + a.Path, 48); App.Ui(delegate { s.Icon = ic; }); }
                App.Ui(delegate { loading = false; });
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start();
        }
    }

    static class Icons
    {
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern uint ExtractIconEx(string f, int i, IntPtr a, IntPtr b, uint n);
        [DllImport("user32")] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, int f, int ms, out IntPtr r);
        [DllImport("user32")] static extern IntPtr GetClassLongPtr(IntPtr h, int i);
        static readonly Dictionary<string, bool> own = new Dictionary<string, bool>(); static readonly Dictionary<IntPtr, ImageSource> windows = new Dictionary<IntPtr, ImageSource>(); static readonly Dictionary<string, int> missed = new Dictionary<string, int>();
        /// Whether this program carries an icon of its own.
        public static bool Has(string exe) { bool b; if (own.TryGetValue(exe, out b)) return b; return own[exe] = exe == "" || !File.Exists(exe) || ExtractIconEx(exe, -1, IntPtr.Zero, IntPtr.Zero, 0) > 0; }
        /// The icon a window shows for itself, for programs that have none in their file.
        public static ImageSource OfWindow(IntPtr h)
        {
            ImageSource s; if (windows.TryGetValue(h, out s)) return s; IntPtr i; SendMessageTimeout(h, 0x7F, (IntPtr)1, IntPtr.Zero, 2, 100, out i); if (i == IntPtr.Zero) i = GetClassLongPtr(h, -14); if (i == IntPtr.Zero) return null;
            try { var b = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(i, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); b.Freeze(); return windows[h] = b; } catch { return null; }
        }
        static readonly Dictionary<string, ImageSource> apps = new Dictionary<string, ImageSource>();
        public static ImageSource App(string path, bool small)
        {
            ImageSource s; if (string.IsNullOrEmpty(path)) return null; if (apps.TryGetValue(path, out s)) return s;
            int at; if (missed.TryGetValue(path, out at) && Environment.TickCount - at < 5000) return null; s = Load(path, 128); if (s == null) missed[path] = Environment.TickCount; else apps[path] = s; return s; // an icon that was not ready is asked for again
        }
        public static ImageSource Load(string path, int size)
        {
            IntPtr hb = IntPtr.Zero;
            try
            {
                if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                {   // a shortcut's own icon carries an arrow; prefer its target
                    dynamic l = ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"))).CreateShortcut(path); string t = l.TargetPath, ic = l.IconLocation ?? "";
                    string icf = Environment.ExpandEnvironmentVariables(ic.Split(',')[0]);
                    if (Path.GetFileName(path) == "File Explorer.lnk") path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                    else if (icf.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) && File.Exists(icf)) { var ico = BitmapFrame.Create(new Uri(icf), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); var best = ico.Decoder.Frames.OrderByDescending(f => f.PixelWidth).First(); best.Freeze(); return best; }
                    else if (icf.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(icf)) path = icf;
                    else if (!string.IsNullOrEmpty(t) && File.Exists(t)) path = t;
                }
                Guid iid = typeof(IShellItemImageFactory).GUID; IShellItemImageFactory f2;
                if (N.SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out f2) != 0) return null;
                int hr = f2.GetImage(new SIZE { cx = size, cy = size }, 4, out hb); Marshal.ReleaseComObject(f2); if (hr != 0) return null;
                var bi = new BITMAPINFO { biSize = 40, biWidth = size, biHeight = -size, biPlanes = 1, biBitCount = 32 }; var px = new byte[size * size * 4];
                IntPtr dc = N.GetDC(IntPtr.Zero); N.GetDIBits(dc, hb, 0, size, px, ref bi, 0); N.ReleaseDC(IntPtr.Zero, dc);
                bool alpha = false; for (int i = 3; i < px.Length && !alpha; i += 4) alpha = px[i] != 0;
                if (!alpha) for (int i = 3; i < px.Length; i += 4) px[i] = 255;
                var b = BitmapSource.Create(size, size, 96, 96, PixelFormats.Pbgra32, null, px, size * 4); b.Freeze(); return b;
            }
            catch (Exception) { return null; }
            finally { if (hb != IntPtr.Zero) N.DeleteObject(hb); }
        }
    }
}
