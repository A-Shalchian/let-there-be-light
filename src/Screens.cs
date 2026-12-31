using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace LetThereBeLight
{
    enum Why { Unknown, Stopped, Hdr, Usb, Wireless, Virtual, Remote, BasicDriver, Laptop }

    sealed class Link
    {
        public bool Inside, Hdr, BasicDriver;
        public uint Technology;
    }

    sealed class Reason
    {
        public readonly string Short, Hint, Fix;

        Reason(string brief, string hint, string fix) { Short = brief; Hint = hint; Fix = fix; }

        static readonly Dictionary<Why, Reason> all = new Dictionary<Why, Reason>
        {
            { Why.Unknown, new Reason("Does not answer", "Is DDC/CI on in the monitor's own menu?", "DDC/CI is probably off. Turn it on in the monitor's own menu.") },
            { Why.Stopped, new Reason("Stopped answering", "Try turning the monitor off and on", "It answered before. Turn the monitor off and on, then find screens again.") },
            { Why.Hdr, new Reason("HDR is on", "HDR may be locking the brightness", "Many monitors lock their brightness in HDR. Turn HDR off in Windows display settings.") },
            { Why.Usb, new Reason("USB dock or adapter", "Plug the screen straight into the PC", "Most USB docks do not pass brightness on. Plug the screen straight into the PC.") },
            { Why.Wireless, new Reason("Wireless screen", "Use the screen's own menu", "Brightness does not travel over a wireless link. Use a cable or the screen's own menu.") },
            { Why.Virtual, new Reason("Not a real screen", "An app made this screen", "An app made this screen, so it has no light to change. You can hide it above.") },
            { Why.Remote, new Reason("Remote Desktop", "Remote Desktop cannot change brightness", "You are using this PC through Remote Desktop, which cannot change brightness.") },
            { Why.BasicDriver, new Reason("No graphics driver", "The graphics driver is missing", "Windows is using its basic driver. Install the one for your graphics card, then restart.") },
            { Why.Laptop, new Reason("Cannot be changed", "The graphics driver may need an update", "Install the graphics driver from the laptop maker, then restart the PC.") }
        };

        public static Reason Of(Why why) => all[why];
    }

    static class Screens
    {
        public const int LongestName = 40;

        public static string NameOf(Display d) => Settings.ScreenName(d.Id) ?? d.Name;

        public static List<Display> InUse(Engine engine) => List(engine).Where(d => !d.Skipped && !Settings.Hidden(d.Id)).ToList();

        public static string Clean(string name)
        {
            var text = new StringBuilder();
            foreach (char c in name) text.Append(char.IsControl(c) || char.IsSeparator(c) ? ' ' : c);
            string line = string.Join(" ", text.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            if (line.Length <= LongestName) return line;
            return line.Substring(0, char.IsHighSurrogate(line[LongestName - 1]) ? LongestName - 1 : LongestName).TrimEnd();
        }

        internal static Func<Dictionary<string, Link>> AskWindows = Links;
        internal static Func<bool> Remote = () => SystemInformation.TerminalServerSession;
        static Dictionary<string, Link> links;

        public static List<Display> List(Engine engine) => Mark(engine.Snapshot(), () => links ?? (links = AskWindows()));

        public static void Searched() => links = null;

        // Windows only says a screen is built in through WMI, which is the part that failed when a laptop screen is missing.
        public static List<Display> Mark(List<Display> all, Func<Dictionary<string, Link>> ask)
        {
            if (all.All(d => d.Ok)) return all;
            var links = ask();
            foreach (var d in all.Where(d => !d.Ok))
            {
                if (!links.TryGetValue(d.Id, out var link)) link = new Link();
                if (link.Inside && !d.Internal)
                {
                    d.Internal = true;
                    d.Name = "Laptop";
                }
                d.Why = Remote() ? Why.Remote : Cause(d, link);
            }
            return all;
        }

        static Why Cause(Display d, Link link)
        {
            const uint miracast = 15, indirectWired = 16, indirectVirtual = 17;
            if (link.Technology == indirectVirtual) return Why.Virtual;
            if (link.Technology == miracast) return Why.Wireless;
            if (link.Technology == indirectWired) return Why.Usb;
            if (link.BasicDriver) return Why.BasicDriver;
            if (d.Internal) return Why.Laptop;
            return link.Hdr ? Why.Hdr : d.Answered ? Why.Stopped : Why.Unknown;
        }

        static Why Shared(List<Display> missing) => missing.All(d => d.Why == missing[0].Why) ? missing[0].Why : Why.Unknown;

        public static Notice Missing(List<Display> missing, bool looking)
        {
            if (missing.Count == 0) return null;
            var shared = Shared(missing);
            string why = shared == Why.Unknown && missing.Count > 1 ? "Do not answer" : Reason.Of(shared).Short;
            return new Notice { Title = string.Join(", ", missing.Select(NameOf)), Text = looking ? "Looking again" : why + ". See why", Busy = looking };
        }

        public static string Empty(bool scanned, List<Display> missing, bool hidden) =>
            !scanned ? "Looking for screens"
            : missing.Count == 0 && hidden ? "Your screens are hidden in settings"
            : missing.Count == 0 ? Remote() ? Reason.Of(Why.Remote).Hint : "No screen here accepts brightness changes"
            : missing.Any(d => d.Why != missing[0].Why) ? "Settings show the reason for each screen"
            : Reason.Of(missing[0].Why).Hint;

        public static Dictionary<string, Link> Links()
        {
            const int activePaths = 2, pathSize = 72, modeSize = 64, target = 20;
            var ids = new Dictionary<string, Link>();
            if (GetDisplayConfigBufferSizes(activePaths, out int count, out int modes) != 0) return ids;
            var basic = Native.OnBasicDriver();
            var paths = new byte[count * pathSize];
            if (QueryDisplayConfig(activePaths, ref count, paths, ref modes, new byte[modes * modeSize], IntPtr.Zero) != 0) return ids;
            for (int i = 0; i < count; i++)
            {
                int at = i * pathSize + target;
                var name = new TargetName { Type = 2, Size = Marshal.SizeOf(typeof(TargetName)), Adapter = BitConverter.ToInt64(paths, at), Id = BitConverter.ToInt32(paths, at + 8) };
                if (DisplayConfigGetDeviceInfo(ref name) != 0) continue;
                string id = Key(name.Path);
                ids[id] = new Link { Inside = IsBuiltIn(name.Technology), Technology = name.Technology, Hdr = HdrOn(name.Adapter, name.Id), BasicDriver = basic.Contains(id) };
            }
            return ids;
        }

        // Windows 11 24H2 has a newer question that tells HDR from wide colour. Older versions only know the first one.
        static bool HdrOn(long adapter, int id)
        {
            const int hdr = 2, enabled = 2;
            var fresh = new ColorMode { Type = 15, Size = Marshal.SizeOf(typeof(ColorMode)), Adapter = adapter, Id = id };
            if (DisplayConfigGetDeviceInfo(ref fresh) == 0) return fresh.Active == hdr;
            var old = new ColorMode { Type = 9, Size = 32, Adapter = adapter, Id = id };
            return DisplayConfigGetDeviceInfo(ref old) == 0 && (old.Flags & enabled) != 0;
        }

        internal static string Key(string path)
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

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct ColorMode
        {
            public int Type, Size;
            public long Adapter;
            public int Id, Flags, Encoding, Bits, Active;
        }

        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(int flags, out int paths, out int modes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(int flags, ref int count, [Out] byte[] paths, ref int modeCount, [Out] byte[] modes, IntPtr topology);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref TargetName name);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref ColorMode mode);
    }
}
