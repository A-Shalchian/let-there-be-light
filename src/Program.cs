using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Let There Be Light")]
[assembly: AssemblyProduct("Let There Be Light")]
[assembly: AssemblyCompany("Arash Shalchian")]
[assembly: AssemblyVersion("1.1.1.0")]
[assembly: AssemblyFileVersion("1.1.1.0")]

namespace LetThereBeLight
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (Command.Asked(args)) return Commands.Run(args);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Contains("--uninstall")) return Uninstall.Run(args.Contains("/S"));

            using (var mutex = new Mutex(true, @"Local\LetThereBeLight", out bool first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\LetThereBeLight.Show"))
            using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, Running.QuitEvent))
            {
                if (!first) { AllowSetForegroundWindow(-1); show.Set(); return 0; }
                Crashes.Watch();
                using (var tray = new Tray(!args.Contains("--tray")))
                {
                    if (args.Contains("--pin")) Pin.WhenReady(Application.ExecutablePath, true);
                    else if (args.Contains("--unpin")) Pin.WhenReady(Application.ExecutablePath, false);
                    ThreadPool.RegisterWaitForSingleObject(show, (s, t) => tray.Open(), null, -1, false);
                    ThreadPool.RegisterWaitForSingleObject(quit, (s, t) => tray.Quit(), null, -1, true);
                    Application.Run();
                }
                GC.KeepAlive(mutex);
            }
            return 0;
        }

        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
    }

    sealed class Tray : IDisposable
    {
        readonly NotifyIcon icon = new NotifyIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly Engine engine = new Engine();
        readonly Auto auto;
        readonly Flyout flyout;
        readonly Hotkeys hotkeys = new Hotkeys();
        readonly BrightnessKeys keys;
        readonly Wake wake;
        readonly LevelBar levelBar = new LevelBar();
        readonly CommandServer commands;
        SettingsWindow window;
        readonly MouseProc hookProc;
        IntPtr hook;
        int wheel;
        bool light, barLight, contrast;
        Rectangle iconRect;

        public Tray(bool open)
        {
            auto = new Auto(engine);
            flyout = new Flyout(engine, auto);
            var force = flyout.Handle;
            keys = new BrightnessKeys(engine, auto, Ui);
            keys.Moved += () => { flyout.Sync(); window?.ShowScreens(); Tip(); };
            wake = new Wake(Ui);
            wake.Slept += () => { keys.Calm(); engine.Slept(); };
            wake.Woke += () => { keys.Calm(); auto.Forget(); engine.Woke(); };
            hookProc = OnMouse;
            PaintIcon();
            icon.Text = "Let There Be Light";
            icon.Visible = true;
            icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Toggle(); };
            icon.MouseMove += (s, e) => Listen();
            menu.Opening += (s, e) => BuildMenu();
            menu.Items.Add("Settings");
            icon.ContextMenuStrip = menu;
            flyout.SettingsWanted += () => OpenSettings();
            flyout.HelpWanted += () => OpenSettings(SettingsWindow.ScreensPage);
            Settings.Changed += Restyle;
            engine.Changed += () => Ui(() => { Screens.Searched(); keys.Check(); auto.Tick(); flyout.Sync(true); window?.ShowScreens(); Tip(); });
            SystemEvents.DisplaySettingsChanged += OnDisplays;
            SystemEvents.PowerModeChanged += OnPower;
            SystemEvents.UserPreferenceChanged += OnPreference;
            engine.WriteFailed += id => Ui(() => auto.Missed(id));
            engine.Forgot += id => Ui(() => auto.Missed(id));
            hotkeys.Pressed += OnShortcut;
            hotkeys.Toggled += () => flyout.Toggle(Anchor());
            hotkeys.Apply();
            foreach (string id in Settings.LimitedScreens) engine.Limit(id, Settings.Limits(id), false);
            Remind();
            engine.Start();
            commands = new CommandServer(Commands.PipeName, Obey);
            if (open) Ui(Toggle);
        }

        void Ui(Action a)
        {
            try { flyout.BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        public void Quit() => Ui(Application.Exit);
        public void Open() => Ui(() => { if (!flyout.Visible) flyout.Popup(Anchor()); });

        void Remind() => engine.PutBack(Settings.PutBack && !Settings.Auto, Settings.HiddenScreens);

        void OnDisplays(object s, EventArgs e)
        {
            keys.Calm();
            engine.Search(1500);
        }

        void OnPower(object s, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend) Ui(wake.Suspend);
            if (e.Mode == PowerModes.Resume) Ui(wake.Resume);
        }
        void OnPreference(object s, UserPreferenceChangedEventArgs e) => Ui(() => { if (light != Settings.Light || barLight != Settings.TaskbarLight || contrast || Settings.Contrast) Settings.Announce(); });

        void OnShortcut(int way)
        {
            flyout.NudgeAll(way * Hotkeys.Step);
            Tip();
            if (!flyout.Visible) levelBar.Show(flyout.Level, Cursor.Position);
        }

        string Obey(Command command)
        {
            const int patience = 3000;
            string reply = null;
            int taken = 0;
            using (var done = new ManualResetEventSlim())
            {
                Ui(() =>
                {
                    if (Interlocked.Exchange(ref taken, 1) != 0) return;
                    reply = Commands.Do(command, engine, flyout);
                    Tip();
                    window?.ShowScreens();
                    try { done.Set(); } catch (ObjectDisposedException) { }
                });
                if (!done.Wait(patience))
                {
                    bool started = Interlocked.Exchange(ref taken, 1) != 0;
                    if (!started || !done.Wait(patience)) return Command.Failed + "Let There Be Light is busy. Try again in a moment.";
                }
            }
            return Commands.Settle(command, engine, reply, patience);
        }

        void Toggle()
        {
            if (flyout.Visible) { flyout.Dismiss(); return; }
            if ((DateTime.UtcNow - flyout.HiddenAt).TotalMilliseconds < 250) return;
            flyout.Popup(Anchor());
        }

        Rectangle Anchor()
        {
            var r = IconRect();
            return r.IsEmpty ? Screen.PrimaryScreen.Bounds : r;
        }

        void Tip()
        {
            string text = string.Join("\n", Screens.InUse(engine).Where(d => d.Ok).Select(d => Screens.NameOf(d) + " " + d.Value + "%"));
            icon.Text = text.Length == 0 ? "Let There Be Light" : text.Length > 63 ? text.Substring(0, 63) : text;
        }

        void BuildMenu()
        {
            menu.Items.Clear();
            menu.Items.Add("Settings", null, (s, e) => { flyout.Aim(Anchor()); OpenSettings(); });
            if (Pin.Able)
            {
                bool pinned = Pin.State(Application.ExecutablePath) == 1;
                menu.Items.Add(new ToolStripMenuItem("Keep next to the clock", null, (s, e) => Pin.WhenReady(Application.ExecutablePath, !pinned)) { Checked = pinned });
            }
            menu.Items.Add("Find screens again", null, (s, e) => engine.Search());
            var missing = Screens.Missing(Screens.InUse(engine).Where(d => !d.Ok).ToList(), false);
            if (missing != null) menu.Items.Add(missing.Title.Replace("&", "&&") + ": " + missing.Text, null, (s, e) => { flyout.Aim(Anchor()); OpenSettings(SettingsWindow.ScreensPage); });
            for (int i = 0; i < Hotkeys.Names.Length; i++)
                if (hotkeys.Trouble(i).Length > 0) menu.Items.Add("Shortcut off: " + hotkeys.Trouble(i), null, (s, e) => { flyout.Aim(Anchor()); OpenSettings(SettingsWindow.BrightnessPage); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, (s, e) => Application.Exit());
        }

        void Restyle()
        {
            hotkeys.Apply();
            keys.Check();
            Remind();
            flyout.Redress();
            PaintIcon();
            auto.Tick();
            flyout.Sync();
            Tip();
        }

        void OpenSettings(int page = -1)
        {
            var area = flyout.Home;
            flyout.Dismiss();
            if (window == null)
            {
                window = new SettingsWindow(engine, hotkeys, area, flyout.Zoom);
                window.FormClosed += (s, e) => { window.Dispose(); window = null; GC.Collect(); };
                window.Show();
            }
            if (page >= 0) window.Open(page);
            window.Activate();
        }

        void PaintIcon()
        {
            light = Settings.Light;
            barLight = Settings.TaskbarLight;
            contrast = Settings.Contrast;
            var logo = Logos.All[Logos.Find(Settings.Icon)];
            uint dpi = GetDpiForWindow(FindWindow("Shell_TrayWnd", null));
            int size = dpi == 0 ? SystemInformation.SmallIconSize.Width : (int)Math.Round(16 * dpi / 96f);
            using (var bmp = logo.Glyph(size, Settings.TaskbarLight ? D.C(0x1B1B1B) : Color.White))
            {
                var old = icon.Icon;
                IntPtr h = bmp.GetHicon();
                using (var temp = Icon.FromHandle(h)) icon.Icon = (Icon)temp.Clone();
                DestroyIcon(h);
                old?.Dispose();
            }
        }

        Rectangle IconRect()
        {
            const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance;
            var window = typeof(NotifyIcon).GetField("window", hidden)?.GetValue(icon) as NativeWindow;
            var id = typeof(NotifyIcon).GetField("id", hidden)?.GetValue(icon);
            if (window == null || id == null) return Rectangle.Empty;
            var who = new IconId { Size = Marshal.SizeOf(typeof(IconId)), Window = window.Handle, Id = Convert.ToUInt32(id) };
            return Shell_NotifyIconGetRect(ref who, out Native.Rect r) == 0 ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : Rectangle.Empty;
        }

        // Tray icons never receive wheel messages, so a global hook runs only while the pointer is over ours.
        void Listen()
        {
            if (hook != IntPtr.Zero) return;
            engine.RefreshIfStale();
            wheel = 0;
            iconRect = IconRect();
            if (iconRect.IsEmpty) return;
            hook = SetWindowsHookEx(14, hookProc, GetModuleHandle(null), 0);
        }

        IntPtr OnMouse(int code, IntPtr message, ref MouseData data)
        {
            var current = hook;
            if (code >= 0)
            {
                if (!iconRect.Contains(data.X, data.Y))
                {
                    UnhookWindowsHookEx(hook);
                    hook = IntPtr.Zero;
                }
                else if ((int)message == 0x20A)
                {
                    int by = Flyout.Notches(ref wheel, (short)(data.Data >> 16)) * 2;
                    if (by != 0) Ui(() => { flyout.NudgeAll(by); Tip(); });
                    return new IntPtr(1);
                }
            }
            return CallNextHookEx(current, code, message, ref data);
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
            SystemEvents.DisplaySettingsChanged -= OnDisplays;
            SystemEvents.PowerModeChanged -= OnPower;
            SystemEvents.UserPreferenceChanged -= OnPreference;
            Settings.Changed -= Restyle;
            Settings.Flush();
            commands.Dispose();
            hotkeys.Dispose();
            keys.Dispose();
            wake.Dispose();
            levelBar.Dispose();
            auto.Dispose();
            icon.Visible = false;
            icon.Dispose();
            engine.Dispose();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct IconId { public int Size; public IntPtr Window; public uint Id; public Guid Guid; }

        [StructLayout(LayoutKind.Sequential)]
        struct MouseData { public int X, Y; public int Data, Flags, Time; public IntPtr Extra; }

        delegate IntPtr MouseProc(int code, IntPtr message, ref MouseData data);

        [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref IconId id, out Native.Rect rect);
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int kind, MouseProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr message, ref MouseData data);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string kind, string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    }

    static class Uninstall
    {
        public static int Run(bool silent)
        {
            if (!silent && MessageBox.Show("Remove Let There Be Light from this computer?", "Let There Be Light", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 1;
            if (!Running.Stop())
            {
                if (!silent) MessageBox.Show("Let There Be Light is still open. Quit it first, then try again.", "Let There Be Light");
                return 1;
            }
            Pin.Forget(Application.ExecutablePath);
            Settings.AtLogin = false;
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LetThereBeLight", false);
            Files.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Let There Be Light.lnk"));
            Settings.Erase();
            if (!silent) MessageBox.Show("Let There Be Light is removed.", "Let There Be Light");
            Files.DeleteLater(Application.ExecutablePath);
            return 0;
        }
    }
}
