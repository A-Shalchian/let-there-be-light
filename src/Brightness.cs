using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace LetThereBeLight
{
    sealed class Display
    {
        public string Id;
        public string Name;
        public bool Internal;
        public bool Ok, Answered, Skipped;
        public Why Why;
        public int Value;
        internal IntPtr Handle;
        internal uint Max;
        internal uint Raw;
    }

    struct Limits
    {
        public const int Gap = 10;
        public static readonly Limits None = new Limits(0, 100);
        public readonly int Low, High;

        public Limits(int low, int high) { Low = low; High = high; }

        public bool Good => Low >= 0 && High <= 100 && High - Low >= Gap;
        public bool Any => Low != 0 || High != 100;

        public static Limits Load(string text)
        {
            var parts = text.Split(',');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int low) || !int.TryParse(parts[1], out int high)) return None;
            var read = new Limits(low, high);
            return read.Good ? read : None;
        }

        public uint ToRaw(int value, uint max) => (uint)Math.Round((Low + value * (High - Low) / 100.0) * max / 100.0);

        public uint Within(uint raw, uint max) => Math.Max(ToRaw(0, max), Math.Min(ToRaw(100, max), raw));

        // Several slider values can share one hardware step, so a slider that already fits stays where it is.
        public int ToSlider(uint raw, uint max, int? now)
        {
            if (now != null && ToRaw(now.Value, max) == raw) return now.Value;
            double percent = Math.Min(raw, max) * 100.0 / max;
            return (int)Math.Round(Any ? Math.Max(0, Math.Min(100, (percent - Low) * 100 / (High - Low))) : percent);
        }
    }

    // Remembers where each screen would be if a slider could go past its ends, so the difference comes back after 0% or 100%.
    sealed class Spread
    {
        readonly Dictionary<string, int> spots = new Dictionary<string, int>();

        static int Inside(int spot) => Math.Max(0, Math.Min(100, spot));

        // A screen that is not where it was left was moved alone, and that is the new difference.
        void Check(Dictionary<string, int> levels)
        {
            if (levels.Any(l => spots.TryGetValue(l.Key, out int spot) && Inside(spot) != l.Value)) spots.Clear();
            foreach (var l in levels) if (!spots.ContainsKey(l.Key)) spots[l.Key] = l.Value;
        }

        public Dictionary<string, int> Follow(Dictionary<string, int> levels, int by)
        {
            Check(levels);
            return levels.Keys.ToList().ToDictionary(id => id, id => Inside(spots[id] += by));
        }

        public void Put(string id, int level) => spots[id] = level;

        public Dictionary<string, int> Move(Dictionary<string, int> levels, int by)
        {
            if (levels.Count == 0) return levels;
            Check(levels);
            var now = levels.Keys.Select(id => spots[id]).ToList();
            return Follow(levels, Math.Max(-now.Max(), Math.Min(100 - now.Min(), by)));
        }

        public static int Middle(IEnumerable<int> levels) => (int)Math.Floor(levels.Average() + 0.5);

        public Dictionary<string, int> MoveTo(Dictionary<string, int> levels, int middle)
        {
            if (levels.Count == 0) return levels;
            Check(levels);
            var now = levels.Keys.Select(id => spots[id]).ToList();
            int least = -now.Max(), most = 100 - now.Min();
            int by = middle <= 0 ? least : middle >= 100 ? most
                : Enumerable.Range(least, most - least + 1).OrderBy(Math.Abs).First(shift => Middle(now.Select(spot => Inside(spot + shift))) == middle);
            return Follow(levels, by);
        }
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
        readonly Dictionary<string, int> tries = new Dictionary<string, int>();
        readonly HashSet<string> dead = new HashSet<string>();
        readonly Dictionary<string, Limits> limits = new Dictionary<string, Limits>();
        readonly HashSet<string> returning = new HashSet<string>();
        HashSet<string> leave = new HashSet<string>();
        readonly HashSet<string> failed = new HashSet<string>();
        string writing;
        bool putBack, asleep;
        readonly Hardware hardware;
        internal int[] Retries = { 3000, 10000, 30000 };
        internal int Quiet = 5000;
        const int Enough = 3, Burst = 300, Settling = 1500;
        bool retrying;
        long quietUntil, planned, panelMoved = -Burst, saverMoved = -Settling;
        Display beforeMove;
        volatile bool stop;
        volatile bool wantRefresh = true;
        long lastRefresh = -100000;

        public readonly Spread Spread = new Spread();
        public event Action Changed;
        public event Action<string> WriteFailed, Forgot;
        public event Action<string, int> PanelWritten;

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
                return displays.Select(d => new Display { Id = d.Id, Name = d.Name, Internal = d.Internal, Ok = d.Ok, Answered = d.Max > 0, Skipped = d.Skipped, Value = d.Value }).ToList();
        }

        public bool Set(string id, int value, bool byUser = true)
        {
            value = Math.Max(0, Math.Min(100, value));
            lock (gate)
            {
                failed.Remove(id);
                var d = displays.Find(x => x.Id == id);
                if (d == null || !d.Ok || leave.Contains(id)) return false;
                if (d.Value == value)
                {
                    if (byUser && known.TryGetValue(id, out var last) && last.Value != value) returning.Remove(id);
                    return true;
                }
                if (!byUser && refused.TryGetValue(id, out int times) && times >= Enough) return false;
                returning.Remove(id);
                d.Value = value;
                pending.Put(id, value);
                touched[id] = clock.ElapsedMilliseconds;
            }
            signal.Set();
            return true;
        }

        public List<string> Unwritten(ICollection<string> ids, int patience)
        {
            for (var wait = Stopwatch.StartNew(); ; Thread.Sleep(15))
                lock (gate)
                {
                    bool busy = ids.Any(id => pending.Holds(id) || writing == id);
                    if (!busy || wait.ElapsedMilliseconds > patience) return ids.Where(id => failed.Contains(id) || pending.Holds(id) || writing == id).ToList();
                }
        }

        public void Limit(string id, Limits to, bool move)
        {
            lock (gate)
            {
                limits[id] = to;
                var d = displays.Find(x => x.Id == id);
                if (d == null) return;
                if (move && d.Ok) pending.Put(id, d.Value);
                else if (d.Max > 0)
                {
                    d.Value = to.ToSlider(d.Raw, d.Max, null);
                    if (known.TryGetValue(id, out var last)) last.Value = d.Value;
                }
                touched[id] = clock.ElapsedMilliseconds;
            }
            signal.Set();
        }

        public void PutBack(bool on, HashSet<string> hidden)
        {
            lock (gate)
            {
                bool shown = leave.Any(id => !hidden.Contains(id));
                putBack = on;
                leave = hidden;
                if (shown) Refresh();
            }
        }

        public void Panel(out string id, out int level)
        {
            lock (gate)
            {
                var d = displays.Find(x => x.Internal && x.Ok);
                id = d?.Id;
                level = d == null ? 0 : (int)d.Raw;
            }
        }

        public bool Heard(string id, int level, bool byUser)
        {
            lock (gate)
            {
                var d = displays.Find(x => x.Id == id && x.Internal && x.Ok);
                if (d == null || pending.Holds(id)) return false;
                d.Raw = (uint)level;
                d.Value = LimitsOf(id).ToSlider(d.Raw, 100, d.Value);
                if (byUser) returning.Remove(id);
                if (!returning.Contains(id) && known.TryGetValue(id, out var last))
                {
                    long now = clock.ElapsedMilliseconds;
                    if (now - panelMoved >= Burst) beforeMove = new Display { Id = id, Internal = true, Max = last.Max, Value = last.Value, Raw = last.Raw };
                    panelMoved = now;
                    last.Raw = d.Raw;
                    last.Value = d.Value;
                }
                touched[id] = clock.ElapsedMilliseconds;
                return true;
            }
        }

        public int SliderOf(string id, int level) => LimitsOf(id).ToSlider((uint)level, 100, null);

        Limits LimitsOf(string id)
        {
            lock (gate) return limits.TryGetValue(id, out var found) ? found : Limits.None;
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

        // What a monitor says while the screens are off is not remembered, or a level it already forgot would replace the real one.
        public void Slept()
        {
            lock (gate)
            {
                asleep = true;
                Expect();
            }
        }

        void Expect() => returning.UnionWith(known.Keys);

        // Windows can change the laptop level a moment before it says that the charger did it.
        public void Charger()
        {
            lock (gate)
            {
                string id = displays.Find(x => x.Internal && x.Ok)?.Id;
                if (id == null || !known.ContainsKey(id) || clock.ElapsedMilliseconds - saverMoved < Settling) return;
                if (beforeMove?.Id == id && clock.ElapsedMilliseconds - panelMoved < Burst) known[id] = beforeMove;
                returning.Add(id);
            }
            Refresh(Settling);
        }

        // Saving power is a reason to be darker, so that level stays.
        public void PowerSaver()
        {
            lock (gate)
            {
                saverMoved = clock.ElapsedMilliseconds;
                returning.RemoveWhere(id => known.TryGetValue(id, out var last) && last.Internal);
            }
        }

        public void Woke()
        {
            lock (gate)
            {
                quietUntil = clock.ElapsedMilliseconds + Quiet;
                Expect();
                asleep = false;
            }
            Search();
        }

        public void Search(int delayMs = 0)
        {
            lock (gate)
            {
                refused.Clear();
                tries.Clear();
                retrying = false;
                retry.Change(Timeout.Infinite, Timeout.Infinite);
            }
            Refresh(delayMs);
        }

        int Tries(string id) => tries.TryGetValue(id, out int n) ? n : 0;

        bool Spent(string id)
        {
            lock (gate) return !retrying && Tries(id) >= Retries.Length;
        }

        void PlanRetry(HashSet<string> missing)
        {
            lock (gate)
            {
                if (missing == null) missing = new HashSet<string>(tries.Keys) { "" };
                foreach (var id in tries.Keys.Except(missing).ToList()) tries.Remove(id);
                if (missing.Count == 0)
                {
                    retrying = false;
                    retry.Change(Timeout.Infinite, Timeout.Infinite);
                    return;
                }
                int next = missing.Min(id => Tries(id));
                if (retrying || next >= Retries.Length) return;
                retrying = true;
                foreach (var id in missing) tries[id] = Tries(id) + 1;
                retry.Change(Math.Max(Retries[next], quietUntil - clock.ElapsedMilliseconds), Timeout.Infinite);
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
                    HashSet<string> missing = null;
                    try { missing = Scan(); } catch (Exception e) { Debug.WriteLine(e); }
                    PlanRetry(missing);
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
                d = leave.Contains(id) ? null : displays.Find(x => x.Id == id);
                writing = d == null ? null : id;
            }
            if (d == null) return true;
            bool sent = Write(d, value);
            if (!sent)
            {
                Thread.Sleep(60);
                sent = Write(d, value);
            }
            bool back = false;
            lock (gate)
            {
                writing = null;
                if (!sent) failed.Add(id);
                refused.TryGetValue(id, out int times);
                if (sent)
                {
                    refused.Remove(id);
                    dead.Remove(id);
                    if (known.TryGetValue(id, out var last)) { last.Value = value; last.Raw = d.Raw; }
                    back = !d.Ok;
                    d.Ok = true;
                }
                else refused[id] = times + 1;
            }
            if (back) Changed?.Invoke();
            if (!sent)
            {
                WriteFailed?.Invoke(id);
                Refresh(500);
            }
            return true;
        }

        bool Asleep { get { lock (gate) return asleep; } }

        bool Left(string id)
        {
            lock (gate) return leave.Contains(id);
        }

        bool Write(Display d, int value) => Send(d, LimitsOf(d.Id).ToRaw(value, d.Max));

        bool Send(Display d, uint raw)
        {
            bool sent = d.Internal ? SendPanel(d.Id, (int)raw) : d.Max > 0 && d.Handle != Hardware.None && hardware.Put(d.Handle, raw);
            if (sent) d.Raw = raw;
            return sent;
        }

        // Told twice, because the call can take longer than the time in which an echo is expected.
        bool SendPanel(string id, int level)
        {
            PanelWritten?.Invoke(id, level);
            bool sent = hardware.PutPanel(id, level);
            PanelWritten?.Invoke(id, level);
            return sent;
        }

        bool Resend(Display d, Display last)
        {
            if (!Send(d, LimitsOf(d.Id).Within(last.Raw, last.Max))) return false;
            lock (gate) returning.Remove(d.Id);
            return true;
        }

        bool Returned(Display d, Display last)
        {
            bool ours, kept = d.Raw == LimitsOf(d.Id).Within(last.Raw, last.Max);
            lock (gate)
            {
                if (!returning.Contains(d.Id)) return true;
                ours = putBack && d.Max == last.Max && !leave.Contains(d.Id) && !pending.Holds(d.Id);
                if (ours && asleep) return false;
                if (!ours || kept) returning.Remove(d.Id);
            }
            if (kept) return true;
            if (!ours)
            {
                Forgot?.Invoke(d.Id);
                return true;
            }
            if (Resend(d, last)) return true;
            Thread.Sleep(60);
            if (Resend(d, last)) return true;
            bool spent = Spent(d.Id);
            lock (gate)
            {
                if (spent) returning.Remove(d.Id);
                return !returning.Contains(d.Id);
            }
        }

        HashSet<string> Scan()
        {
            var old = displays;
            var found = new List<Display>();
            HashSet<string> missing;
            try { missing = Scan(found); } catch { Release(found); throw; }
            Release(old);
            return missing;
        }

        HashSet<string> Scan(List<Display> found)
        {
            long started = clock.ElapsedMilliseconds;
            var names = hardware.Names();
            var levels = hardware.Panels();
            var monitors = hardware.Monitors();
            var missing = new HashSet<string>();
            HashSet<string> skip;
            lock (gate) skip = leave;
            if (monitors.Count == 0) missing.Add("");

            foreach (var h in monitors)
            {
                var keys = hardware.Keys(h);
                bool allHidden = keys.Count > 0 && keys.All(skip.Contains);
                var handles = allHidden ? null : hardware.Open(h);
                if (handles == null)
                {
                    if (keys.Count == 0) missing.Add("");
                    missing.UnionWith(keys.Where(k => !skip.Contains(k)));
                    handles = keys.Select(k => Hardware.None).ToArray();
                }
                for (int i = 0; i < handles.Length; i++)
                {
                    string key = i < keys.Count ? keys[i] : h + ":" + i;
                    var d = new Display { Id = key, Handle = handles[i] };
                    found.Add(d);
                    known.TryGetValue(key, out var last);
                    lock (gate) if (last != null && displays.All(x => x.Id != key)) returning.Add(key);
                    bool panel = levels.TryGetValue(key, out int level);
                    d.Internal = panel || last?.Internal == true;
                    d.Name = d.Internal ? "Laptop" : names.TryGetValue(key, out string n) ? n : "Monitor";
                    if (!panel && skip.Contains(key))
                    {
                        d.Skipped = true;
                        Forget(d);
                        continue;
                    }
                    if (d.Internal) d.Max = 100;
                    if (panel) { d.Raw = (uint)level; d.Ok = true; }
                    if (panel || (!d.Internal && Read(d)))
                    {
                        bool settled = last == null || Returned(d, last);
                        d.Value = LimitsOf(key).ToSlider(d.Raw, d.Max, last?.Value);
                        dead.Remove(key);
                        if (settled) lock (gate) known[key] = new Display { Internal = d.Internal, Max = d.Max, Value = d.Value, Raw = d.Raw };
                        else if (!Asleep) missing.Add(key);
                        continue;
                    }
                    missing.Add(key);
                    if (last == null) continue;
                    d.Max = last.Max;
                    d.Value = last.Value;
                    d.Raw = last.Raw;
                    bool spent = Spent(key), revived = !spent && dead.Contains(key) && !Left(key) && Resend(d, last);
                    lock (gate)
                    {
                        if (revived) { refused.Remove(key); dead.Remove(key); }
                        else if (spent && refused.ContainsKey(key)) dead.Add(key);
                    }
                    d.Ok = !dead.Contains(key);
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
                    if (before != null && !before.Skipped && (userMoved || pending.Holds(d.Id)))
                    {
                        d.Value = before.Value;
                        d.Raw = before.Raw;
                    }
                }
                displays = found;
            }
            Interlocked.Exchange(ref lastRefresh, clock.ElapsedMilliseconds);
            return missing;
        }

        // A level from before it was hidden must not be put back when the screen is shown again.
        void Forget(Display d)
        {
            lock (gate)
            {
                if (!d.Internal) known.Remove(d.Id);
                returning.Remove(d.Id);
                refused.Remove(d.Id);
                dead.Remove(d.Id);
            }
        }

        bool Read(Display d)
        {
            if (d.Handle == Hardware.None) return false;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (attempt > 0) Thread.Sleep(60);
                if (!hardware.Get(d.Handle, out uint current, out uint max) || max == 0) continue;
                d.Max = max;
                d.Raw = Math.Min(current, max);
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

        internal static string Clean(object instance)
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
                string key = Screens.Key(d.Id ?? "");
                if ((d.State & active) != 0 && key.Length > 0) keys.Add(key);
            }
            return keys;
        }

        public static HashSet<string> OnBasicDriver()
        {
            var ids = new HashSet<string>();
            var card = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
            var screen = card;
            for (uint i = 0; EnumDisplayDevices(null, i, ref card, 0); i++)
            {
                if (!IsBasic(card.Key)) continue;
                for (uint k = 0; EnumDisplayDevices(card.Name, k, ref screen, 1); k++) ids.Add(Screens.Key(screen.Id ?? ""));
            }
            return ids;
        }

        static bool IsBasic(string key)
        {
            const string root = @"\Registry\Machine\";
            int end = (key ?? "").LastIndexOf('\\');
            if (end < root.Length || !key.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return false;
            using (var k = Registry.LocalMachine.OpenSubKey(key.Substring(root.Length, end - root.Length) + @"\Video"))
                return string.Equals(k?.GetValue("Service") as string, "BasicDisplay", StringComparison.OrdinalIgnoreCase);
        }
    }
}
