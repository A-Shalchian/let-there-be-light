using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace LetThereBeLight
{
    sealed class Display
    {
        public string Id;
        public string Name;
        public bool Internal;
        public bool Ok;
        public int Value;
        internal IntPtr Handle;
        internal uint Max;
    }

    sealed class Engine : IDisposable
    {
        readonly object gate = new object();
        readonly AutoResetEvent signal = new AutoResetEvent(false);
        readonly Dictionary<string, int> pending = new Dictionary<string, int>();
        readonly Dictionary<string, long> touched = new Dictionary<string, long>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Timer delayed;
        List<Display> displays = new List<Display>();
        ManagementObject panel;
        volatile bool stop;
        volatile bool wantRefresh = true;
        long lastRefresh = -100000;

        public event Action Changed;

        public Engine()
        {
            delayed = new Timer(_ => { wantRefresh = true; signal.Set(); }, null, Timeout.Infinite, Timeout.Infinite);
            var worker = new Thread(Work) { IsBackground = true, Name = "brightness" };
            worker.Start();
            signal.Set();
        }

        public List<Display> Snapshot()
        {
            lock (gate)
                return displays.Select(d => new Display { Id = d.Id, Name = d.Name, Internal = d.Internal, Ok = d.Ok, Value = d.Value }).ToList();
        }

        public void Set(string id, int value)
        {
            value = Math.Max(0, Math.Min(100, value));
            lock (gate)
            {
                var d = displays.Find(x => x.Id == id);
                if (d == null || !d.Ok || d.Value == value) return;
                d.Value = value;
                pending[id] = value;
                touched[id] = clock.ElapsedMilliseconds;
            }
            signal.Set();
        }

        public void Refresh(int delayMs = 0) => delayed.Change(delayMs, Timeout.Infinite);

        public void RefreshIfStale()
        {
            if (clock.ElapsedMilliseconds - Interlocked.Read(ref lastRefresh) > 3000) Refresh();
        }

        void Work()
        {
            while (!stop)
            {
                signal.WaitOne();
                if (stop) break;
                if (wantRefresh)
                {
                    wantRefresh = false;
                    try { Scan(); } catch (Exception e) { Trace.WriteLine(e); }
                    Changed?.Invoke();
                }
                while (!stop && WriteNext()) { }
            }
            Release(displays);
        }

        bool WriteNext()
        {
            Display d;
            int value;
            lock (gate)
            {
                if (pending.Count == 0) return false;
                var next = pending.First();
                pending.Remove(next.Key);
                d = displays.Find(x => x.Id == next.Key);
                value = next.Value;
            }
            if (d == null) return true;
            if (!Write(d, value))
            {
                Thread.Sleep(60);
                if (!Write(d, value)) Refresh(500);
            }
            return true;
        }

        bool Write(Display d, int value)
        {
            if (!d.Internal) return Native.SetVCPFeature(d.Handle, 0x10, (uint)Math.Round(value * d.Max / 100.0));
            try
            {
                panel?.InvokeMethod("WmiSetBrightness", new object[] { 0u, (byte)value });
                return panel != null;
            }
            catch (ManagementException) { return false; }
            catch (COMException) { return false; }
        }

        void Scan()
        {
            long started = clock.ElapsedMilliseconds;
            var names = Names();
            var panels = Panels();
            var found = new List<Display>();
            List<Display> old;
            lock (gate) old = displays;
            Release(old);

            foreach (var h in Native.Monitors())
            {
                var keys = Native.Keys(h);
                if (!Native.GetNumberOfPhysicalMonitorsFromHMONITOR(h, out uint count) || count == 0) continue;
                var physical = new Native.PhysicalMonitor[count];
                if (!Native.GetPhysicalMonitorsFromHMONITOR(h, count, physical)) continue;
                for (int i = 0; i < physical.Length; i++)
                {
                    string key = i < keys.Count ? keys[i] : h + ":" + i;
                    var d = new Display { Id = key, Handle = physical[i].Handle };
                    if (panels.TryGetValue(key, out int level))
                    {
                        d.Internal = true;
                        d.Name = "Laptop";
                        d.Value = level;
                        d.Ok = true;
                    }
                    else
                    {
                        d.Name = names.TryGetValue(key, out string n) ? n : "Monitor";
                        Read(d);
                    }
                    found.Add(d);
                }
            }

            foreach (var same in found.GroupBy(d => d.Name).Where(x => x.Count() > 1))
            {
                int k = 1;
                foreach (var d in same) d.Name += " " + k++;
            }

            lock (gate)
            {
                foreach (var d in found)
                {
                    var before = displays.Find(x => x.Id == d.Id);
                    bool userMoved = touched.TryGetValue(d.Id, out long at) && at >= started - 400;
                    if (before != null && (userMoved || pending.ContainsKey(d.Id))) d.Value = before.Value;
                }
                displays = found;
            }
            Interlocked.Exchange(ref lastRefresh, clock.ElapsedMilliseconds);
        }

        static void Read(Display d)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (attempt > 0) Thread.Sleep(60);
                if (!Native.GetVCPFeatureAndVCPFeatureReply(d.Handle, 0x10, IntPtr.Zero, out uint current, out uint max) || max == 0) continue;
                d.Max = max;
                d.Value = (int)Math.Round(Math.Min(current, max) * 100.0 / max);
                d.Ok = true;
                return;
            }
        }

        static void Release(List<Display> list)
        {
            foreach (var d in list)
                if (d.Handle != IntPtr.Zero) Native.DestroyPhysicalMonitor(d.Handle);
        }

        static string Clean(object instance)
        {
            string s = ((string)instance).ToUpperInvariant();
            int cut = s.LastIndexOf('_');
            return cut > 0 ? s.Substring(0, cut) : s;
        }

        static string Decode(object raw) =>
            raw is ushort[] a ? new string(a.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim() : "";

        static Dictionary<string, string> Names()
        {
            var map = new Dictionary<string, string>();
            Query("SELECT InstanceName, UserFriendlyName, ManufacturerName FROM WmiMonitorID", o =>
            {
                string name = Decode(o["UserFriendlyName"]);
                string maker = Decode(o["ManufacturerName"]);
                if (name.Length < 6 && !name.StartsWith(maker, StringComparison.OrdinalIgnoreCase)) name = (maker + " " + name).Trim();
                map[Clean(o["InstanceName"])] = name.Length == 0 ? "Monitor" : name;
            });
            return map;
        }

        Dictionary<string, int> Panels()
        {
            var map = new Dictionary<string, int>();
            Query("SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness WHERE Active = TRUE",
                o => map[Clean(o["InstanceName"])] = (byte)o["CurrentBrightness"]);
            panel?.Dispose();
            panel = null;
            if (map.Count > 0)
                Query("SELECT * FROM WmiMonitorBrightnessMethods WHERE Active = TRUE", o => { if (panel == null) panel = (ManagementObject)o.Clone(); });
            return map;
        }

        static void Query(string wql, Action<ManagementObject> each)
        {
            try
            {
                using (var search = new ManagementObjectSearcher(@"root\wmi", wql))
                using (var results = search.Get())
                    foreach (ManagementObject o in results)
                        using (o) each(o);
            }
            catch (ManagementException) { }
            catch (COMException) { }
            catch (UnauthorizedAccessException) { }
        }

        public void Dispose()
        {
            stop = true;
            signal.Set();
        }
    }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Rect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PhysicalMonitor
        {
            public IntPtr Handle;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MonitorInfo
        {
            public int Size;
            public Rect Monitor, Work;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text;
            public int State;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }

        delegate bool MonitorProc(IntPtr monitor, IntPtr dc, ref Rect r, IntPtr data);

        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc proc, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr h, ref MonitorInfo info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice d, uint flags);
        [DllImport("dxva2.dll")] public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr h, out uint count);
        [DllImport("dxva2.dll")] public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr h, uint count, [Out] PhysicalMonitor[] list);
        [DllImport("dxva2.dll")] public static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte code, IntPtr type, out uint current, out uint max);
        [DllImport("dxva2.dll")] public static extern bool SetVCPFeature(IntPtr h, byte code, uint value);
        [DllImport("dxva2.dll")] public static extern bool DestroyPhysicalMonitor(IntPtr h);

        public static List<IntPtr> Monitors()
        {
            var list = new List<IntPtr>();
            MonitorProc add = (IntPtr m, IntPtr dc, ref Rect r, IntPtr data) => { list.Add(m); return true; };
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, add, IntPtr.Zero);
            return list;
        }

        public static List<string> Keys(IntPtr monitor)
        {
            var keys = new List<string>();
            var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (!GetMonitorInfo(monitor, ref info)) return keys;
            var d = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
            const uint interfaceName = 1;
            const int active = 1;
            for (uint i = 0; EnumDisplayDevices(info.Device, i, ref d, interfaceName); i++)
            {
                var parts = (d.Id ?? "").Replace(@"\\?\", "").Split('#');
                if ((d.State & active) != 0 && parts.Length >= 3)
                    keys.Add(string.Join(@"\", parts[0], parts[1], parts[2]).ToUpperInvariant());
            }
            return keys;
        }
    }
}
