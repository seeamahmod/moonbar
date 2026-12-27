// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Moonbar
{
    public class Todo { public string Text { get; set; } public bool Done { get; set; } }
    public class Pin { public string Name { get; set; } public string Launch { get; set; } public string Exe { get; set; } public string Aumid { get; set; } }

    /// What the PC looked like before Moonbar changed it.
    public class Original
    {
        public bool Saved { get; set; }
        public Dictionary<string, string> Registry { get; set; }
    }

    public class Settings
    {
        public string Theme { get; set; }
        public string Accent { get; set; }          // "" = the theme's own
        public double Glass { get; set; }           // 0 clear .. 0.5 theme .. 1 tinted
        public double Scale { get; set; }
        /// Menus, panels and the Mac menu bar: the Small size is for the bar only, text here stays at 13 or more.
        public double PanelScale() { return Math.Max(1, Scale); }
        public double DockScale { get; set; }    // set by dragging the Dock's divider; 0 follows Scale
        public bool Top { get; set; }
        public bool AllMonitors { get; set; }
        public bool Magnify { get; set; }
        public bool LiveGlass { get; set; }
        public bool WinKey { get; set; }
        public bool Autostart { get; set; }
        public bool ThemeMode { get; set; }         // light/dark mode + accent colour follow the theme
        public bool DesktopMenu { get; set; }       // themed right-click menu on the desktop
        public bool ThemeBorders { get; set; }
        public List<string> Order { get; set; }     // bar items, left to right
        public List<string> Hidden { get; set; }    // bar items switched off
        public List<string> Widgets { get; set; }       // side panel, top to bottom
        public List<string> WidgetsHidden { get; set; }
        public bool ShowStart { get; set; }
        public bool ShowSearch { get; set; }
        public bool ShowDate { get; set; }
        public bool Badges { get; set; }        // unread counts on app icons
        public bool PinnedOnly { get; set; }
        public bool Hour24 { get; set; }
        public bool Fahrenheit { get; set; }
        public string Place { get; set; }
        public double Lat { get; set; }
        public double Lon { get; set; }
        public List<string> AppOrder { get; set; }    // app icons as dragged into place
        public List<string> TrayOrder { get; set; }
        public List<string> TrayCalls { get; set; }   // how each app wants to hear about clicks on its tray icon
        public List<string> TrayShown { get; set; }   // tray icons dragged onto the bar, or behind the arrow; the rest follow Windows
        public List<string> TrayHidden { get; set; }
        public bool PinsImported { get; set; }
        public int PinsFrom { get; set; }       // 3 = read from Windows' own list, Store apps included
        public List<Pin> Pins { get; set; }
        public List<string> StartPins { get; set; }  // null until read from Windows' own Start
        public string StartView { get; set; }
        public List<Todo> Todos { get; set; }
        public Original Original { get; set; }

        public static readonly string[] AllItems = { "disk", "memory", "cpu", "net", "media", "apps", "tray", "weather", "status", "clock", "panel" };
        public static readonly string[] AllWidgets = { "tray", "calendar", "weather", "media", "stats", "todo", "timer" };
        public bool Shows(string id) { return !Hidden.Contains(id); }
        public void Repair()
        {
            if (AppOrder == null) AppOrder = new List<string>(); if (TrayOrder == null) TrayOrder = new List<string>(); if (TrayCalls == null) TrayCalls = new List<string>(); if (TrayShown == null) TrayShown = new List<string>(); if (TrayHidden == null) TrayHidden = new List<string>(); if (Pins == null) Pins = new List<Pin>(); if (Todos == null) Todos = new List<Todo>(); if (Original == null) Original = new Original(); if (Hidden == null) Hidden = new List<string>(); if (Order == null) Order = new List<string>();
            if (Widgets != null && Widgets.Count > 0 && !Widgets.Contains("tray")) Widgets.Insert(0, "tray"); // settings from before tray icons
            Order = Order.Where(o => AllItems.Contains(o)).Distinct().ToList(); foreach (var a in AllItems) if (!Order.Contains(a)) Order.Add(a);
            if (Widgets == null) Widgets = new List<string>(); if (WidgetsHidden == null) WidgetsHidden = new List<string>(); Widgets = Widgets.Where(o => AllWidgets.Contains(o)).Distinct().ToList(); foreach (var a in AllWidgets) if (!Widgets.Contains(a)) Widgets.Add(a);
        }

        public Settings()
        {
            Theme = "glass-dark"; Accent = ""; Glass = 0.5; Scale = 1; AllMonitors = true; Magnify = LiveGlass = true; WinKey = true; Autostart = true;
            ThemeMode = true; DesktopMenu = true; ThemeBorders = true;
            ShowStart = ShowSearch = ShowDate = Badges = true; Order = AllItems.ToList(); Hidden = new List<string> { "disk" }; Widgets = AllWidgets.ToList(); WidgetsHidden = new List<string>();
            Hour24 = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains("H");
            AppOrder = new List<string>(); TrayOrder = new List<string>(); TrayShown = new List<string>(); TrayCalls = new List<string>(); TrayHidden = new List<string>(); Place = ""; Pins = new List<Pin>(); Todos = new List<Todo>(); Original = new Original();
        }
    }

    static class Store
    {
        /// Settings live beside the program, so nothing grows on the Windows drive.
        public static readonly string Dir = Pick();
        static string Pick()
        {
            var own = Path.Combine(Path.GetDirectoryName(App.Exe), "data");
            try { Directory.CreateDirectory(own); var t = Path.Combine(own, ".write"); File.WriteAllText(t, ""); File.Delete(t); return own; }
            catch { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Moonbar"); }
        }
        public static Settings S = new Settings(); public static bool First;
        static string FileName { get { return Path.Combine(Dir, "settings.json"); } }

        public static void Load()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in new[] { FileName, FileName + ".bak" })
                try
                {
                    if (!File.Exists(f)) continue;
                    var s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(f));
                    if (s == null) continue;
                    s.Repair(); S = s; return;
                }
                catch (Exception e) { Log(e); }
            First = !File.Exists(FileName);
        }
        public static void Save()
        {
            if (App.Preview) return;
            try
            {
                var t = FileName + ".tmp"; File.WriteAllText(t, new JavaScriptSerializer().Serialize(S));
                if (File.Exists(FileName)) File.Replace(t, FileName, FileName + ".bak"); else File.Move(t, FileName);
            }
            catch (Exception e) { Log(e); }
        }
        public static void Log(object o)
        {
            try
            {
                Directory.CreateDirectory(Dir); var f = Path.Combine(Dir, "log.txt");
                if (File.Exists(f) && new FileInfo(f).Length > 400000) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("s") + " " + o + Environment.NewLine);
            }
            catch { }
        }
    }
}
