using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LetThereBeLight
{
    // Windows 11 has no API for this. Explorer keeps one key per tray icon and moves the icon as soon as IsPromoted changes.
    static class Pin
    {
        const string Root = @"Control Panel\NotifyIconSettings";

        public static bool Able
        {
            get { using (var root = Registry.CurrentUser.OpenSubKey(Root)) return root != null; }
        }

        public static int? State(string exe)
        {
            int? state = null;
            Each(exe, false, k => { if (k.GetValue("IsPromoted") is int v) state = Math.Max(state ?? 0, v); });
            return state;
        }

        public static bool Set(string exe, bool on)
        {
            bool found = false;
            Each(exe, true, k => { k.SetValue("IsPromoted", on ? 1 : 0, RegistryValueKind.DWord); found = true; });
            return found;
        }

        public static void Forget(string exe) => Each(exe, true, k => k.DeleteValue("IsPromoted", false));

        // Explorer writes the key a moment after the icon first appears.
        public static void WhenReady(string exe, bool on)
        {
            if (!Able || Set(exe, on)) return;
            int tries = 0;
            var timer = new Timer { Interval = 500 };
            timer.Tick += (s, e) => { if (Set(exe, on) || ++tries == 40) timer.Dispose(); };
            timer.Start();
        }

        static void Each(string exe, bool write, Action<RegistryKey> act)
        {
            using (var root = Registry.CurrentUser.OpenSubKey(Root))
            {
                if (root == null) return;
                foreach (var name in root.GetSubKeyNames())
                    try
                    {
                        using (var k = root.OpenSubKey(name, write))
                            if (string.Equals(k?.GetValue("ExecutablePath") as string, exe, StringComparison.OrdinalIgnoreCase)) act(k);
                    }
                    catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException || e is System.IO.IOException) { }
            }
        }
    }
}
