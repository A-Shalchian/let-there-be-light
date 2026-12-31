using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;

namespace LetThereBeLight
{
    // Windows reports that the laptop level changed, but not who changed it. This tells a person apart from this app and from power saving.
    sealed class KeyFilter
    {
        public const int Wait = 300, Own = 1500, Calm = 2500, Snap = 3;

        sealed class Change { public long At; public int Level; public bool ByUser; }

        readonly object gate = new object();
        readonly List<Change> heard = new List<Change>(), wrote = new List<Change>();
        long calm;
        bool dark;
        int level;

        public bool Waiting { get { lock (gate) return heard.Count > 0; } }

        public void Settle(int now, bool fresh = false)
        {
            lock (gate)
            {
                if (fresh) heard.Clear();
                if (heard.Count == 0) level = now;
            }
        }

        public void Wrote(int to, long at)
        {
            lock (gate)
            {
                wrote.RemoveAll(w => at - w.At > Own);
                if (wrote.Count == 0) wrote.Add(new Change { At = at, Level = heard.Count > 0 ? heard[heard.Count - 1].Level : level });
                wrote.Add(new Change { At = at, Level = to });
                if (heard.Count > 0) heard.Add(wrote[wrote.Count - 1]); else level = to;
            }
        }

        public bool Heard(int to, long at) => Heard(to, at, out _);

        public bool Heard(int to, long at, out bool byUser)
        {
            lock (gate)
            {
                wrote.RemoveAll(w => at - w.At > Own);
                bool own = wrote.Count > 0 && to >= wrote.Min(w => w.Level) - Snap && to <= wrote.Max(w => w.Level) + Snap;
                byUser = !own && !dark && at >= calm;
                heard.Add(new Change { At = at, Level = to, ByUser = byUser });
                return !own && !dark;
            }
        }

        public void Power(long at)
        {
            lock (gate)
            {
                calm = Math.Max(calm, at + Calm);
                foreach (var h in heard) h.ByUser = false;
            }
        }

        public void Display(bool on, long at)
        {
            lock (gate) dark = !on;
            Power(at);
        }

        public bool Pass(long now, Func<int, int> slider, out int by)
        {
            by = 0;
            bool byUser = false;
            lock (gate)
            {
                while (heard.Count > 0 && now - heard[0].At >= Wait)
                {
                    if (heard[0].ByUser)
                    {
                        by += slider(heard[0].Level) - slider(level);
                        byUser = true;
                    }
                    level = heard[0].Level;
                    heard.RemoveAt(0);
                }
            }
            return byUser;
        }
    }

    sealed class BrightnessKeys : IDisposable
    {
        readonly Engine engine;
        readonly Auto auto;
        readonly KeyFilter filter = new KeyFilter();
        readonly PanelWatch watch = new PanelWatch();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 100 };
        volatile string panel;

        public event Action Moved;

        public BrightnessKeys(Engine engine, Auto auto, Action<Action> ui)
        {
            this.engine = engine;
            this.auto = auto;
            engine.PanelWritten += OnWritten;
            watch.Heard += (id, level) => { long at = clock.ElapsedMilliseconds; ui(() => { Hear(id, level, at); timer.Enabled = filter.Waiting; }); };
            watch.Power += () => Power(clock.ElapsedMilliseconds);
            watch.Charger += engine.Charger;
            watch.Saver += engine.PowerSaver;
            watch.Display += on => filter.Display(on, clock.ElapsedMilliseconds);
            timer.Tick += (s, e) => { Pass(clock.ElapsedMilliseconds); timer.Enabled = filter.Waiting; };
        }

        void OnWritten(string id, int level) { if (id == panel) filter.Wrote(level, clock.ElapsedMilliseconds); }

        public void Calm() => Power(clock.ElapsedMilliseconds);
        internal void Power(long at) => filter.Power(at);

        public void Check() => watch.Want(Find());

        internal bool Find()
        {
            string id = null;
            int level = 0;
            if (Settings.BrightnessKeys || Settings.PutBack) engine.Panel(out id, out level);
            if (id != null) filter.Settle(level, id != panel);
            panel = id;
            return id != null;
        }

        internal void Hear(string id, int level, long at)
        {
            if (id == panel && filter.Heard(level, at, out bool byUser) && engine.Heard(id, level, byUser)) Moved?.Invoke();
        }

        internal void Pass(long now)
        {
            string id = panel;
            if (id == null || !filter.Pass(now, raw => engine.SliderOf(id, raw), out int by) || !Settings.BrightnessKeys) return;
            var screens = engine.Snapshot().Where(d => d.Ok && !Settings.Hidden(d.Id)).ToList();
            var to = engine.Spread.Follow(screens.Where(d => !d.Internal).ToDictionary(d => d.Id, d => d.Value), by);
            foreach (var d in screens)
            {
                int value = d.Internal ? d.Value : to[d.Id];
                if (d.Id == id) engine.Spread.Put(id, value);
                if (d.Internal ? d.Id != id : by == 0 || !engine.Set(d.Id, value)) continue;
                auto.Learn(d.Id, value);
            }
            Moved?.Invoke();
        }

        public void Dispose()
        {
            engine.PanelWritten -= OnWritten;
            timer.Dispose();
            watch.Want(false);
        }
    }

    sealed class PanelWatch
    {
        public event Action<string, int> Heard;
        public event Action Power, Charger, Saver;
        public event Action<bool> Display;

        static readonly Guid source = new Guid("5d3e9a59-e9d5-4b00-a6bd-ff34ff516548");
        static readonly Guid[] savers = { new Guid("e00958c0-c213-4ace-ac77-fecced2eeea5"), new Guid("550e8400-e29b-41d4-a716-446655440000") };

        internal string Query = "SELECT * FROM WmiMonitorBrightnessEvent";
        readonly object turn = new object();
        readonly List<PowerNotice> notices = new List<PowerNotice>();
        volatile ManagementEventWatcher watcher;
        volatile bool wanted;

        public bool Running => watcher != null;

        // WMI can take seconds to answer, so the window never waits for it.
        public void Want(bool on)
        {
            wanted = on;
            if (on != Running) ThreadPool.QueueUserWorkItem(_ => Apply());
        }

        void Apply()
        {
            lock (turn)
            {
                if (wanted && watcher == null) Begin();
                else if (!wanted && watcher != null) End();
            }
        }

        void Begin()
        {
            var fresh = new ManagementEventWatcher(@"root\wmi", Query);
            try
            {
                fresh.EventArrived += OnEvent;
                fresh.Stopped += (s, e) => ThreadPool.QueueUserWorkItem(_ => { lock (turn) if (watcher == s) End(); });
                watcher = fresh;
                notices.Add(new PowerNotice(PowerNotice.Screens, state => Display?.Invoke(state == Wake.On)));
                notices.Add(Notice(source, () => Charger?.Invoke()));
                notices.AddRange(savers.Select(saver => Notice(saver, () => Saver?.Invoke())));
                if (notices.Count(n => n.Works) < 3) { End(); return; }
                fresh.Start();
            }
            catch (Exception e) when (e is ManagementException || e is COMException || e is UnauthorizedAccessException)
            {
                Debug.WriteLine(e);
                End();
            }
        }

        PowerNotice Notice(Guid what, Action changed)
        {
            int? last = null;
            return new PowerNotice(what, state =>
            {
                Power?.Invoke();
                if (last != null && last != state) changed();
                last = state;
            });
        }

        void End()
        {
            var old = watcher;
            watcher = null;
            foreach (var notice in notices) notice.Dispose();
            notices.Clear();
            try
            {
                old.Stop();
                old.Dispose();
            }
            catch (Exception e) when (e is ManagementException || e is COMException) { Debug.WriteLine(e); }
        }

        void OnEvent(object s, EventArrivedEventArgs e)
        {
            try
            {
                using (var news = e.NewEvent)
                    if (news["InstanceName"] is string id && news["Brightness"] is byte level) Heard?.Invoke(Hardware.Clean(id), level);
            }
            catch (ManagementException x) { Debug.WriteLine(x); }
        }
    }
}
