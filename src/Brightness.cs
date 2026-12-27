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

    sealed class WriteQueue
    {
        readonly Dictionary<string, int> values = new Dictionary<string, int>();
        readonly Queue<string> order = new Queue<string>();

        public void Put(string id, int value)
        {
            if (!values.ContainsKey(id)) order.Enqueue(id);
            values[id] = value;
        }

        public bool Take(out string id, out int value)
        {
            id = order.Count > 0 ? order.Dequeue() : null;
            value = 0;
            if (id == null) return false;
            value = values[id];
            values.Remove(id);
            return true;
        }

        public bool Holds(string id) => values.ContainsKey(id);
    }

    sealed class Engine : IDisposable
    {
        readonly object gate = new object();
        readonly AutoResetEvent signal = new AutoResetEvent(false);
        readonly WriteQueue pending = new WriteQueue();
        readonly Dictionary<string, long> touched = new Dictionary<string, long>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Timer delayed, retry;
        List<Display> displays = new List<Display>();
        readonly Dictionary<string, Display> known = new Dictionary<string, Display>();
        readonly Dictionary<string, int> refused = new Dictionary<string, int>();
        readonly Hardware hardware;
        internal int[] Retries = { 3000, 10000, 30000 };
        internal int Quiet = 5000;
        const int Enough = 3;
        int failures;
        bool retrying;
        long quietUntil, planned;
        volatile bool stop;
        volatile bool wantRefresh = true;
        long lastRefresh = -100000;

        public event Action Changed;
        public event Action<string> WriteFailed;

        public Engine(Hardware hardware = null)
        {
            this.hardware = hardware ?? new Hardware();
            delayed = new Timer(_ => ScanNow(), null, Timeout.Infinite, Timeout.Infinite);
            retry = new Timer(_ => { lock (gate) retrying = false; ScanNow(); }, null, Timeout.Infinite, Timeout.Infinite);
        }

        void ScanNow()
        {
            wantRefresh = true;
            signal.Set();
        }

        public void Start()
        {
            var worker = new Thread(Work) { IsBackground = true, Name = "brightness" };
            worker.Start();
            signal.Set();
        }

        public List<Display> Snapshot()
        {
            lock (gate)
                return displays.Select(d => new Display { Id = d.Id, Name = d.Name, Internal = d.Internal, Ok = d.Ok, Value = d.Value }).ToList();
        }

        public bool Set(string id, int value, bool byUser = true)
        {
            value = Math.Max(0, Math.Min(100, value));
            lock (gate)
            {
                var d = displays.Find(x => x.Id == id);
                if (d == null || !d.Ok) return false;
                if (d.Value == value) return true;
                if (!byUser && refused.TryGetValue(id, out int times) && times >= Enough) return false;
                d.Value = value;
                pending.Put(id, value);
                touched[id] = clock.ElapsedMilliseconds;
            }
            signal.Set();
            return true;
        }

        public void Refresh(int delayMs = 0)
        {
            lock (gate)
            {
                long now = clock.ElapsedMilliseconds, due = Math.Max(now + delayMs, quietUntil);
                if (due <= now) ScanNow();
                else if (due > planned)
                {
                    planned = due;
                    delayed.Change(due - now, Timeout.Infinite);
                }
            }
        }

        public void Woke()
        {
            lock (gate) quietUntil = clock.ElapsedMilliseconds + Quiet;
            Search();
        }

        public void Search(int delayMs = 0)
        {
            lock (gate)
            {
                refused.Clear();
                failures = 0;
                retrying = false;
                retry.Change(Timeout.Infinite, Timeout.Infinite);
            }
            Refresh(delayMs);
        }

        void PlanRetry(bool complete)
        {
            lock (gate)
            {
                if (complete)
                {
                    failures = 0;
                    retrying = false;
                    retry.Change(Timeout.Infinite, Timeout.Infinite);
                }
                else if (!retrying && failures < Retries.Length)
                {
                    retrying = true;
                    retry.Change(Math.Max(Retries[failures++], quietUntil - clock.ElapsedMilliseconds), Timeout.Infinite);
                }
            }
        }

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
                    bool complete = false;
                    try { complete = Scan(); } catch (Exception e) { Debug.WriteLine(e); }
                    PlanRetry(complete);
                    Changed?.Invoke();
                }
                try { while (!stop && WriteNext()) { } }
                catch (Exception e) { Debug.WriteLine(e); Refresh(1000); }
            }
            Release(displays);
        }

        bool WriteNext()
        {
            Display d;
            string id;
            int value;
            lock (gate)
            {
                if (!pending.Take(out id, out value)) return false;
                d = displays.Find(x => x.Id == id);
            }
            if (d == null) return true;
            bool sent = Write(d, value);
            if (!sent)
            {
                Thread.Sleep(60);
                sent = Write(d, value);
            }
            lock (gate)
            {
                refused.TryGetValue(id, out int times);
                if (sent) refused.Remove(id); else refused[id] = times + 1;
            }
            if (!sent)
            {
                WriteFailed?.Invoke(id);
                Refresh(500);
            }
            return true;
        }

        bool Write(Display d, int value) => d.Internal
            ? hardware.PutPanel(d.Id, value)
            : d.Max > 0 && d.Handle != Hardware.None && hardware.Put(d.Handle, (uint)Math.Round(value * d.Max / 100.0));

        bool Scan()
        {
            var old = displays;
            var found = new List<Display>();
            bool complete;
            try { complete = Scan(found); } catch { Release(found); throw; }
            Release(old);
            return complete;
        }

        bool Scan(List<Display> found)
        {
            long started = clock.ElapsedMilliseconds;
            var names = hardware.Names();
            var levels = hardware.Panels();
            var monitors = hardware.Monitors();
            bool complete = monitors.Count > 0;

            foreach (var h in monitors)
            {
                var keys = hardware.Keys(h);
                var handles = hardware.Open(h);
                if (handles == null)
                {
                    complete = false;
                    handles = keys.Select(k => Hardware.None).ToArray();
                }
                for (int i = 0; i < handles.Length; i++)
                {
                    string key = i < keys.Count ? keys[i] : h + ":" + i;
                    var d = new Display { Id = key, Handle = handles[i] };
                    found.Add(d);
                    known.TryGetValue(key, out var last);
                    bool panel = levels.TryGetValue(key, out int level);
                    d.Internal = panel || last?.Internal == true;
                    d.Name = d.Internal ? "Laptop" : names.TryGetValue(key, out string n) ? n : "Monitor";
                    if (panel) { d.Value = level; d.Ok = true; }
                    else if (d.Internal || !Read(d))
                    {
                        complete = false;
                        if (last != null) { d.Max = last.Max; d.Value = last.Value; d.Ok = true; }
                    }
                }
            }

            found.Sort((a, b) => a.Internal != b.Internal ? a.Internal.CompareTo(b.Internal) : string.CompareOrdinal(a.Id, b.Id));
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
                    if (before != null && (userMoved || pending.Holds(d.Id))) d.Value = before.Value;
                }
                displays = found;
                foreach (var d in found.Where(d => d.Ok)) known[d.Id] = d;
            }
            Interlocked.Exchange(ref lastRefresh, clock.ElapsedMilliseconds);
            return complete;
        }

        bool Read(Display d)
        {
            if (d.Handle == Hardware.None) return false;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (attempt > 0) Thread.Sleep(60);
                if (!hardware.Get(d.Handle, out uint current, out uint max) || max == 0) continue;
                d.Max = max;
                d.Value = (int)Math.Round(Math.Min(current, max) * 100.0 / max);
                d.Ok = true;
                return true;
            }
            return false;
        }

        void Release(List<Display> list)
        {
            foreach (var d in list)
                if (d.Handle != Hardware.None) hardware.Close(d.Handle);
        }

        public void Dispose()
        {
            stop = true;
            signal.Set();
        }
    }

    class Hardware
    {
        public static readonly IntPtr None = new IntPtr(-1);
        Dictionary<string, ManagementObject> panels = new Dictionary<string, ManagementObject>();

        public virtual List<IntPtr> Monitors() => Native.Monitors();
        public virtual List<string> Keys(IntPtr monitor) => Native.Keys(monitor);
        public virtual bool Get(IntPtr handle, out uint current, out uint max) => Native.GetVCPFeatureAndVCPFeatureReply(handle, 0x10, IntPtr.Zero, out current, out max);
        public virtual bool Put(IntPtr handle, uint value) => Native.SetVCPFeature(handle, 0x10, value);
        public virtual void Close(IntPtr handle) => Native.DestroyPhysicalMonitor(handle);

        public virtual IntPtr[] Open(IntPtr monitor)
        {
            if (!Native.GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count == 0) return null;
            var physical = new Native.PhysicalMonitor[count];
            return Native.GetPhysicalMonitorsFromHMONITOR(monitor, count, physical) ? physical.Select(p => p.Handle).ToArray() : null;
        }

        public virtual bool PutPanel(string id, int value)
        {
            if (!panels.TryGetValue(id, out var panel)) return false;
            try
            {
                panel.InvokeMethod("WmiSetBrightness", new object[] { 0u, (byte)value });
                return true;
            }
            catch (ManagementException) { return false; }
            catch (COMException) { return false; }
        }

        static string Clean(object instance)
        {
            string s = ((string)instance).ToUpperInvariant();
            int cut = s.LastIndexOf('_');
            return cut > 0 ? s.Substring(0, cut) : s;
        }

        static string Decode(object raw) =>
            raw is ushort[] a ? new string(a.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim() : "";

        public virtual Dictionary<string, string> Names()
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

        public virtual Dictionary<string, int> Panels()
        {
            var map = new Dictionary<string, int>();
            Query("SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness WHERE Active = TRUE",
                o => map[Clean(o["InstanceName"])] = (byte)o["CurrentBrightness"]);
            var fresh = new Dictionary<string, ManagementObject>();
            if (map.Count > 0)
                Query("SELECT * FROM WmiMonitorBrightnessMethods WHERE Active = TRUE", o => fresh[Clean(o["InstanceName"])] = (ManagementObject)o.Clone());
            if (fresh.Count == 0) return map;
            foreach (var p in panels.Values) p.Dispose();
            panels = fresh;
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
