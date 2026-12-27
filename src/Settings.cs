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
        const string RunName = "LetThereBeLight";
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LetThereBeLight");
        static readonly string file = Path.Combine(Folder, "settings.ini");
        static readonly Dictionary<string, string> values = Load();
        static bool dirty;

        public static event Action Changed;

        static Dictionary<string, string> Load()
        {
            var map = new Dictionary<string, string>();
            try
            {
                foreach (var line in File.ReadAllLines(file))
                {
                    int cut = line.IndexOf('=');
                    if (cut > 0) map[line.Substring(0, cut)] = line.Substring(cut + 1);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return map;
        }

        static string Get(string key, string fallback) => values.TryGetValue(key, out string v) ? v : fallback;

        static void Put(string key, string value)
        {
            if (Get(key, null) == value) return;
            values[key] = value;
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
                File.WriteAllLines(file, values.Select(v => v.Key + "=" + v.Value));
                dirty = false;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static string Theme { get => Get("theme", "Horizon"); set => Choose("theme", value); }
        public static string Look { get => Get("look", "auto"); set => Choose("look", value); }
        public static string Icon { get => Get("icon", "Sun"); set => Choose("icon", value); }
        public static bool Auto { get => Get("auto", "0") == "1"; set => Choose("auto", value ? "1" : "0"); }
        public static int Day { get => Minutes("day", 7 * 60); set => Choose("day", value.ToString()); }
        public static int Night { get => Minutes("night", 19 * 60); set => Choose("night", value.ToString()); }

        static int Minutes(string key, int fallback) => int.TryParse(Get(key, ""), out int v) && v >= 0 && v < 1440 ? v : fallback;

        public static bool Levels(string id, out int day, out int night)
        {
            day = night = 0;
            var parts = Get("level " + id, "").Split(',');
            return parts.Length == 2 && int.TryParse(parts[0], out day) && int.TryParse(parts[1], out night);
        }

        public static void SetLevels(string id, int day, int night) => Put("level " + id, day + "," + night);

        public static bool Light => Look == "light" || (Look != "dark" && Windows("AppsUseLightTheme"));
        public static bool TaskbarLight => Windows("SystemUsesLightTheme");

        static bool Windows(string name)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return k?.GetValue(name) is int v && v == 1;
        }

        public static bool AtLogin
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue(RunName) != null; }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --tray");
                    else k.DeleteValue(RunName, false);
            }
        }
    }
}
