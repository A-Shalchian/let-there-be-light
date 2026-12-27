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
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace LetThereBeLight
{
    static class Settings
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "LetThereBeLight";
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LetThereBeLight");
        static readonly string file = Path.Combine(Folder, "design.txt");
        static string design;

        public static string Design
        {
            get
            {
                if (design == null) try { design = File.ReadAllText(file).Trim(); } catch (IOException) { design = ""; }
                return design;
            }
            set
            {
                design = value;
                try { Directory.CreateDirectory(Folder); File.WriteAllText(file, value); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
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

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Contains("--uninstall")) return Uninstall.Run(args.Contains("/S"));
            if (args.Length > 1 && args[0] == "--shots") { Dev.Shots(args[1]); return 0; }
            if (args.Length > 1 && args[0] == "--bench") { Dev.Bench(args[1]); return 0; }
            if (args.Length > 1 && args[0] == "--icon") { Dev.Ico(args[1]); return 0; }
            if (args.Length > 1 && args[0] == "--selftest") return Dev.SelfTest(args[1]);

            using (var mutex = new Mutex(true, @"Local\LetThereBeLight", out bool first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\LetThereBeLight.Show"))
            {
                if (!first) { AllowSetForegroundWindow(-1); show.Set(); return 0; }
                using (var tray = new Tray(!args.Contains("--tray")))
                {
                    ThreadPool.RegisterWaitForSingleObject(show, (s, t) => tray.Open(), null, -1, false);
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
        readonly Flyout flyout;
        readonly MouseProc hookProc;
        IntPtr hook;
        Rectangle iconRect;
        bool lightTaskbar;

        public Tray(bool open)
        {
            flyout = new Flyout(engine);
            var force = flyout.Handle;
            hookProc = OnMouse;
            PaintIcon();
            icon.Text = "Let There Be Light";
            icon.Visible = true;
            icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Toggle(); };
            icon.MouseMove += (s, e) => Listen();
            menu.Opening += (s, e) => BuildMenu();
            menu.Items.Add("Loading");
            icon.ContextMenuStrip = menu;
            flyout.MenuWanted += p => { BuildMenu(); menu.Show(p); };
            engine.Changed += () => Ui(() => { flyout.Sync(); Tip(); });
            SystemEvents.DisplaySettingsChanged += OnDisplays;
            SystemEvents.PowerModeChanged += OnPower;
            SystemEvents.UserPreferenceChanged += OnPreference;
            if (open) Ui(Toggle);
        }

        void Ui(Action a)
        {
            try { flyout.BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        public void Open() => Ui(() => { if (!flyout.Visible) flyout.Popup(Anchor()); });

        void OnDisplays(object s, EventArgs e) => engine.Refresh(1500);
        void OnPower(object s, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Resume) engine.Refresh(4000); }
        void OnPreference(object s, UserPreferenceChangedEventArgs e) => Ui(() => { if (TaskbarIsLight() != lightTaskbar) PaintIcon(); });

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
            string text = string.Join("\n", engine.Snapshot().Where(d => d.Ok).Select(d => d.Name + " " + d.Value + "%"));
            icon.Text = text.Length == 0 ? "Let There Be Light" : text.Length > 63 ? text.Substring(0, 63) : text;
        }

        void BuildMenu()
        {
            menu.Items.Clear();
            var designs = new ToolStripMenuItem("Design");
            for (int i = 0; i < Designs.All.Length; i++)
            {
                int k = i;
                designs.DropDownItems.Add(new ToolStripMenuItem((i + 1).ToString("00") + "  " + Designs.All[i].Name, null, (s, e) => { flyout.DesignIndex = k; if (!flyout.Visible) flyout.Popup(Anchor()); }) { Checked = i == flyout.DesignIndex });
            }
            menu.Items.Add(designs);
            menu.Items.Add("Find screens again", null, (s, e) => engine.Refresh());
            menu.Items.Add(new ToolStripMenuItem("Start with Windows", null, (s, e) => Settings.AtLogin = !Settings.AtLogin) { Checked = Settings.AtLogin });
            foreach (var d in engine.Snapshot().Where(d => !d.Ok))
                menu.Items.Add(new ToolStripMenuItem(d.Name + " ignores brightness commands. Turn on DDC/CI in its own menu.") { Enabled = false });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, (s, e) => Application.Exit());
        }

        static bool TaskbarIsLight()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return k?.GetValue("SystemUsesLightTheme") is int v && v == 1;
        }

        void PaintIcon()
        {
            lightTaskbar = TaskbarIsLight();
            int size = SystemInformation.SmallIconSize.Width;
            using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    D.Quality(g);
                    D.Sun(g, size / 2f, size / 2f, size * 0.46f, lightTaskbar ? D.C(0x1B1B1B) : Color.White, 0.7f);
                }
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
                    int by = Math.Sign((short)(data.Data >> 16)) * 2;
                    Ui(() => { flyout.NudgeAll(by); Tip(); });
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
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    }

    static class Uninstall
    {
        public static int Run(bool silent)
        {
            if (!silent && MessageBox.Show("Remove Let There Be Light from this computer?", "Let There Be Light", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 1;
            string exe = Application.ExecutablePath, folder = Path.GetDirectoryName(exe);
            foreach (var p in Process.GetProcessesByName("LetThereBeLight"))
                if (p.Id != Process.GetCurrentProcess().Id) { p.Kill(); p.WaitForExit(3000); }
            Settings.AtLogin = false;
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LetThereBeLight", false);
            File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Let There Be Light.lnk"));
            string saved = Path.Combine(Settings.Folder, "design.txt");
            if (File.Exists(saved)) File.Delete(saved);
            if (Directory.Exists(Settings.Folder) && !Directory.EnumerateFileSystemEntries(Settings.Folder).Any()) Directory.Delete(Settings.Folder);
            if (!silent) MessageBox.Show("Let There Be Light is removed.", "Let There Be Light");
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del /q \"" + exe + "\" & rmdir \"" + folder + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
            return 0;
        }
    }

    static class Dev
    {
        public static void Shots(string folder)
        {
            Directory.CreateDirectory(folder);
            for (int i = 0; i < Designs.All.Length; i++)
            {
                var items = new List<Item>
                {
                    new Item { Id = "*", Name = "All", Kind = Kind.All, Value = 58, Shown = 58 },
                    new Item { Id = "a", Name = "Laptop", Kind = Kind.Laptop, Value = 82, Shown = 82 },
                    new Item { Id = "b", Name = "HKC 24E4", Kind = Kind.Monitor, Value = 34, Shown = 34 }
                };
                using (var bmp = Painter.Render(Designs.All[i], items, 2, -1, i, ""))
                    bmp.Save(Path.Combine(folder, (i + 1).ToString("00") + "-" + Designs.All[i].Name.ToLowerInvariant().Replace(' ', '-') + ".png"), ImageFormat.Png);
            }
        }

        public static void Bench(string report)
        {
            var items = Enumerable.Range(0, 3).Select(i => new Item { Id = "" + i, Name = "Screen " + i, Kind = (Kind)i, Value = 60, Shown = 60 }).ToList();
            var lines = new List<string>();
            foreach (var d in Designs.All)
            {
                Painter.Render(d, items, 1, -1, 0, "").Dispose();
                var watch = Stopwatch.StartNew();
                for (int i = 0; i < 30; i++) Painter.Render(d, items, 1, -1, 0, "").Dispose();
                double render = watch.Elapsed.TotalMilliseconds / 30;
                using (var content = new Bitmap(340, 330, PixelFormat.Format32bppPArgb))
                using (var g = Graphics.FromImage(content))
                {
                    D.Quality(g);
                    watch.Restart();
                    for (int i = 0; i < 30; i++) { d.Back(g, new RectangleF(0, 0, 340, 330)); for (int k = 0; k < 3; k++) d.Paint(g, d.Cell(k, 3), items[k]); }
                    lines.Add(d.Name.PadRight(14) + " total " + render.ToString("0.0") + " ms, design part " + (watch.Elapsed.TotalMilliseconds / 30).ToString("0.0"));
                }
            }
            File.WriteAllLines(report, lines);
        }

        public static void Ico(string path)
        {
            int[] sizes = { 16, 20, 24, 32, 48, 64, 256 };
            var images = sizes.Select(s =>
            {
                using (var bmp = new Bitmap(s, s, PixelFormat.Format32bppArgb))
                using (var stream = new MemoryStream())
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        D.Quality(g);
                        var box = new RectangleF(0, 0, s, s);
                        D.Card(g, box, s * 0.23f, q =>
                        {
                            D.Grad(q, box, 90, D.C(0x2B2F77), D.C(0xE8645A), D.C(0xFFC163));
                            D.Halo(q, s / 2f, s * 0.56f, s * 0.46f, Color.FromArgb(210, 255, 236, 180));
                            D.Sun(q, s / 2f, s * 0.5f, s * 0.36f, Color.White, 0.8f);
                        });
                    }
                    bmp.Save(stream, ImageFormat.Png);
                    return stream.ToArray();
                }
            }).ToList();
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] % 256)); w.Write((byte)(sizes[i] % 256)); w.Write((short)0);
                    w.Write((short)1); w.Write((short)32); w.Write(images[i].Length); w.Write(offset);
                    offset += images[i].Length;
                }
                foreach (var image in images) w.Write(image);
            }
        }

        public static int SelfTest(string report)
        {
            var lines = new List<string>();
            bool good = true;
            using (var engine = new Engine())
            using (var done = new AutoResetEvent(false))
            {
                engine.Changed += () => done.Set();
                var watch = Stopwatch.StartNew();
                done.WaitOne(10000);
                lines.Add("scan " + watch.ElapsedMilliseconds + "ms");
                foreach (var d in engine.Snapshot())
                {
                    if (!d.Ok) { lines.Add(d.Name + " no control"); continue; }
                    int target = d.Value >= 90 ? d.Value - 10 : d.Value + 10;
                    for (int i = 1; i <= 10; i++) engine.Set(d.Id, d.Value + (target - d.Value) * i / 10);
                    int read = Reread(engine, done, d.Id);
                    engine.Set(d.Id, d.Value);
                    int back = Reread(engine, done, d.Id);
                    bool ok = read == target && back == d.Value;
                    good &= ok;
                    lines.Add((ok ? "PASS " : "FAIL ") + d.Name + " was " + d.Value + " asked " + target + " read " + read + " restored " + back);
                }
            }
            File.WriteAllLines(report, lines);
            return good ? 0 : 1;
        }

        static int Reread(Engine engine, AutoResetEvent done, string id)
        {
            Thread.Sleep(1200);
            done.Reset();
            engine.Refresh();
            done.WaitOne(10000);
            return engine.Snapshot().First(d => d.Id == id).Value;
        }
    }
}
