using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LetThereBeLight
{
    static class Settings
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string RunName = "LetThereBeLight";
        public static string Folder { get; private set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LetThereBeLight");
        static Dictionary<string, string> values = Load();
        static bool dirty;

        public static event Action Changed;

        static string FilePath => Path.Combine(Folder, "settings.ini");

        public static void Use(string folder)
        {
            Folder = folder;
            values = Load();
            dirty = false;
        }

        public static void Erase()
        {
            foreach (var name in new[] { "settings.ini", "design.txt", Crashes.FileName }) Files.Delete(Path.Combine(Folder, name));
            Files.Delete(Folder);
        }

        static Dictionary<string, string> Load()
        {
            var map = new Dictionary<string, string>();
            try
            {
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int cut = line.IndexOf('=');
                    if (cut > 0) map[Unescape(line.Substring(0, cut))] = line.Substring(cut + 1);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return map;
        }

        // Keys hold screen ids. A line break or an equals sign in one would break the file.
        static string Escape(string key) => key.Replace("%", "%25").Replace("=", "%3D").Replace("\r", "%0D").Replace("\n", "%0A");
        static string Unescape(string key) => key.Replace("%0A", "\n").Replace("%0D", "\r").Replace("%3D", "=").Replace("%25", "%");

        public static void Announce() => Changed?.Invoke();

        static string Get(string key, string fallback) => values.TryGetValue(key, out string v) ? v : fallback;

        static void Put(string key, string value)
        {
            if (Get(key, null) == value) return;
            if (value == null) values.Remove(key); else values[key] = value;
            dirty = true;
        }

        static void Choose(string key, string value)
        {
            Put(key, value);
            Flush();
            Changed?.Invoke();
        }

        public static void Flush()
        {
            if (!dirty) return;
            try
            {
                Directory.CreateDirectory(Folder);
                string file = FilePath, fresh = file + ".new";
                File.WriteAllLines(fresh, values.Select(v => Escape(v.Key) + "=" + v.Value));
                if (File.Exists(file)) File.Replace(fresh, file, null); else File.Move(fresh, file);
                dirty = false;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static string Theme { get => Get("theme", "Horizon"); set => Choose("theme", value); }
        public static string Look { get => Get("look", "auto"); set => Choose("look", value); }
        public static string Icon { get => Get("icon", "Dimmer"); set => Choose("icon", value); }
        public static bool Auto { get => Get("auto", "0") == "1"; set => Choose("auto", value ? "1" : "0"); }
        public static int Day { get => Minutes("day", 7 * 60); set => Choose("day", value.ToString()); }
        public static int Night { get => Minutes("night", 19 * 60); set => Choose("night", value.ToString()); }

        public static bool BySun { get => Get("sun", "0") == "1"; set { if (value) Put("city", City.ToString()); Choose("sun", value ? "1" : "0"); } }
        public static City City { get => Cities.Find(Get("city", "")) ?? Cities.Guess(); set => Choose("city", value.ToString()); }

        public const int EarliestNight = 12 * 60, LatestNight = 23 * 60;
        public static bool NightWaits { get => Get("nightwaits", "0") == "1"; set => Choose("nightwaits", value ? "1" : "0"); }
        public static int NightFrom { get => Math.Max(EarliestNight, Math.Min(LatestNight, Minutes("nightfrom", 20 * 60))); set => Choose("nightfrom", value.ToString()); }

        public static bool Shortcuts { get => Get("shortcuts", "0") == "1"; set => Choose("shortcuts", value ? "1" : "0"); }
        static readonly string[] shortcutKeys = { "brighter", "dimmer", "sliders" };
        public static Hotkey Shortcut(int which) => Hotkey.Load(Get(shortcutKeys[which], ""), Hotkeys.Suggested[which]);
        public static void SetShortcut(int which, Hotkey keys) => Choose(shortcutKeys[which], keys.Good ? keys.Save() : null);

        public static bool BrightnessKeys { get => Get("keys", "1") == "1"; set => Choose("keys", value ? "1" : "0"); }
        public static bool PutBack { get => Get("putback", "1") == "1"; set => Choose("putback", value ? "1" : "0"); }

        static int Minutes(string key, int fallback) => int.TryParse(Get(key, ""), out int v) && v >= 0 && v < 1440 ? v : fallback;

        public static bool Levels(string id, out int day, out int night)
        {
            day = night = 0;
            var parts = Get("level " + id, "").Split(',');
            return parts.Length == 2 && int.TryParse(parts[0], out day) && int.TryParse(parts[1], out night);
        }

        public static void SetLevels(string id, int day, int night) => Put("level " + id, day + "," + night);

        public static string ScreenName(string id)
        {
            string name = Screens.Clean(Get("name " + id, ""));
            return name.Length == 0 ? null : name;
        }

        public static void Rename(string id, string name)
        {
            name = Screens.Clean(name);
            Choose("name " + id, name.Length == 0 ? null : name);
        }

        public static Limits Limits(string id) => LetThereBeLight.Limits.Load(Get("limits " + id, ""));
        public static void SetLimits(string id, Limits to) => Choose("limits " + id, to.Any ? to.Low + "," + to.High : null);
        public static IEnumerable<string> LimitedScreens => Ids("limits ");

        static IEnumerable<string> Ids(string kind) => values.Keys.Where(k => k.StartsWith(kind, StringComparison.Ordinal)).Select(k => k.Substring(kind.Length)).ToList();

        public static bool Hidden(string id) => Get("hide " + id, "0") == "1";
        public static HashSet<string> HiddenScreens => new HashSet<string>(Ids("hide ").Where(Hidden));
        public static void Hide(string id, bool on) => Choose("hide " + id, on ? "1" : null);

        internal static Func<bool> HighContrast = () => SystemInformation.HighContrast;
        public static bool Contrast => HighContrast();
        public static bool Light => Look == "light" || (Look != "dark" && Windows("AppsUseLightTheme"));
        public static bool TaskbarLight => Windows("SystemUsesLightTheme");

        static bool Windows(string name)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return k?.GetValue(name) is int v && v == 1;
        }

        public static bool AtLogin
        {
            get
            {
                using (var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey))
                    if (approved?.GetValue(RunName) is byte[] state && state.Length > 0 && state[0] % 2 == 1) return false;
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue(RunName) != null;
            }
            set
            {
                using (var approved = Registry.CurrentUser.CreateSubKey(ApprovedKey)) approved.DeleteValue(RunName, false);
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --tray");
                    else k.DeleteValue(RunName, false);
            }
        }
    }
}
