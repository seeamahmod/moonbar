// Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;

namespace Moonbar
{
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem { [PreserveSig] int BindToHandler(IntPtr bc, ref Guid handler, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int GetParent(out IShellItem p); [PreserveSig] int GetDisplayName(uint kind, out IntPtr s); }
    [StructLayout(LayoutKind.Sequential)] struct INVOKE { public int cb, mask; public IntPtr hwnd; public IntPtr verb, args, dir; public int show, hotkey; public IntPtr icon; }
    [ComImport, Guid("000214e4-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IContextMenu { [PreserveSig] int QueryContextMenu(IntPtr menu, int at, int first, int last, int flags); [PreserveSig] int InvokeCommand(ref INVOKE i); [PreserveSig] int GetCommandString(IntPtr id, int kind, IntPtr r, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 4)] byte[] s, int n); }
    [ComImport, Guid("00000109-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPersistStream { void GetClassID(out Guid g); [PreserveSig] int IsDirty(); [PreserveSig] int Load(IStream s); }
    [ComImport, Guid("000214f9-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, IntPtr fd, int f); [PreserveSig] int GetIDList(out IntPtr p); void SetIDList(IntPtr p);
        [PreserveSig] int GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
        [PreserveSig] int GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
        [PreserveSig] int GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c); [PreserveSig] int GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i);
    }
    /// The recent, frequent and pinned items Windows keeps for each app. Undocumented, so everything that uses it copes without.
    [ComImport, Guid("e9c5ef8d-fd41-4f72-ba87-eb03bad5817c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAutomaticDestinations
    {
        [PreserveSig] int Initialize([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] string link, [MarshalAs(UnmanagedType.LPWStr)] string x); [PreserveSig] int HasList(out int has);
        [PreserveSig] int GetList(int kind, uint n, uint flags, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int AddUsagePoint([MarshalAs(UnmanagedType.IUnknown)] object o);
        [PreserveSig] int PinItem([MarshalAs(UnmanagedType.IUnknown)] object o, int at); [PreserveSig] int GetPinIndex([MarshalAs(UnmanagedType.IUnknown)] object o, out int at); [PreserveSig] int RemoveDestination([MarshalAs(UnmanagedType.IUnknown)] object o);
    }
    [ComImport, Guid("3c594f9f-9f30-47a1-979a-c9e83d3d0a06"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IApplicationDocumentLists { [PreserveSig] int SetAppID([MarshalAs(UnmanagedType.LPWStr)] string id); [PreserveSig] int GetList(int kind, uint n, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("92ca9dcd-5622-4bba-a805-5e9f541bd8c9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IObjectArray { void GetCount(out uint n); [PreserveSig] int GetAt(uint i, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IApplicationActivationManager { [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] string args, int o, out uint pid); [PreserveSig] int ActivateForFile([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr items, [MarshalAs(UnmanagedType.LPWStr)] string verb, out uint pid); }

    /// One line of an app's jump list: a shortcut the app offers, or a file it opened.
    class Jump { public string Group, Name, File = "", Exe = "", Args = "", Dir = "", IconFile = ""; public int IconAt; public bool Task, Kept, Pinned; public object Raw; public System.Windows.Media.ImageSource Img; public string Key { get { return Name + "|" + File + "|" + Args; } } }

    /// What Windows itself knows and offers about an installed app.
    static class ShellApps
    {
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, IntPtr bc, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHGetPropertyStoreFromParsingName(string path, IntPtr bc, int f, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [DllImport("shell32")] static extern int SHCreateShellItemArrayFromShellItem([MarshalAs(UnmanagedType.IUnknown)] object item, ref Guid iid, out IntPtr a);
        [DllImport("shlwapi")] static extern IStream SHCreateMemStream(byte[] b, int n);
        [DllImport("shlwapi", CharSet = CharSet.Unicode)] static extern int SHLoadIndirectString(string s, StringBuilder o, int n, IntPtr r);
        [DllImport("user32")] static extern IntPtr CreatePopupMenu();
        [DllImport("user32")] static extern bool DestroyMenu(IntPtr m);
        [DllImport("user32")] static extern int GetMenuItemCount(IntPtr m);
        [DllImport("user32")] static extern int GetMenuItemID(IntPtr m, int i);
        [DllImport("kernelbase", CharSet = CharSet.Unicode)] static extern int GetStagedPackageOrigin(string full, out int origin);
        static readonly Guid Model = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Titles = new Guid("F29F85E0-4FF9-1068-AB91-08002B27B3D9"), Links = new Guid("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25");
        public static string Folder(string id) { return "shell:AppsFolder\\" + id; }

        static object Item(string path) { object o; Guid g = typeof(IShellItem).GUID; return SHCreateItemFromParsingName(path, IntPtr.Zero, ref g, out o) == 0 ? o : null; }
        static string Text(object store, Guid set, int pid) { var s = store as IPropertyStore; if (s == null) return ""; var k = new PROPERTYKEY { fmtid = set, pid = pid }; PROPVARIANT v; if (s.GetValue(ref k, out v) != 0) return ""; string r = v.vt == 31 || v.vt == 8 ? Marshal.PtrToStringUni(v.p) ?? "" : ""; N.PropVariantClear(ref v); return r; }
        static object Store_(string path) { object o; Guid g = typeof(IPropertyStore).GUID; return SHGetPropertyStoreFromParsingName(path, IntPtr.Zero, 0, ref g, out o) == 0 ? o : null; }
        public static bool Packaged(string id) { return id.Contains("!") && id.Contains("_"); }
        public static bool FromStore(string id) { try { int o; string full = Text(Store_(Folder(id)), Model, 21); return full != "" && GetStagedPackageOrigin(full, out o) == 0 && o == 3; } catch { return false; } }
        /// The program behind a desktop app; empty for packaged ones.
        public static string Target(string id) { try { var t = Text(Store_(Folder(id)), Links, 2); return File.Exists(t) ? t : ""; } catch { return ""; } }

        // ---- the app's own right-click commands --------------------------
        static T Commands<T>(string id, Func<IContextMenu, Dictionary<string, int>, T> use)
        {
            IntPtr m = IntPtr.Zero; try
            {
                var it = Item(Folder(id)) as IShellItem; if (it == null) return default(T); object o; Guid h = new Guid("3981e225-f559-11d3-8e3a-00c04f6837d5"), g = typeof(IContextMenu).GUID; if (it.BindToHandler(IntPtr.Zero, ref h, ref g, out o) != 0) return default(T);
                var c = (IContextMenu)o; m = CreatePopupMenu(); c.QueryContextMenu(m, 0, 1, 0x7FFF, 0); var l = new Dictionary<string, int>();
                for (int i = 0, n = GetMenuItemCount(m); i < n; i++) { int k = GetMenuItemID(m, i); if (k <= 0) continue; var b = new byte[512]; if (c.GetCommandString((IntPtr)(k - 1), 4, IntPtr.Zero, b, 256) != 0) continue; var v = Encoding.Unicode.GetString(b); int e = v.IndexOf('\0'); v = (e < 0 ? v : v.Substring(0, e)).ToLowerInvariant(); if (v != "") l[v] = k - 1; }
                return use(c, l);
            }
            catch (Exception e) { Store.Log("app commands: " + e.Message); return default(T); }
            finally { if (m != IntPtr.Zero) DestroyMenu(m); }
        }
        public static List<string> Verbs(string id) { return Commands(id, (c, l) => l.Keys.ToList()) ?? new List<string>(); }
        /// Runs one of them the way Explorer would, on its own thread, since Windows may stop to ask for permission first.
        public static void Do(string id, string verb)
        {
            Side(delegate { Commands(id, delegate(IContextMenu c, Dictionary<string, int> l) { int k; if (!l.TryGetValue(verb, out k)) { Store.Log("no " + verb + " for " + id); return 0; } var i = new INVOKE { cb = Marshal.SizeOf(typeof(INVOKE)), mask = 0x100, verb = (IntPtr)k, show = 1 }; int hr = c.InvokeCommand(ref i); if (hr != 0) Store.Log(verb + " " + id + ": " + hr.ToString("X")); return hr; }); });
        }
        [StructLayout(LayoutKind.Sequential)] struct BIN { public int cb; public long size, items; }
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref BIN b);
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr h, string root, int flags);
        public static long BinCount() { var b = new BIN { cb = Marshal.SizeOf(typeof(BIN)) }; return SHQueryRecycleBin(null, ref b) == 0 ? b.items : 1; }
        /// Windows asks for confirmation itself.
        public static void EmptyBin() { Side(delegate { SHEmptyRecycleBin(IntPtr.Zero, null, 0); }); }
        public static void RunBox() { Side(delegate { ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"))).FileRun(); }); }
        public static void Side(Action a) { var t = new Thread(delegate() { try { a(); } catch (Exception e) { Store.Log(e); } }); t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start(); }

        // ---- jump lists --------------------------------------------------
        static string Hash(string id)
        {
            ulong c = ulong.MaxValue; foreach (byte b in Encoding.Unicode.GetBytes(id.ToUpperInvariant())) { c ^= b; for (int i = 0; i < 8; i++) c = (c & 1) != 0 ? (c >> 1) ^ 0x92C64265D32139A4UL : c >> 1; } return c.ToString("x");
        }
        static Jump Link(object o, string group)
        {
            var l = o as IShellLinkW; if (l == null) return null; var k = new PROPERTYKEY { fmtid = Model, pid = 6 }; PROPVARIANT v; var ps = o as IPropertyStore;
            if (ps != null && ps.GetValue(ref k, out v) == 0) { bool line = v.vt == 11 && ((int)v.p & 0xFFFF) != 0; N.PropVariantClear(ref v); if (line) return new Jump { Group = group, Name = "" }; }
            var p = new StringBuilder(1024); var a = new StringBuilder(4096); var d = new StringBuilder(1024); l.GetPath(p, 1024, IntPtr.Zero, 0); l.GetArguments(a, 4096); l.GetWorkingDirectory(d, 1024); var given = Text(o, Model, 20); // packaged apps keep the arguments here
            var n = Text(o, Titles, 2); if (n.StartsWith("@")) { var s = new StringBuilder(512); n = SHLoadIndirectString(n, s, 512, IntPtr.Zero) == 0 ? s.ToString() : ""; } if (n == "") n = Path.GetFileNameWithoutExtension(p.ToString()); if (n == "" || n.StartsWith("ms-resource")) return null;
            var ic = new StringBuilder(1024); int at; l.GetIconLocation(ic, 1024, out at); return new Jump { Raw = o, IconFile = Environment.ExpandEnvironmentVariables(ic.ToString()), IconAt = at, Group = group, Name = n, Exe = Environment.ExpandEnvironmentVariables(p.ToString()), Args = a.Length > 0 ? a.ToString() : given, Dir = Environment.ExpandEnvironmentVariables(d.ToString()) };
        }
        static Jump FileOf(object o, string group)
        {
            var i = o as IShellItem; if (i == null) { var j = Link(o, group); if (j != null && j.Args == "") j.File = j.Exe; return j; }
            IntPtr s; string f, n = i.GetDisplayName(0, out s) == 0 ? DeviceTheme.Take(s) : ""; if (i.GetDisplayName(0x80058000, out s) == 0) f = DeviceTheme.Take(s); else if (i.GetDisplayName(0x80028000, out s) == 0) f = "shell:" + DeviceTheme.Take(s); else return null; // the second kind is a place such as This PC
            return new Jump { Raw = o, Group = group, Name = n != "" ? n : f, File = f };
        }
        static IAutomaticDestinations Kept(string id) { var a = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("f0ae1542-f497-484b-a175-a20db09144ba"))) as IAutomaticDestinations; return a != null && a.Initialize(id, null, null) == 0 ? a : null; }
        /// Kind 0 is what the person pinned to the list, 1 recent, 2 frequent.
        static List<Jump> KeptList(string id, int kind, uint n, string group)
        {
            var l = new List<Jump>(); var a = Kept(id); object o; Guid g = typeof(IObjectArray).GUID; if (a == null || a.GetList(kind, n, 1, ref g, out o) != 0 || o == null) return null; uint c; ((IObjectArray)o).GetCount(out c); Guid any = new Guid("00000000-0000-0000-c000-000000000046");
            for (uint i = 0; i < c; i++) { object x; if (((IObjectArray)o).GetAt(i, ref any, out x) != 0) continue; var j = FileOf(x, group); if (j != null && j.Name != "") { j.Kept = true; j.Pinned = kind == 0; l.Add(j); } } return l;
        }
        static IEnumerable<Jump> Documents(string id, int kind, string group)
        {
            var l = new List<Jump>(); try { var k = KeptList(id, kind == 1 ? 2 : 1, 24, group); if (k != null) return k; } catch (Exception e) { Store.Log("kept items: " + e.Message); }
            try
            {
                var d = (IApplicationDocumentLists)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("86bec222-30f2-47e0-9f25-60d11cd75c28"))); d.SetAppID(id); object o; Guid g = typeof(IObjectArray).GUID; if (d.GetList(kind, 6, ref g, out o) != 0) return l;
                var a = (IObjectArray)o; uint n; a.GetCount(out n); Guid any = new Guid("00000000-0000-0000-c000-000000000046"); for (uint i = 0; i < n; i++) { object x; if (a.GetAt(i, ref any, out x) == 0) { var j = FileOf(x, group); if (j != null) l.Add(j); } }
            }
            catch (Exception e) { Store.Log("recent files: " + e.Message); } return l;
        }
        /// What Windows lists for this app, in its order: pinned items, then the app's own groups or its recent files, then tasks.
        public static List<Jump> Jumps(string id)
        {
            var all = Listed(id); var pins = new List<Jump>(); try { pins = KeptList(id, 0, 30, "Pinned") ?? pins; } catch (Exception e) { Store.Log("pinned items: " + e.Message); }
            var seen = new HashSet<string>(pins.Select(j => j.Key)); int room = Math.Max(0, 10 - pins.Count); var l = pins.Concat(all.Where(j => !j.Task && j.Name != "" && seen.Add(j.Key)).Take(room)).Concat(all.Where(j => j.Task)).ToList();
            foreach (var j in l) if (j.Name != "") j.Img = Picture(j); return l;
        }
        /// Pins an item to the app's list, takes the pin out, or removes the item from the list.
        public static void Change(string id, Jump j, bool remove, Action done)
        {
            Side(delegate
            {
                var a = Kept(id); var x = (j.Pinned ? KeptList(id, 0, 30, "") : j.Kept ? KeptList(id, 1, 40, "").Concat(KeptList(id, 2, 40, "")) : Listed(id)).FirstOrDefault(y => y.Key == j.Key); if (a == null || x == null) return;
                int hr = remove ? a.RemoveDestination(x.Raw) : a.PinItem(x.Raw, j.Pinned ? -2 : -1); if (hr != 0) Store.Log("list change: " + hr.ToString("X")); App.Ui(done);
            });
        }
        [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHDefExtractIcon(string f, int i, uint flags, out IntPtr big, IntPtr small, uint size);
        [DllImport("user32")] static extern bool DestroyIcon(IntPtr h);
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, System.Windows.Media.ImageSource> pictures = new System.Collections.Concurrent.ConcurrentDictionary<string, System.Windows.Media.ImageSource>();
        static System.Windows.Media.ImageSource Picture(Jump j)
        {
            var key = j.File != "" ? j.File : j.IconFile + "," + j.IconAt; if (key == ",0") return null; System.Windows.Media.ImageSource s; if (pictures.TryGetValue(key, out s)) return s; if (pictures.Count > 400) pictures.Clear();
            if (j.File != "") s = Icons.Load(j.File, 32);
            else if (File.Exists(j.IconFile)) { IntPtr h; if (SHDefExtractIcon(j.IconFile, j.IconAt, 0, out h, IntPtr.Zero, 32) == 0 && h != IntPtr.Zero) try { var b = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(h, System.Windows.Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions()); b.Freeze(); s = b; } catch { } finally { DestroyIcon(h); } }
            if (s != null) pictures[key] = s; return s;
        }
        /// The id a taskbar shortcut carries, if any.
        public static string LinkId(string lnk) { try { return Text(Store_(lnk), Model, 5); } catch { return ""; } }
        static List<Jump> Listed(string id)
        {
            var l = new List<Jump>(); var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Recent), "CustomDestinations", Hash(id) + ".customDestinations-ms"); bool own = false;
            try
            {
                if (File.Exists(f))
                {
                    var b = File.ReadAllBytes(f); int at = 12, groups = b.Length >= 12 ? BitConverter.ToInt32(b, 4) : 0; own = groups > 0; Func<int> next = delegate { int v = BitConverter.ToInt32(b, at); at += 4; return v; }; var late = new List<Jump>();
                    for (int g = 0; g < groups && at + 8 <= b.Length; g++)
                    {
                        int kind = next(); string name = "Tasks";
                        if (kind == 1) { int which = next(); own = true; l.AddRange(Documents(id, which == 1 ? 1 : 0, which == 1 ? "Frequent" : "Recent")); }
                        else
                        {
                            if (kind == 0) { int c = BitConverter.ToUInt16(b, at); at += 2; name = Encoding.Unicode.GetString(b, at, c * 2); at += c * 2; if (name.StartsWith("@")) { var s = new StringBuilder(512); if (SHLoadIndirectString(name, s, 512, IntPtr.Zero) == 0) name = s.ToString(); } own = true; }
                            int n = next(), took = 0; for (int i = 0; i < n; i++)
                            {
                                var clsid = new byte[16]; Array.Copy(b, at, clsid, 0, 16); at += 16; var rest = new byte[b.Length - at]; Array.Copy(b, at, rest, 0, rest.Length); var st = SHCreateMemStream(rest, rest.Length); var o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(clsid))); if (((IPersistStream)o).Load(st) != 0) return l;
                                var pos = Marshal.AllocHGlobal(8); st.Seek(0, 1, pos); at += (int)Marshal.ReadInt64(pos); Marshal.FreeHGlobal(pos); var j = kind == 2 ? Link(o, name) : Link(o, name) ?? FileOf(o, name); if (j != null && (kind == 2 || took++ < 10)) { j.Task = kind == 2; (kind == 2 ? late : l).Add(j); }
                            }
                        }
                        if (at + 4 > b.Length || (uint)next() != 0xBABFFBABu) break;
                    }
                    l.AddRange(late);
                }
            }
            catch (Exception e) { Store.Log("jump list " + id + ": " + e.Message); }
            if (!own) { bool places = id == "Microsoft.Windows.Explorer"; l.InsertRange(0, Documents(id, places ? 1 : 0, places ? "Frequent" : "Recent")); } return l;
        }
        public static void Open(string id, Jump j)
        {
            Side(delegate
            {
                uint pid; if (j.File != "")
                {
                    if (Packaged(id)) { var it = Item(j.File); IntPtr a; Guid g = new Guid("b63ea76d-1f85-456f-a19c-48159efa858b"); if (it != null && SHCreateShellItemArrayFromShellItem(it, ref g, out a) == 0) { int hr = Manager().ActivateForFile(id, a, null, out pid); Marshal.Release(a); if (hr == 0) return; } }
                    else { var exe = Target(id); if (exe != "" && !Directory.Exists(j.File)) { AppTracker.Launch(exe, "\"" + j.File + "\""); return; } } AppTracker.Launch(j.File); return;
                }
                if (Packaged(id) && !File.Exists(j.Exe)) { int hr = Manager().ActivateApplication(id, j.Args, 0, out pid); if (hr != 0) Store.Log("task " + id + ": " + hr.ToString("X")); return; }
                try { Process.Start(new ProcessStartInfo(j.Exe, j.Args) { UseShellExecute = true, WorkingDirectory = Directory.Exists(j.Dir) ? j.Dir : "" }); } catch (Exception e) { Store.Log("task " + j.Name + ": " + e.Message); }
            });
        }
        static IApplicationActivationManager Manager() { return (IApplicationActivationManager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"))); }
    }
}
