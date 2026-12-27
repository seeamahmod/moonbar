// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;

namespace Moonbar
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { int EnumAudioEndpoints(int f, int m, out IntPtr c); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int OpenPropertyStore(int a, out IPropertyStore s);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        int a1(IntPtr p); int a2(IntPtr p); int a3(out int c); int a4(float f, ref Guid g);
        [PreserveSig] int SetMasterVolumeLevelScalar(float f, ref Guid g);
        int a5(out float f);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float f);
        int a6(int c, float f, ref Guid g); int a7(int c, float f, ref Guid g); int a8(int c, out float f); int a9(int c, out float f);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation { [PreserveSig] int GetPeakValue(out float f); }

    static class Audio
    {
        static IMMDeviceEnumerator en; static IAudioEndpointVolume vol; static IAudioMeterInformation meter; static string id = ""; static Guid g = Guid.Empty;
        public static string Device = "";
        public static float Volume; public static bool Muted, Ok;
        public static void Poll()
        {
            if (Demo.On) return; try
            {
                if (en == null) en = (IMMDeviceEnumerator)new MMDeviceEnumerator(); IMMDevice d; string nid;
                if (en.GetDefaultAudioEndpoint(0, 1, out d) != 0) { Ok = false; vol = null; meter = null; id = ""; Device = "No output"; return; }
                d.GetId(out nid);
                if (nid != id)
                {
                    object o; Guid a = typeof(IAudioEndpointVolume).GUID, b = typeof(IAudioMeterInformation).GUID;
                    d.Activate(ref a, 23, IntPtr.Zero, out o); vol = (IAudioEndpointVolume)o;
                    d.Activate(ref b, 23, IntPtr.Zero, out o); meter = (IAudioMeterInformation)o; id = nid;
                    IPropertyStore s; if (d.OpenPropertyStore(0, out s) == 0)
                    {
                        var k = new PROPERTYKEY { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 }; PROPVARIANT v;
                        if (s.GetValue(ref k, out v) == 0 && v.vt == 31) Device = Marshal.PtrToStringUni(v.p);
                    }
                }
                vol.GetMasterVolumeLevelScalar(out Volume); vol.GetMute(out Muted); Ok = true;
            }
            catch (Exception) { Ok = false; en = null; vol = null; meter = null; id = ""; }
        }
        public static void Set(double v) { if (vol == null) return; Volume = (float)Math.Max(0, Math.Min(1, v)); vol.SetMasterVolumeLevelScalar(Volume, ref g); if (Muted && Volume > 0) Mute(false); }
        public static void Mute(bool m) { if (vol == null) return; Muted = m; vol.SetMute(m, ref g); }
        public static float Peak() { float f = 0; try { if (meter != null) meter.GetPeakValue(out f); } catch { } return f; }
    }

    static class Stats
    {
        [DllImport("kernel32")] static extern bool GetSystemTimes(out long i, out long k, out long u);
        [StructLayout(LayoutKind.Sequential)] struct MEM { public int len, load; public ulong tp, ap, tpf, apf, tv, av, aev; }
        [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref MEM m);
        static long pi, pk, pu, rx, tx; static DateTime at;
        public static double Cpu, Mem, MemUsedGb, DiskFreeGb, DiskUsed, Down, Up;
        public static readonly List<double> CpuHist = new List<double>();
        public static string Icon { get { return !Online ? "wifi-off" : Wifi ? "wifi" : "monitor-plug"; } } public static bool Online = true, Wifi; public static string NetName = "Offline";

        public static void Poll()
        {
            if (Demo.On) return; long i, k, u; GetSystemTimes(out i, out k, out u);
            if (pk != 0) { double t = (k - pk) + (u - pu); if (t > 0) Cpu = Math.Max(0, Math.Min(1, 1 - (i - pi) / t)); }
            pi = i; pk = k; pu = u;
            lock (CpuHist) { CpuHist.Add(Cpu); if (CpuHist.Count > 24) CpuHist.RemoveAt(0); }
            var m = new MEM(); m.len = Marshal.SizeOf(m); if (GlobalMemoryStatusEx(ref m)) { Mem = m.load / 100.0; MemUsedGb = (m.tp - m.ap) / 1073741824.0; }
            try { var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)); DiskFreeGb = d.AvailableFreeSpace / 1073741824.0; DiskUsed = 1 - (double)d.AvailableFreeSpace / d.TotalSize; } catch { }
            try
            {
                long r = 0, t = 0; bool on = false, wifi = false; string name = "Offline";
                foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    if (!n.GetIPProperties().GatewayAddresses.Any(a => a.Address != null && a.Address.ToString() != "0.0.0.0")) continue;
                    var s = n.GetIPStatistics(); r += s.BytesReceived; t += s.BytesSent;
                    if (!on) { on = true; wifi = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211; name = wifi ? "Wi-Fi" : "Ethernet"; }
                }
                var now = DateTime.UtcNow; double sec = (now - at).TotalSeconds;
                if (rx != 0 && sec > 0.2 && r >= rx && t >= tx) { Down = (r - rx) / sec; Up = (t - tx) / sec; } else { Down = Up = 0; }
                rx = r; tx = t; at = now; Online = on; Wifi = wifi; NetName = name;
            }
            catch { }
        }
        public static string Rate(double b)
        {
            if (b < 1024 * 1000) return Math.Round(b / 1024) + " KB/s";
            return (b / 1048576).ToString("0.0") + " MB/s";
        }
    }

    class Hour { public DateTime T; public double Temp; public int Code; public bool Day; }
    class DayFc { public DateTime D; public double Lo, Hi; public int Code; }

    static class Weather
    {
        public static bool Ready; public static string Error = ""; public static double Temp, Feels, Wind, Humidity; public static int Code; public static bool Day = true;
        public static List<Hour> Hours = new List<Hour>(); public static List<DayFc> Days = new List<DayFc>();
        static DateTime last; static bool busy;

        static object Get(string url)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            using (var w = new WebClient { Encoding = System.Text.Encoding.UTF8 }) return new JavaScriptSerializer().DeserializeObject(w.DownloadString(url));
        }
        static string Num(double d) { return d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
        static DateTime When(object o) { return DateTime.Parse((string)o, System.Globalization.CultureInfo.InvariantCulture); }
        static double D(object o) { return o == null ? 0 : Convert.ToDouble(o); }

        public static void Find(string city, Action<string> done)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = "";
                try
                {
                    var r = (Dictionary<string, object>)Get("https://geocoding-api.open-meteo.com/v1/search?count=1&name=" + Uri.EscapeDataString(city)); object l;
                    if (!r.TryGetValue("results", out l) || ((object[])l).Length == 0) err = "No place called \u201C" + city + "\u201D was found.";
                    else { var p = (Dictionary<string, object>)((object[])l)[0]; Store.S.Place = (string)p["name"]; Store.S.Lat = D(p["latitude"]); Store.S.Lon = D(p["longitude"]); }
                }
                catch (Exception) { err = "Couldn\u2019t reach the weather service. Check your connection and try again."; }
                App.Ui(delegate { if (err == "") { Store.Save(); last = DateTime.MinValue; Poll(); } if (done != null) done(err); });
            });
        }
        public static void Refresh() { last = DateTime.MinValue; Poll(); }
        public static void Poll()
        {
            if (Demo.On || !Store.S.Shows("weather") || busy || (DateTime.Now - last).TotalMinutes < (Ready ? 20 : 1)) return;
            last = DateTime.Now;
            if (Store.S.Place == "") return;
            busy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    var r = (Dictionary<string, object>)Get("https://api.open-meteo.com/v1/forecast?latitude=" + Num(Store.S.Lat) + "&longitude=" + Num(Store.S.Lon) +
                        "&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code,is_day&hourly=temperature_2m,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=6");
                    var c = (Dictionary<string, object>)r["current"]; var h = (Dictionary<string, object>)r["hourly"]; var d = (Dictionary<string, object>)r["daily"];
                    var hs = new List<Hour>(); var ds = new List<DayFc>(); DateTime now = When(c["time"]);
                    var ht = (object[])h["time"];
                    for (int i = 0; i < ht.Length && hs.Count < 7; i++)
                    {
                        var t = When(ht[i]); if (t < now.AddMinutes(-59)) continue;
                        if (hs.Count > 0 && (t - hs[hs.Count - 1].T).TotalHours < 2) continue;
                        hs.Add(new Hour { T = t, Temp = D(((object[])h["temperature_2m"])[i]), Code = (int)D(((object[])h["weather_code"])[i]), Day = D(((object[])h["is_day"])[i]) > 0 });
                    }
                    var dt = (object[])d["time"];
                    for (int i = 0; i < dt.Length && i < 5; i++) ds.Add(new DayFc { D = When(dt[i]), Hi = D(((object[])d["temperature_2m_max"])[i]), Lo = D(((object[])d["temperature_2m_min"])[i]), Code = (int)D(((object[])d["weather_code"])[i]) });
                    App.Ui(delegate { Temp = D(c["temperature_2m"]); Feels = D(c["apparent_temperature"]); Wind = D(c["wind_speed_10m"]); Humidity = D(c["relative_humidity_2m"]); Code = (int)D(c["weather_code"]); Day = D(c["is_day"]) > 0; Hours = hs; Days = ds; Ready = true; Error = ""; App.Changed(); });
                }
                catch (Exception e) { App.Ui(delegate { Error = "The weather service didn\u2019t answer. Moonbar will try again in a minute."; Store.Log("weather: " + e.Message); }); }
                finally { busy = false; }
            });
        }
        public static string Speed(double kmh) { return Store.S.Fahrenheit ? Math.Round(kmh / 1.609344) + " mph" : Math.Round(kmh) + " km/h"; }
        public static string Deg(double c) { return Math.Round(Store.S.Fahrenheit ? c * 9 / 5 + 32 : c) + "\u00B0"; }
        public static string Icon(int c, bool day)
        {
            if (c == 0) return day ? "sun" : "moon"; if (c <= 2) return day ? "sun-cloud" : "moon-cloud"; if (c == 3) return "cloud";
            if (c <= 48) return "cloud-fog"; if (c <= 67 || (c >= 80 && c <= 82)) return "cloud-showers"; if (c <= 77 || c == 85 || c == 86) return "cloud-snow"; return "cloud-bolt";
        }
        public static string Text(int c)
        {
            if (c == 0) return "Clear"; if (c <= 2) return "Partly cloudy"; if (c == 3) return "Cloudy"; if (c <= 48) return "Fog"; if (c <= 57) return "Drizzle";
            if (c <= 67) return "Rain"; if (c <= 77) return "Snow"; if (c <= 82) return "Showers"; if (c <= 86) return "Snow showers"; return "Thunderstorm";
        }
    }

    static class Brightness
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct PM { public IntPtr h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string d; }
        [DllImport("dxva2")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out int n);
        [DllImport("dxva2")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, int n, [Out] PM[] a);
        [DllImport("dxva2")] static extern bool GetMonitorBrightness(IntPtr h, out int lo, out int cur, out int hi);
        [DllImport("dxva2")] static extern bool SetMonitorBrightness(IntPtr h, int v);
        [DllImport("dxva2")] static extern bool DestroyPhysicalMonitors(int n, PM[] a);
        static double want = -1; static bool running;
        static void Each(Action<IntPtr> f)
        {
            foreach (var m in Mon.All())
            {
                int n; if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m.Handle, out n) || n == 0) continue;
                var a = new PM[n]; if (!GetPhysicalMonitorsFromHMONITOR(m.Handle, n, a)) continue;
                foreach (var p in a) f(p.h); DestroyPhysicalMonitors(n, a);
            }
        }
        /// Reads brightness over the monitor cable (slow), then reports 0..1, or -1 when no monitor answers.
        public static void Read(Action<double> done)
        {
            if (Demo.On) { done(.8); return; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                double r = -1; try { Each(delegate(IntPtr h) { int lo, c, hi; if (r < 0 && GetMonitorBrightness(h, out lo, out c, out hi) && hi > lo) r = (double)(c - lo) / (hi - lo); }); } catch { }
                App.Ui(delegate { done(r); });
            });
        }
        public static void Set(double v)
        {
            want = v; if (running) return; running = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                double did = -1;
                while (did != want) { did = want; try { Each(delegate(IntPtr h) { int lo, c, hi; if (GetMonitorBrightness(h, out lo, out c, out hi)) SetMonitorBrightness(h, lo + (int)((hi - lo) * did)); }); } catch { } }
                running = false;
            });
        }
    }

    static class Countdown
    {
        public static DateTime End; public static string Label = ""; public static bool Running, Rang; static DateTime rangAt;
        public static void Start(int min, string label) { End = DateTime.Now.AddMinutes(min); Label = label; Running = true; Rang = false; App.Changed(); }
        public static void Stop() { Running = Rang = false; App.Changed(); }
        public static string Left { get { var s = End - DateTime.Now; if (s.Ticks < 0) s = TimeSpan.Zero; return s.TotalHours >= 1 ? ((int)s.TotalHours) + s.ToString("\\:mm\\:ss") : s.ToString("m\\:ss"); } }
        public static void Tick()
        {
            if (Running && DateTime.Now >= End) { Running = false; Rang = true; rangAt = DateTime.Now; System.Media.SystemSounds.Exclamation.Play(); }
            if (Rang && (DateTime.Now - rangAt).TotalMinutes > 1) Rang = false;
        }
    }
}
