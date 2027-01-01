using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LetThereBeLight
{
    sealed class Auto : IDisposable
    {
        public const int Fade = 60;
        readonly Engine engine;
        readonly Timer timer = new Timer { Interval = 30000 };
        readonly Dictionary<string, int> applied = new Dictionary<string, int>();
        readonly HashSet<string> held = new HashSet<string>();
        bool? wasOn;

        public Auto(Engine engine)
        {
            this.engine = engine;
            timer.Tick += (s, e) => Tick();
        }

        public static float Daylight(double now, int day, int night)
        {
            double sinceDay = (now - day + 1440) % 1440, length = (night - day + 1440) % 1440;
            if (length == 0) return 1;
            double darkest = Math.Max(0, 1 - (1440 - length) / Fade), brightest = Math.Min(1, length / Fade);
            return (float)(sinceDay < length
                ? Math.Min(1, darkest + sinceDay / Fade)
                : Math.Max(0, brightest - (sinceDay - length) / Fade));
        }

        internal Func<float> Now = () => Settings.BySun ? Sun.Daylight(DateTime.Now, Sun.Chosen(DateTime.Today)) : Daylight(DateTime.Now.TimeOfDay.TotalMinutes, Settings.Day, Settings.Night);

        public static int Blend(int day, int night, float daylight) => (int)Math.Round(night + (day - night) * daylight);

        public static void Teach(ref int day, ref int night, int value, float daylight)
        {
            if (daylight >= 0.5f) day = Clamp((value - night * (1 - daylight)) / daylight);
            else night = Clamp((value - day * daylight) / (1 - daylight));
        }

        static int Clamp(double v) => (int)Math.Round(Math.Max(0, Math.Min(100, v)));

        public void Tick()
        {
            timer.Enabled = Settings.Auto;
            bool switchedOn = Settings.Auto && wasOn == false;
            wasOn = Settings.Auto;
            if (!Settings.Auto) { Forget(); return; }
            float daylight = Now();
            bool fading = daylight > 0 && daylight < 1, waiting = FullScreen.Busy;
            if (!fading) held.Clear();
            var screens = engine.Snapshot().Where(d => d.Ok && !Settings.Hidden(d.Id)).ToList();
            foreach (var gone in applied.Keys.Where(id => screens.All(d => d.Id != id)).ToList()) applied.Remove(gone);
            foreach (var d in screens)
            {
                if (held.Contains(d.Id)) continue;
                if (!Settings.Levels(d.Id, out int day, out int night))
                {
                    if (daylight >= 0.5f) { day = d.Value; night = Clamp(Math.Max(10, d.Value * 0.55)); }
                    else { night = d.Value; day = Clamp(Math.Max(d.Value + 20, d.Value * 1.6)); }
                    Settings.SetLevels(d.Id, day, night);
                    Learn(d.Id, d.Value);
                    continue;
                }
                if (switchedOn)
                {
                    Teach(ref day, ref night, d.Value, daylight);
                    Settings.SetLevels(d.Id, day, night);
                }
                int target = Blend(day, night, daylight);
                // A screen that lost its level, for example in sleep, has nothing applied and gets it back even during a game.
                if (applied.TryGetValue(d.Id, out int last) && (waiting || last == target || (fading && Math.Abs(last - target) < 3))) continue;
                if (engine.Set(d.Id, target, false)) applied[d.Id] = target;
            }
            Settings.Flush();
        }

        public void Learn(string id, int value)
        {
            if (!Settings.Auto || !Settings.Levels(id, out int day, out int night)) return;
            float daylight = Now();
            Teach(ref day, ref night, value, daylight);
            Settings.SetLevels(id, day, night);
            applied[id] = value;
            if (Math.Abs(Blend(day, night, daylight) - value) > 1) held.Add(id);
        }

        public void Missed(string id) => applied.Remove(id);

        public void Forget()
        {
            applied.Clear();
            held.Clear();
        }

        public void Dispose() => timer.Dispose();
    }

    static class FullScreen
    {
        const int AnyApp = 2, Exclusive = 3, Presentation = 4;

        internal static Func<int> State = () => SHQueryUserNotificationState(out int state) == 0 ? state : 0;

        public static bool Game => State() == Exclusive;
        public static bool Busy => State() is int state && state >= AnyApp && state <= Presentation;

        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    }
}
