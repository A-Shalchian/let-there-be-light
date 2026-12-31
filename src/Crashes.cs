using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace LetThereBeLight
{
    static class Crashes
    {
        public const string FileName = "crashes.txt";
        const int Kept = 5, Causes = 3, Steps = 8, Longest = 300;
        const string Gap = "\r\n\r\n", LeftOut = "[left out]";
        static readonly object gate = new object();

        internal static Func<Exception, DialogResult> Ask = e => { using (var box = new ThreadExceptionDialog(e)) return box.ShowDialog(); };

        static string FilePath => Path.Combine(Settings.Folder, FileName);

        public static void Watch()
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Note(e.ExceptionObject as Exception);
            Application.ThreadException += OnWindowError;
        }

        // Listening to this event turns off the question Windows Forms asks by itself, so it is asked here.
        internal static void OnWindowError(object s, ThreadExceptionEventArgs e)
        {
            Note(e.Exception);
            if (Ask(e.Exception) != DialogResult.Abort) return;
            Application.Exit();
            Environment.Exit(0);
        }

        // This runs while the app is going down. A second error here would hide the first one.
        public static void Note(Exception error)
        {
            if (error == null) return;
            try
            {
                lock (gate)
                {
                    var all = new[] { Describe(error, DateTime.Now) }.Concat(Read()).Take(Kept);
                    Directory.CreateDirectory(Settings.Folder);
                    File.WriteAllText(FilePath, string.Join(Gap, all) + "\r\n");
                }
            }
            catch (Exception) { }
        }

        public static List<string> Read()
        {
            try
            {
                lock (gate)
                    return File.ReadAllText(FilePath).Split(new[] { Gap }, StringSplitOptions.RemoveEmptyEntries).Select(c => c.Trim()).Where(c => c.Length > 0).Take(Kept).ToList();
            }
            catch (IOException) { return new List<string>(); }
            catch (UnauthorizedAccessException) { return new List<string>(); }
        }

        internal static string Describe(Exception error, DateTime at)
        {
            var lines = new List<string> { at.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ", version " + Assembly.GetExecutingAssembly().GetName().Version };
            for (int i = 0; i < Causes && error != null; i++, error = error.InnerException)
            {
                lines.Add((i == 0 ? "" : "Caused by ") + error.GetType().FullName + ": " + Clean(error.Message));
                lines.AddRange((error.StackTrace ?? "").Split('\r', '\n').Where(l => l.Trim().Length > 0).Take(Steps).Select(l => "  " + WithoutPaths(l.Trim())));
            }
            return string.Join("\r\n", lines);
        }

        // Windows puts file paths and screen ids into error texts. Everything after the first one goes, because a folder name can hold spaces.
        static string WithoutPaths(string text) => Regex.Replace(text, @"\S*(\\|:/).*", LeftOut);

        internal static string Clean(string message)
        {
            string text = WithoutPaths(Regex.Replace(message ?? "", @"\s+", " ").Trim());
            foreach (string name in new[] { Environment.UserName, Environment.MachineName }.Where(n => n.Length > 0))
                text = Regex.Replace(text, @"(?<!\w)" + Regex.Escape(name) + @"(?!\w)", LeftOut, RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"(?<!\w)(?!0x)(?=\w*\d)\w{6,}", LeftOut);
            return text.Length > Longest ? text.Substring(0, Longest) : text;
        }
    }
}
