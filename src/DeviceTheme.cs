// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Moonbar
{
    /// Applies a theme to Windows itself: light/dark mode, accent colour and title bars.
    /// It never touches the wallpaper or the lock screen.
    /// Everything it changes is recorded first, so Restore puts the PC back the way it was.
    static class DeviceTheme
    {
        const string Pers = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", Dwm = @"Software\Microsoft\Windows\DWM",
                     Acc = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
        static readonly string[][] Values = {
            new[]{Pers,"AppsUseLightTheme"}, new[]{Pers,"SystemUsesLightTheme"}, new[]{Pers,"ColorPrevalence"}, new[]{Pers,"EnableTransparency"},
            new[]{Dwm,"AccentColor"}, new[]{Dwm,"ColorizationColor"}, new[]{Dwm,"ColorizationAfterglow"}, new[]{Dwm,"ColorPrevalence"},
            new[]{Acc,"AccentColorMenu"}, new[]{Acc,"StartColorMenu"}, new[]{Acc,"AccentPalette"} };

        static void SaveOriginal()
        {
            var o = Store.S.Original; if (o.Saved) return;
            o.Registry = new Dictionary<string, string>();
            foreach (var v in Values)
                using (var k = Registry.CurrentUser.OpenSubKey(v[0]))
                {
                    object x = k == null ? null : k.GetValue(v[1]);
                    o.Registry[v[0] + "|" + v[1]] = x == null ? "" : x is byte[] ? "b" + Convert.ToBase64String((byte[])x) : "d" + unchecked((int)Convert.ToInt64(x));
                }
            o.Saved = true; Store.Save();
        }
        public static void Walls(Action<IDesktopWallpaper> f)
        {
            object w = null;
            try { w = new DesktopWallpaperClass(); f((IDesktopWallpaper)w); }
            catch (Exception e) { Store.Log(e.Message); }
            finally { if (w != null) Marshal.ReleaseComObject(w); }
        }
        public static string Take(IntPtr p) { var s = p == IntPtr.Zero ? "" : Marshal.PtrToStringUni(p); if (p != IntPtr.Zero) Marshal.FreeCoTaskMem(p); return s ?? ""; }
        public static string IdAt(IDesktopWallpaper w, uint i) { IntPtr p; w.GetMonitorDevicePathAt(i, out p); return Take(p); }

        static void Dw(string key, string name, uint v) { using (var k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue(name, unchecked((int)v), RegistryValueKind.DWord); }

        public static void Apply(Theme t)
        {
            if (Store.S.ThemeMode) SaveOriginal();
            try
            {
                if (Store.S.ThemeMode) { SetMode(t.Dark); SetAccent(t.Accent); Broadcast(); }
                else if (Store.S.Original.Saved) { RestoreRegistry(); Store.S.Original = new Original(); Store.Save(); } // once; from here on the colours are the user's own
            }
            catch (Exception e) { Store.Log(e); }
            Borders.Refresh();
        }
        public static void SetMode(bool dark)
        {
            Dw(Pers, "AppsUseLightTheme", dark ? 0u : 1u); Dw(Pers, "SystemUsesLightTheme", dark ? 0u : 1u);
        }
        public static bool WindowsIsDark()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Pers)) return k != null && Convert.ToInt32(k.GetValue("AppsUseLightTheme", 1)) == 0;
        }
        static uint Abgr(Color c) { return 0xFF000000u | (uint)c.B << 16 | (uint)c.G << 8 | c.R; }
        static void SetAccent(Color a)
        {
            var shades = new[] { C.Mix(a, Colors.White, .7), C.Mix(a, Colors.White, .45), C.Mix(a, Colors.White, .2), a, C.Mix(a, Colors.Black, .2), C.Mix(a, Colors.Black, .4), C.Mix(a, Colors.Black, .6), a };
            var pal = new byte[32];
            for (int i = 0; i < 8; i++) { pal[i * 4] = shades[i].R; pal[i * 4 + 1] = shades[i].G; pal[i * 4 + 2] = shades[i].B; pal[i * 4 + 3] = 255; }
            using (var k = Registry.CurrentUser.CreateSubKey(Acc)) k.SetValue("AccentPalette", pal, RegistryValueKind.Binary);
            Dw(Acc, "AccentColorMenu", Abgr(a)); Dw(Acc, "StartColorMenu", Abgr(shades[4]));
            uint argb = 0xC4000000u | (uint)a.R << 16 | (uint)a.G << 8 | a.B;
            Dw(Dwm, "AccentColor", Abgr(a)); Dw(Dwm, "ColorizationColor", argb); Dw(Dwm, "ColorizationAfterglow", argb);
        }
        public static readonly ManualResetEvent Told = new ManualResetEvent(true);
        public static void Broadcast()
        {
            Told.Reset(); ThreadPool.QueueUserWorkItem(delegate
            {
                IntPtr r;
                N.SendMessageTimeout((IntPtr)0xFFFF, 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 400, out r);
                N.SendMessageTimeout((IntPtr)0xFFFF, 0x31A, IntPtr.Zero, null, 2, 400, out r); Told.Set();
            });
        }

        static void RestoreRegistry()
        {
            var o = Store.S.Original; if (!o.Saved || o.Registry == null) return;
            foreach (var kv in o.Registry)
            {
                var p = kv.Key.Split('|'); if (p[1] == "ColorPrevalence" || p[1] == "EnableTransparency") continue; // Moonbar never changes these, so a change was the user's
                using (var k = Registry.CurrentUser.CreateSubKey(p[0]))
                    if (kv.Value == "") k.DeleteValue(p[1], false);
                    else if (kv.Value[0] == 'b') k.SetValue(p[1], Convert.FromBase64String(kv.Value.Substring(1)), RegistryValueKind.Binary);
                    else k.SetValue(p[1], int.Parse(kv.Value.Substring(1)), RegistryValueKind.DWord);
            }
            Broadcast();
        }
        public static void Restore()
        {
            try { RestoreRegistry(); Borders.Clear(); } catch (Exception e) { Store.Log(e); }
            Store.S.Original = new Original(); Store.Save();
        }
    }

    /// Gives title bars the theme's colour. The outline around windows is left the way Windows draws it.
    static class Borders
    {
        static readonly HashSet<IntPtr> done = new HashSet<IntPtr>(); static int last = -1;
        static int Ref(Color c) { return c.R | c.G << 8 | c.B << 16; }
        static void Set(IntPtr h, bool on)
        {
            int none = -1, cap = on ? Ref(Theme.Cur.Tint) : -1, txt = on ? Ref(Theme.Cur.Text) : -1; N.DwmSetWindowAttribute(h, 34, ref none, 4); N.DwmSetWindowAttribute(h, 35, ref cap, 4); N.DwmSetWindowAttribute(h, 36, ref txt, 4);
        }
        public static void Update(IEnumerable<IntPtr> wins)
        {
            if (!Store.S.ThemeBorders) return; int now = Ref(Theme.Cur.Tint); if (now != last) { done.Clear(); last = now; }
            foreach (var h in wins) if (done.Add(h)) Set(h, true); done.RemoveWhere(h => !N.IsWindow(h));
        }
        public static void Refresh() { if (!Store.S.ThemeBorders) Clear(); else { last = -1; AppTracker.Refresh(); } }
        public static void Clear() { foreach (var h in done) Set(h, false); done.Clear(); last = -1; }
    }
}
