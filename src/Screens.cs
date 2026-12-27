using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace LetThereBeLight
{
    static class Screens
    {
        public const int LongestName = 40;

        public static string NameOf(Display d) => Settings.ScreenName(d.Id) ?? d.Name;

        public static List<Display> InUse(Engine engine) => List(engine).Where(d => !Settings.Hidden(d.Id)).ToList();

        public static string Clean(string name)
        {
            var text = new StringBuilder();
            foreach (char c in name) text.Append(char.IsControl(c) || char.IsSeparator(c) ? ' ' : c);
            string line = string.Join(" ", text.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            if (line.Length <= LongestName) return line;
            return line.Substring(0, char.IsHighSurrogate(line[LongestName - 1]) ? LongestName - 1 : LongestName).TrimEnd();
        }

        internal static Func<HashSet<string>> AskWindows = BuiltIn;
        static HashSet<string> inside;

        public static List<Display> List(Engine engine) => Mark(engine.Snapshot(), () => inside ?? (inside = AskWindows()));

        public static void Searched() => inside = null;

        // Windows only says a screen is built in through WMI, which is the part that failed when a laptop screen is missing.
        public static List<Display> Mark(List<Display> all, Func<HashSet<string>> builtIn)
        {
            if (all.All(d => d.Ok || d.Internal)) return all;
            var inside = builtIn();
            foreach (var d in all.Where(d => !d.Ok && !d.Internal && inside.Contains(d.Id)))
            {
                d.Internal = true;
                d.Name = "Laptop";
            }
            return all;
        }

        public static Notice Missing(List<Display> missing, bool looking)
        {
            if (missing.Count == 0) return null;
            string why = missing.All(d => d.Internal) ? "Cannot be changed" : missing.Count == 1 ? "Does not answer" : "Do not answer";
            return new Notice { Title = string.Join(", ", missing.Select(NameOf)), Text = looking ? "Looking again" : why + ". See why", Busy = looking };
        }

        public static string Empty(bool scanned, List<Display> missing, bool hidden) =>
            !scanned ? "Looking for screens"
            : missing.Count == 0 && hidden ? "Your screens are hidden in settings"
            : missing.Count == 0 ? "No screen here accepts brightness changes"
            : missing.All(d => d.Internal) ? "The graphics driver may need an update"
            : "Is DDC/CI on in the monitor's own menu?";

        public static HashSet<string> BuiltIn()
        {
            const int activePaths = 2, pathSize = 72, modeSize = 64, target = 20;
            var ids = new HashSet<string>();
            if (GetDisplayConfigBufferSizes(activePaths, out int count, out int modes) != 0) return ids;
            var paths = new byte[count * pathSize];
            if (QueryDisplayConfig(activePaths, ref count, paths, ref modes, new byte[modes * modeSize], IntPtr.Zero) != 0) return ids;
            for (int i = 0; i < count; i++)
            {
                int at = i * pathSize + target;
                var name = new TargetName { Type = 2, Size = Marshal.SizeOf(typeof(TargetName)), Adapter = BitConverter.ToInt64(paths, at), Id = BitConverter.ToInt32(paths, at + 8) };
                if (DisplayConfigGetDeviceInfo(ref name) == 0 && IsBuiltIn(name.Technology)) ids.Add(Key(name.Path));
            }
            return ids;
        }

        static string Key(string path)
        {
            var parts = path.Replace(@"\\?\", "").Split('#');
            return parts.Length < 3 ? "" : string.Join(@"\", parts[0], parts[1], parts[2]).ToUpperInvariant();
        }

        static bool IsBuiltIn(uint technology)
        {
            const uint lvds = 6, embeddedDisplayPort = 11, embeddedUdi = 13, inside = 0x80000000;
            return technology == lvds || technology == embeddedDisplayPort || technology == embeddedUdi || technology == inside;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
        struct TargetName
        {
            public int Type, Size;
            public long Adapter;
            public int Id, Flags;
            public uint Technology;
            public ushort Maker, Product;
            public int Connector;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Path;
        }

        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(int flags, out int paths, out int modes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(int flags, ref int count, [Out] byte[] paths, ref int modeCount, [Out] byte[] modes, IntPtr topology);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref TargetName name);
    }
}
