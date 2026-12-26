// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Moonbar
{
    static class WinRt
    {
        /// Turns a Windows Runtime operation into a Task.
        public static Task<T> Go<T>(this IAsyncOperation<T> op)
        {
            var t = new TaskCompletionSource<T>();
            op.Completed = delegate(IAsyncOperation<T> o, AsyncStatus s) { if (s == AsyncStatus.Completed) t.TrySetResult(o.GetResults()); else if (s == AsyncStatus.Error) t.TrySetException(o.ErrorCode); else t.TrySetCanceled(); };
            return t.Task;
        }
    }

    /// What is playing, in any app that tells Windows about it (Spotify, browsers, VLC...).
    static class NowPlaying
    {
        static GlobalSystemMediaTransportControlsSessionManager man; static GlobalSystemMediaTransportControlsSession ses; static string key = ""; static bool busy;
        public static bool Has, Playing; public static string Title = "", Artist = ""; public static BitmapSource Art; public static TimeSpan Pos, Len; public static DateTime posAt;
        public static TimeSpan Position { get { var p = Playing ? Pos + (DateTime.Now - posAt) : Pos; return p > Len ? Len : p; } }

        public static async void Poll()
        {
            if (busy || Demo.On) return; busy = true;
            try
            {
                if (man == null) man = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().Go();
                ses = man.GetCurrentSession(); bool changed = false;
                if (ses == null) { if (Has) { Has = Playing = false; Art = null; key = ""; App.Changed(); } return; }
                var pb = ses.GetPlaybackInfo(); bool pl = pb != null && pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                var tl = ses.GetTimelineProperties(); Len = tl.EndTime - tl.StartTime; Pos = tl.Position; posAt = tl.LastUpdatedTime.Year > 2000 ? tl.LastUpdatedTime.LocalDateTime : DateTime.Now;
                var p = await ses.TryGetMediaPropertiesAsync().Go();
                string t = p.Title ?? "", a = p.Artist ?? "", k = t + "|" + a + "|" + (p.Thumbnail != null);
                if (pl != Playing || !Has) changed = true;
                Playing = pl;
                if (k != key)
                {
                    key = k; Title = t; Artist = a; Art = null; changed = true;
                    if (p.Thumbnail != null) try { Art = await Load(p.Thumbnail); } catch (Exception) { }
                }
                bool has = t != ""; if (has != Has) changed = true; Has = has;
                if (changed) App.Changed();
            }
            catch (Exception e) { Store.Log("media: " + e.Message); man = null; Has = false; }
            finally { busy = false; }
        }
        static async Task<BitmapSource> Load(IRandomAccessStreamReference r)
        {
            using (var s = await r.OpenReadAsync().Go())
            using (var d = new DataReader(s))
            {
                await d.LoadAsync((uint)s.Size).Go(); var bytes = new byte[d.UnconsumedBufferLength]; d.ReadBytes(bytes);
                var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelHeight = 160; b.StreamSource = new MemoryStream(bytes); b.EndInit(); b.Freeze(); return b;
            }
        }
        static async void Do(Func<GlobalSystemMediaTransportControlsSession, Task> f) { try { if (ses != null) { await f(ses); await Task.Delay(200); Poll(); } } catch (Exception e) { Store.Log("media: " + e.Message); } }
        public static void Toggle() { Do(async s => await s.TryTogglePlayPauseAsync().Go()); }
        public static void Next() { Do(async s => await s.TrySkipNextAsync().Go()); }
        public static void Prev() { Do(async s => await s.TrySkipPreviousAsync().Go()); }
        public static void Seek(double f) { Do(async s => await s.TryChangePlaybackPositionAsync((long)(Len.Ticks * f)).Go()); }
    }
}
