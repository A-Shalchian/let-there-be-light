using System.Linq;

namespace LetThereBeLight
{
    // A silent install shows no checkboxes, so it only keeps what the user already had.
    static class Silent
    {
        public static bool Startup(string[] args, bool had) => had && !args.Contains("/NOSTARTUP");

        public static string Launch(string[] args, int? pinned) =>
            args.Contains("/NOPIN") || pinned == 0 ? "--tray --unpin" : pinned == 1 ? "--tray --pin" : "--tray";
    }
}
