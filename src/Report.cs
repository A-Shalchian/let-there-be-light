using System;
using System.Collections.Generic;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace LetThereBeLight
{
    static class Report
    {
        public static string Make(List<Display> screens) =>
            Write(Assembly.GetExecutingAssembly().GetName().Version.ToString(), Windows(), Graphics(), screens) + LastCrashes(Crashes.Read());

        public static string Write(string app, string windows, List<string> graphics, List<Display> screens)
        {
            var text = new StringBuilder();
            text.AppendLine("Let There Be Light " + app);
            text.AppendLine(windows);
            foreach (string g in graphics) text.AppendLine("Graphics: " + g);
            if (graphics.Count == 0) text.AppendLine("Graphics: unknown");
            if (screens.Count == 0) text.AppendLine("No screens found");
            for (int i = 0; i < screens.Count; i++)
            {
                var d = screens[i];
                text.AppendLine("Screen " + (i + 1) + ": " + Screens.Clean(d.Name) + ", " + (d.Internal ? "built in" : "external") + ", "
                    + (d.Ok ? "answers, " + d.Value + "%" : d.Skipped ? "not asked" : "does not answer" + (d.Why == Why.Unknown ? "" : ", " + Reason.Of(d.Why).Short)) + (Settings.Hidden(d.Id) ? ", hidden" : ""));
            }
            return text.ToString();
        }

        internal static string LastCrashes(List<string> crashes) =>
            crashes.Count == 0 ? "" : "\r\nLast crashes, newest first\r\n" + string.Join("\r\n\r\n", crashes) + "\r\n";

        static string Windows()
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                string build = k?.GetValue("CurrentBuildNumber") as string ?? "0";
                int.TryParse(build, out int number);
                return "Windows " + (number >= 22000 ? "11" : "10") + " " + k?.GetValue("DisplayVersion") + ", build " + build + "." + k?.GetValue("UBR");
            }
        }

        static List<string> Graphics()
        {
            var cards = new List<string>();
            try
            {
                using (var search = new ManagementObjectSearcher("SELECT Name, DriverVersion FROM Win32_VideoController"))
                using (var results = search.Get())
                    foreach (ManagementObject o in results)
                        using (o) cards.Add(o["Name"] + ", driver " + o["DriverVersion"]);
            }
            catch (ManagementException) { }
            catch (COMException) { }
            catch (UnauthorizedAccessException) { }
            return cards;
        }
    }
}
