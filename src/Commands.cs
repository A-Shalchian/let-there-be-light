using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace LetThereBeLight
{
    sealed class Command
    {
        public const int Done = 0, Failed = 1, Wrong = 2;
        static readonly string[] launch = { "--tray", "--pin", "--unpin", "--uninstall", "/S" };

        public const string Help =
            "LetThereBeLight.exe --set 40                   every screen to 40%\r\n" +
            "LetThereBeLight.exe --set +10                  every screen 10 brighter, or -10 for dimmer\r\n" +
            "LetThereBeLight.exe --set 40 --screen \"DELL\"   one screen, by its name or a part of it\r\n" +
            "LetThereBeLight.exe --auto on                  auto brightness on, or off\r\n" +
            "LetThereBeLight.exe --list                     your screens and their levels\r\n" +
            "\r\nThe app must be running. The exit code is 0 when it worked, 1 when it did not, and 2 for a wrong command.";

        public int? Level;
        public bool By, List, ShowHelp;
        public bool? Auto;
        public string Screen;
        public List<string> Moved = new List<string>();

        public static bool Asked(string[] args) => args.Any(a => (a.StartsWith("-") || a == "/?") && !launch.Contains(a, StringComparer.OrdinalIgnoreCase));

        public static Command Read(string[] args, out string wrong)
        {
            var c = new Command();
            wrong = null;
            for (int i = 0; i < args.Length && wrong == null; i++)
            {
                string next = i + 1 < args.Length ? args[i + 1] : "";
                switch (args[i].ToLowerInvariant())
                {
                    case "--help": case "-h": case "/?": c.ShowHelp = true; break;
                    case "--list": c.List = true; break;
                    case "--set": wrong = c.ReadLevel(next); i++; break;
                    case "--auto":
                        if (next == "on" || next == "off") c.Auto = next == "on";
                        else wrong = "Write --auto on or --auto off.";
                        i++;
                        break;
                    case "--screen":
                        c.Screen = next.Trim();
                        if (c.Screen.Length == 0) wrong = "Write the name of a screen after --screen.";
                        i++;
                        break;
                    default: wrong = "Unknown command: " + args[i]; break;
                }
            }
            if (wrong != null || c.ShowHelp) return c;
            int asked = (c.Level != null ? 1 : 0) + (c.Auto != null ? 1 : 0) + (c.List ? 1 : 0);
            if (asked != 1) wrong = "Use one of --set, --auto and --list.";
            else if (c.Screen != null && c.Level == null) wrong = "--screen only works with --set.";
            return c;
        }

        string ReadLevel(string text)
        {
            By = text.StartsWith("+") || text.StartsWith("-");
            if (!int.TryParse(text.EndsWith("%") ? text.Substring(0, text.Length - 1) : text, out int level) || level > 100 || level < (By ? -100 : 0))
                return "Write a level from 0 to 100 after --set, or a step such as +10 or -10.";
            Level = level;
            return null;
        }
    }

    static class Commands
    {
        public static string PipeName => "LetThereBeLight." + Process.GetCurrentProcess().SessionId;

        public static int Run(string[] args)
        {
            var command = Command.Read(args, out string wrong);
            if (wrong != null) return Terminal.Say(wrong + "\r\n\r\n" + Command.Help, Command.Wrong);
            if (command.ShowHelp) return Terminal.Say(Command.Help, Command.Done);
            if (!Running()) return Terminal.Say("Let There Be Light is not running.", Command.Failed);
            string answer = Send(PipeName, args, 10000);
            return answer == null ? Terminal.Say("Let There Be Light did not answer.", Command.Failed) : Terminal.Say(answer.Substring(1), answer[0] - '0');
        }

        static bool Running()
        {
            try
            {
                bool found = Mutex.TryOpenExisting(@"Local\LetThereBeLight", out var running);
                running?.Dispose();
                return found;
            }
            catch (UnauthorizedAccessException) { return true; }
        }

        // Every account on the PC can make a pipe with this name, so the owner is checked before anything is sent.
        static bool Ours(PipeStream pipe)
        {
            var owner = (SecurityIdentifier)pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier));
            using (var me = WindowsIdentity.GetCurrent())
                return owner == me.User || owner.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid);
        }

        public static string Send(string name, string[] args, int patience)
        {
            try
            {
                using (var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification))
                {
                    pipe.Connect(2000);
                    if (!Ours(pipe)) return null;
                    Pipes.Write(pipe, string.Join("\n", args), patience);
                    string answer = Pipes.Read(pipe, patience);
                    return string.IsNullOrEmpty(answer) ? null : answer;
                }
            }
            catch (TimeoutException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (AggregateException) { return null; }
        }

        public static string Do(Command c, Engine engine, Flyout panel)
        {
            if (!panel.Scanned) return null;
            var screens = Screens.InUse(engine);
            if (c.List) return Command.Done + (screens.Count == 0 ? "No screens found" : string.Join("\r\n", screens.Select(Describe)));
            if (c.Auto != null)
            {
                Settings.Auto = c.Auto.Value;
                return Command.Done + "Auto brightness is " + (Settings.Auto ? "on" : "off");
            }
            Display one = null;
            if (c.Screen != null)
            {
                var found = screens.Where(d => string.Equals(Screens.NameOf(d), c.Screen, StringComparison.CurrentCultureIgnoreCase)).ToList();
                if (found.Count == 0) found = screens.Where(d => Screens.NameOf(d).IndexOf(c.Screen, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
                if (found.Count != 1) return Command.Failed + (found.Count == 0 ? "No screen is called " + c.Screen : "More than one screen fits " + c.Screen) + ". Your screens:\r\n" + string.Join("\r\n", screens.Select(Screens.NameOf));
                one = found[0];
                if (!one.Ok) return Command.Failed + Describe(one);
            }
            if (!panel.Change(one?.Id, c.Level.Value, c.By)) return Command.Failed + "No screen here accepts brightness changes";
            var moved = Screens.InUse(engine).Where(d => d.Ok && (one == null || d.Id == one.Id)).ToList();
            c.Moved.AddRange(moved.Select(d => d.Id));
            return Command.Done + string.Join("\r\n", moved.Select(Describe));
        }

        public static string Settle(Command c, Engine engine, string reply, int patience)
        {
            if (c.Moved.Count == 0) return reply;
            var bad = engine.Unwritten(c.Moved, patience);
            if (bad.Count == 0) return reply;
            return Command.Failed + string.Join("\r\n", engine.Snapshot().Where(d => bad.Contains(d.Id)).Select(d => Screens.NameOf(d) + " did not take the new level"));
        }

        static string Describe(Display d) =>
            Screens.NameOf(d) + ": " + (d.Ok ? d.Value + "%" : "does not answer" + (d.Why == Why.Unknown ? "" : ". " + Reason.Of(d.Why).Short));
    }

    static class Pipes
    {
        public static void Write(PipeStream pipe, string text, int patience)
        {
            var bytes = Encoding.UTF8.GetBytes(text + "\0");
            if (!pipe.WriteAsync(bytes, 0, bytes.Length).Wait(patience)) throw new TimeoutException();
        }

        public static string Read(PipeStream pipe, int patience)
        {
            const int most = 16384;
            var got = new List<byte>();
            var buffer = new byte[1024];
            var clock = Stopwatch.StartNew();
            while (got.Count < most)
            {
                var part = pipe.ReadAsync(buffer, 0, buffer.Length);
                if (!part.Wait((int)Math.Max(0, patience - clock.ElapsedMilliseconds))) throw new TimeoutException();
                if (part.Result == 0) return null;
                got.AddRange(buffer.Take(part.Result));
                if (got[got.Count - 1] == 0) return Encoding.UTF8.GetString(got.ToArray(), 0, got.Count - 1);
            }
            return null;
        }
    }

    sealed class CommandServer : IDisposable
    {
        const int Patience = 2000;
        readonly string name;
        readonly Func<Command, string> answer;
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly int starting;

        public CommandServer(string name, Func<Command, string> answer, int starting = 6000)
        {
            this.name = name;
            this.answer = answer;
            this.starting = starting;
            new Thread(Serve) { IsBackground = true, Name = "commands" }.Start();
        }

        static PipeSecurity OnlyThisUser()
        {
            var rules = new PipeSecurity();
            rules.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
            rules.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
            return rules;
        }

        void Serve()
        {
            const int nameTaken = 30000;
            while (!stop.WaitOne(0))
                try
                {
                    using (var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, OnlyThisUser())) Hear(pipe);
                }
                catch (IOException) { stop.WaitOne(nameTaken); }
                catch (UnauthorizedAccessException) { stop.WaitOne(nameTaken); }
        }

        void Hear(NamedPipeServerStream pipe)
        {
            try
            {
                var caller = pipe.BeginWaitForConnection(null, null);
                if (WaitHandle.WaitAny(new[] { caller.AsyncWaitHandle, stop }) == 1) return;
                pipe.EndWaitForConnection(caller);
                Answer(pipe);
            }
            catch (IOException) { }
            catch (TimeoutException) { }
            catch (AggregateException) { }
        }

        void Answer(PipeStream pipe)
        {
            string asked = Pipes.Read(pipe, Patience);
            if (asked == null) return;
            var command = Command.Read(asked.Split('\n'), out string wrong);
            string reply = wrong != null ? Command.Wrong + wrong : command.ShowHelp ? Command.Done + Command.Help : null;
            for (var clock = Stopwatch.StartNew(); reply == null && clock.ElapsedMilliseconds < starting && !stop.WaitOne(0);)
            {
                reply = answer(command);
                if (reply == null) stop.WaitOne(100);
            }
            Pipes.Write(pipe, reply ?? Command.Failed + "Still looking for screens. Try again in a moment.", Patience);
            Pipes.Read(pipe, Patience);
        }

        public void Dispose() => stop.Set();
    }

    // The app has no console of its own, so it borrows the one it was started from.
    static class Terminal
    {
        public static int Say(string text, int code)
        {
            const int output = -11, error = -12, device = 2;
            text += "\r\n";
            IntPtr to = GetStdHandle(code == 0 ? output : error);
            int kind = to == IntPtr.Zero || to == new IntPtr(-1) ? 0 : GetFileType(to);
            if (kind != 0 && !(kind == device && GetConsoleMode(to, out _)))
            {
                var bytes = new UTF8Encoding(false).GetBytes(text);
                WriteFile(to, bytes, bytes.Length, out _, IntPtr.Zero);
            }
            else if (AttachConsole(-1))
            {
                IntPtr screen = CreateFile("CONOUT$", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                WriteConsole(screen, "\r\n" + text, text.Length + 2, out _, IntPtr.Zero);
                CloseHandle(screen);
                FreeConsole();
            }
            return code;
        }

        [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int which);
        [DllImport("kernel32.dll")] static extern int GetFileType(IntPtr file);
        [DllImport("kernel32.dll")] static extern bool GetConsoleMode(IntPtr file, out int mode);
        [DllImport("kernel32.dll")] static extern bool WriteFile(IntPtr file, byte[] bytes, int count, out int written, IntPtr overlapped);
        [DllImport("kernel32.dll")] static extern bool AttachConsole(int process);
        [DllImport("kernel32.dll")] static extern bool FreeConsole();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFile(string name, uint access, int share, IntPtr security, int how, int flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool WriteConsole(IntPtr console, string text, int count, out int written, IntPtr reserved);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    }
}
