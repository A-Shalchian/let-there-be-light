using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer = System.Threading.Timer;

namespace LetThereBeLight
{
    static class Dev
    {
        [STAThread]
        static int Main(string[] args)
        {
            switch (args[0])
            {
                case "icon": Ico(args[1], Logos.All[Logos.Find(args[2])], 16, 20, 24, 32, 48, 64, 256); return 0;
                case "shots": Shots(args[1]); return 0;
                case "logos": LogoSheet(args[1], args[2]); return 0;
                case "tray": TraySheet(args[1]); return 0;
                case "web": Web(args[1]); return 0;
                case "demo": Demo(int.Parse(args[1]), int.Parse(args[2])); return 0;
                case "windows": WindowSheet(args[1]); return 0;
                case "small": SmallSheet(args[1]); return 0;
                case "sun": return CompareSun(args[1]);
                case "focus": FocusSheet(args[1]); return 0;
                case "missing": MissingSheet(args[1]); return 0;
                case "contrast": ContrastSheet(args[1]); return 0;
                case "levelbar": BarSheet(args[1]); return 0;
                case "selftest": return SelfTest();
                case "autotest": return AutoTest();
                case "crash": return Crash(args[1]);
                case "helper": return Helper(args[1] == "stubborn");
            }
            return 2;
        }

        static List<Item> Sample(float all, float laptop, float monitor) => new List<Item>
        {
            new Item { Name = "All", Kind = Kind.All, Shown = all },
            new Item { Name = "Monitor", Kind = Kind.Monitor, Shown = monitor },
            new Item { Name = "Laptop", Kind = Kind.Laptop, Shown = laptop }
        };

        static void Shots(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (bool light in new[] { false, true })
            {
                Designs.Dress(light);
                foreach (var d in Designs.All)
                    using (var bmp = Painter.Render(d, Sample(58, 82, 34), 2, -1, false, ""))
                        bmp.Save(Path.Combine(folder, d.Name.ToLowerInvariant() + (light ? "-light" : "-dark") + ".png"), ImageFormat.Png);
            }
        }

        static void Hide()
        {
            SetThreadDesktop(CreateDesktop("LightDev" + Process.GetCurrentProcess().Id, null, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero));
            Settings.Use(Path.Combine(Path.GetTempPath(), "LightDev" + Process.GetCurrentProcess().Id));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
        }

        static void WindowSheet(string folder)
        {
            Hide();
            Directory.CreateDirectory(folder);
            foreach (string look in new[] { "dark", "light" })
            {
                Settings.Look = look;
                Settings.Shortcuts = true;
                Settings.Hide("m3", true);
                Settings.SetLimits("m1", new Limits(15, 80));
                Designs.Dress(look == "light");
                foreach (float scale in new[] { 1f, 1.5f })
                    using (var engine = Fake(
                        Screen("m1", "DELL U2720Q", true, 72), Screen("m2", "LG ULTRAWIDE", false),
                        Screen("m3", "Living room television with a very long name", false), Screen("p1", "Laptop", true, 50, true)))
                    using (var other = new Hotkeys())
                    using (var hotkeys = new Hotkeys())
                    using (var window = new SettingsWindow(engine, hotkeys, new Rectangle(0, 0, 4000, 4000), scale))
                    {
                        other.Apply();
                        Settings.SetShortcut(1, new Hotkey(Hotkey.Ctrl | Hotkey.Alt, Keys.F9));
                        hotkeys.Apply();
                        window.Show();
                        for (int page = 0; page < SettingsWindow.Tabs.Length; page++)
                        {
                            window.Open(page);
                            Snap(window, Path.Combine(folder, "settings-" + SettingsWindow.Tabs[page].ToLowerInvariant() + "-" + look + "-" + scale * 100 + ".png"));
                        }
                        Settings.Auto = Settings.BySun = Settings.NightWaits = true;
                        Settings.City = Cities.Find("Toronto, Canada");
                        window.Open(SettingsWindow.BrightnessPage);
                        Snap(window, Path.Combine(folder, "settings-sunrise-" + look + "-" + scale * 100 + ".png"));
                        Settings.Auto = Settings.BySun = Settings.NightWaits = false;
                        window.Close();
                    }
            }
            Directory.Delete(Settings.Folder, true);
        }

        static Display Screen(string id, string name, bool ok, int value = 0, bool builtIn = false) => new Display { Id = id, Name = name, Ok = ok, Value = value, Internal = builtIn };

        static Engine Fake(params Display[] displays)
        {
            var engine = new Engine();
            Fake(engine, displays);
            return engine;
        }

        static void Fake(Engine engine, params Display[] displays) =>
            typeof(Engine).GetField("displays", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(engine, displays.ToList());

        static void MissingSheet(string folder)
        {
            Hide();
            Directory.CreateDirectory(folder);
            var dell = Screen("a", "DELL U2720Q", false);
            var laptop = Screen("b", "Laptop", false, 0, true);
            var tv = Screen("c", "Living room television with a very long name", false);
            dell.Why = Why.Hdr;
            laptop.Why = Why.Laptop;
            var cases = new[]
            {
                new { Items = new List<Item>(), Missing = new List<Display> { dell }, Looking = false, Hot = -1 },
                new { Items = new List<Item>(), Missing = new List<Display> { laptop }, Looking = false, Hot = Painter.Retry },
                new { Items = Sample(58, 82, 34).Skip(1).Take(1).ToList(), Missing = new List<Display> { tv }, Looking = false, Hot = Painter.Why },
                new { Items = Sample(58, 82, 34), Missing = new List<Display> { dell, laptop, tv }, Looking = false, Hot = -1 },
                new { Items = Sample(58, 82, 34), Missing = new List<Display> { dell }, Looking = true, Hot = -1 },
                new { Items = new List<Item>(), Missing = new List<Display>(), Looking = false, Hot = -1 }
            };
            foreach (var d in Designs.All)
                using (var sheet = new Bitmap(cases.Length * 430, d.Columns ? 720 : 860))
                using (var g = Graphics.FromImage(sheet))
                {
                    for (int look = 0; look < 2; look++)
                    {
                        d.Dress(look == 1);
                        using (var b = new SolidBrush(look == 0 ? D.C(0x3A4152) : D.C(0xC9D2E0))) g.FillRectangle(b, 0, look * sheet.Height / 2, sheet.Width, sheet.Height / 2);
                        for (int i = 0; i < cases.Length; i++)
                            using (var bmp = Painter.Render(d, cases[i].Items, 1, cases[i].Hot, false, Screens.Empty(true, cases[i].Missing, cases[i].Missing.Count == 0), Screens.Missing(cases[i].Missing, cases[i].Looking)))
                                g.DrawImageUnscaled(bmp, i * 430 + 10, look * sheet.Height / 2 + 4);
                    }
                    sheet.Save(Path.Combine(folder, "missing-" + d.Name.ToLowerInvariant() + ".png"), ImageFormat.Png);
                }
        }

        static void FocusSheet(string path)
        {
            int[] stops = { 0, 1, Painter.Why, Painter.Retry, Painter.AutoSwitch, Painter.Menu, 0, 1 };
            var dell = Screen("a", "DELL U2720Q", false);
            using (var sheet = new Bitmap(stops.Length * 400, Designs.All.Length * 420))
            using (var g = Graphics.FromImage(sheet))
            {
                for (int i = 0; i < Designs.All.Length; i++)
                    for (int k = 0; k < stops.Length; k++)
                    {
                        Designs.Dress(k % 2 == 1);
                        using (var b = new SolidBrush(k % 2 == 0 ? D.C(0x3A4152) : D.C(0xC9D2E0))) g.FillRectangle(b, k * 400, i * 420, 400, 420);
                        var items = Sample(58, 82, 34);
                        foreach (var item in items) item.Value = (int)item.Shown;
                        if (k == 6) items[0].Typed = "";
                        if (k == 7) items[1].Typed = "100";
                        using (var bmp = Painter.Render(Designs.All[i], items, 1, -1, k % 2 == 0, "", Screens.Missing(new List<Display> { dell }, false), stops[k])) g.DrawImageUnscaled(bmp, k * 400 + 4, i * 420 + 4);
                    }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        static readonly Dictionary<KnownColor, int> aquatic = new Dictionary<KnownColor, int>
        {
            { KnownColor.Window, 0x202020 }, { KnownColor.WindowText, 0xFFFFFF }, { KnownColor.Highlight, 0x8EE3F0 },
            { KnownColor.HighlightText, 0x263B50 }, { KnownColor.GrayText, 0xA6A6A6 }
        }, desert = new Dictionary<KnownColor, int>
        {
            { KnownColor.Window, 0xFFFAEF }, { KnownColor.WindowText, 0x3D3D3D }, { KnownColor.Highlight, 0x903909 },
            { KnownColor.HighlightText, 0xFFF5E3 }, { KnownColor.GrayText, 0x676767 }
        };

        // Changes the system colors of this test program only. Windows keeps its own.
        static void Wear(Dictionary<KnownColor, int> colors)
        {
            bool made = Color.FromKnownColor(KnownColor.Window).A == 255;
            var table = (int[])typeof(Color).Assembly.GetType("System.Drawing.KnownColorTable").GetField("colorTable", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            foreach (var c in colors) table[(int)c.Key] = made ? unchecked((int)0xFF000000) | c.Value : 0;
        }

        static void ContrastSheet(string folder)
        {
            Hide();
            Directory.CreateDirectory(folder);
            Settings.HighContrast = () => true;
            foreach (var look in new[] { aquatic, desert })
            {
                string name = look == aquatic ? "aquatic" : "desert";
                Wear(look);
                Designs.Dress(false);
                Designs.Dress(true);
                int[] stops = { -1, 1, Painter.Why, Painter.Retry, 0, 1 };
                var dell = Screen("a", "DELL U2720Q", false);
                using (var sheet = new Bitmap(stops.Length * 400, 500))
                using (var g = Graphics.FromImage(sheet))
                {
                    g.Clear(D.C(0x808890));
                    for (int k = 0; k < stops.Length; k++)
                    {
                        var items = Sample(58, 100, 0);
                        foreach (var item in items) item.Value = (int)item.Shown;
                        if (k == 4) items[0].Typed = "";
                        if (k == 5) items[1].Typed = "73";
                        using (var bmp = Painter.Render(Designs.Now, items, 1, k == 0 ? Painter.Menu : k == 1 ? Painter.Retry : -1, k % 2 == 0, "", Screens.Missing(new List<Display> { dell }, k == 2), stops[k])) g.DrawImageUnscaled(bmp, k * 400 + 4, 4);
                    }
                    int x = 20;
                    foreach (int? level in new int?[] { 0, 64, 100, null })
                        using (var bar = new Bitmap(LevelBar.SizeAt(1).Width, LevelBar.SizeAt(1).Height, PixelFormat.Format32bppPArgb))
                        {
                            LevelBar.Paint(bar, level, 1);
                            g.DrawImageUnscaled(bar, x, 440);
                            x += bar.Width + 20;
                        }
                    sheet.Save(Path.Combine(folder, "panel-" + name + ".png"), ImageFormat.Png);
                }
                Settings.Shortcuts = true;
                Settings.Hide("m3", true);
                using (var engine = Fake(Screen("m1", "DELL U2720Q", true, 72), Screen("m2", "LG ULTRAWIDE", false), Screen("m3", "TV", false), Screen("p1", "Laptop", true, 50, true)))
                using (var hotkeys = new Hotkeys())
                using (var window = new SettingsWindow(engine, hotkeys, new Rectangle(0, 0, 4000, 4000), 1))
                {
                    const int updateUiState = 0x128, showFocus = 0x10002;
                    window.Show();
                    SendMessage(window.Handle, updateUiState, (IntPtr)showFocus, IntPtr.Zero);
                    for (int page = 0; page < SettingsWindow.Tabs.Length; page++)
                    {
                        window.Open(page);
                        foreach (var box in All(window).OfType<TextBox>()) box.BackColor = Color.FromArgb(box.BackColor.ToArgb());
                        if (page == SettingsWindow.BrightnessPage) All(window).OfType<Switch>().First(b => b.Checked && b.Visible).Select();
                        Snap(window, Path.Combine(folder, "settings-" + SettingsWindow.Tabs[page].ToLowerInvariant() + "-" + name + ".png"));
                    }
                    window.Close();
                }
            }
            Directory.Delete(Settings.Folder, true);
        }

        static void TestContrast(Action<string, bool> yes)
        {
            bool on = false;
            Settings.HighContrast = () => on;
            Settings.Theme = "Pillars";
            using (var engine = Fake(Screen("a", "DELL", true, 40), Screen("p", "Laptop", true, 60, true)))
            using (var auto = new Auto(engine))
            using (var flyout = new Flyout(engine, auto))
            using (var hotkeys = new Hotkeys())
            using (var window = new SettingsWindow(engine, hotkeys, new Rectangle(0, 0, 4000, 4000), 1))
            using (var bar = new Bitmap(LevelBar.SizeAt(1).Width, LevelBar.SizeAt(1).Height, PixelFormat.Format32bppPArgb))
            {
                Func<string> look = () => ((Design)typeof(Flyout).GetField("look", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(flyout)).Name;
                Action follow = () => flyout.Redress();
                Settings.Changed += follow;
                window.Show();
                flyout.Sync(true);
                flyout.Popup(System.Windows.Forms.Screen.PrimaryScreen.Bounds);
                var usual = flyout.Size;
                yes("without high contrast the theme shows", look() == "Pillars" && window.BackColor != SystemColors.Window);
                on = true;
                Settings.Announce();
                yes("high contrast changes the open panel and settings", look() == "Contrast" && window.BackColor == SystemColors.Window);
                yes("the chosen theme is kept", Settings.Theme == "Pillars");
                var voice = flyout.AccessibilityObject;
                yes("every part has its place in high contrast", Enumerable.Range(0, voice.GetChildCount()).Select(voice.GetChild).All(p => p.Bounds.Width > 10 && flyout.Bounds.Contains(p.Bounds)));
                yes("the number is inside its slider in high contrast", Designs.Now.Cell(1, 3).Contains(Designs.Now.Digits(Designs.Now.Cell(1, 3))));
                LevelBar.Paint(bar, 50, 1);
                yes("the level bar uses the colors of the user", bar.GetPixel(20, 8).ToArgb() == SystemColors.Window.ToArgb());
                using (var picture = Painter.Render(Designs.Now, Sample(50, 50, 50), 1, -1, false, ""))
                    yes("the panel uses the colors of the user", picture.GetPixel((int)Painter.Margin + 5, (int)Painter.Margin + 60).ToArgb() == SystemColors.Window.ToArgb());
                on = false;
                Settings.Announce();
                yes("switching it off brings the theme back", look() == "Pillars" && window.BackColor != SystemColors.Window);
                Settings.Changed -= follow;
                window.Close();
                flyout.Dismiss();
            }
            Settings.Theme = "Horizon";
            Settings.HighContrast = () => false;
        }

        static void BarSheet(string path)
        {
            Hide();
            using (var sheet = new Bitmap(1180, 420))
            using (var g = Graphics.FromImage(sheet))
            {
                D.Grad(g, new RectangleF(0, 0, 1180, 420), 0, D.C(0x20304A), D.C(0xDDE6F2));
                for (int row = 0; row < 2; row++)
                {
                    Settings.Look = row == 0 ? "dark" : "light";
                    int x = 20, y = 20;
                    foreach (int? level in new int?[] { 0, 5, 64, 100, null })
                    {
                        float scale = level == 64 || level == 100 ? 1.5f : 1;
                        var size = LevelBar.SizeAt(scale);
                        using (var bar = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
                        {
                            LevelBar.Paint(bar, level, scale);
                            if (x + size.Width > 1180) { x = 20; y += 90; }
                            g.DrawImageUnscaled(bar, x, y + row * 200);
                        }
                        x += size.Width + 20;
                    }
                }
                sheet.Save(path, ImageFormat.Png);
            }
            Directory.Delete(Settings.Folder, true);
        }

        static void SmallSheet(string path)
        {
            Hide();
            using (var engine = Fake(Enumerable.Range(1, 6).Select(i => Screen("m" + i, "Monitor " + i, i != 3, i * 10)).ToArray()))
            using (var hotkeys = new Hotkeys())
            using (var window = new SettingsWindow(engine, hotkeys, new Rectangle(0, 0, 1366, 600), 1))
            {
                window.Show();
                window.Open(SettingsWindow.ScreensPage);
                Snap(window, path);
                window.Close();
            }
        }

        static void Snap(Form window, string path)
        {
            Application.DoEvents();
            using (var bmp = new Bitmap(window.Width, window.Height))
            {
                window.DrawToBitmap(bmp, new Rectangle(Point.Empty, window.Size));
                bmp.Save(path, ImageFormat.Png);
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDesktop(string name, string device, IntPtr mode, int flags, uint access, IntPtr security);
        [DllImport("user32.dll")] static extern bool SetThreadDesktop(IntPtr desktop);

        static void LogoSheet(string path, string tray)
        {
            const int w = 440, h = 250, cols = 4;
            int rows = (Logos.All.Length + cols - 1) / cols;
            using (var real = new Bitmap(tray))
            using (var sheet = new Bitmap(w * cols, h * rows))
            using (var g = Graphics.FromImage(sheet))
            {
                D.Quality(g);
                g.Clear(D.C(0xE9EBF1));
                for (int i = 0; i < Logos.All.Length; i++)
                {
                    var logo = Logos.All[i];
                    float x = i % cols * w, y = i / cols * h;
                    D.Fill(g, new RectangleF(x + 8, y + 8, w - 16, h - 16), 14, Color.White);
                    D.T(g, (i + 1) + "  " + logo.Name, D.F("Segoe UI Semibold", 18), D.C(0x1A1D33), new RectangleF(x + 24, y + 18, 300, 26));
                    logo.Tile(g, new RectangleF(x + 24, y + 56, 104, 104));
                    using (var small = new Bitmap(20, 20))
                    {
                        using (var q = Graphics.FromImage(small)) { D.Quality(q); logo.Paint(q, 20, Color.White); }
                        using (var crop = new Bitmap(136, 96))
                        {
                            using (var q = Graphics.FromImage(crop))
                            {
                                q.DrawImage(real, new Rectangle(0, 0, 136, 96), 45, 32, 136, 96, GraphicsUnit.Pixel);
                                using (var b = new SolidBrush(real.GetPixel(87, 74))) q.FillRectangle(b, 8, 8, 28, 28);
                                q.DrawImageUnscaled(small, 12, 12);
                            }
                            g.InterpolationMode = InterpolationMode.NearestNeighbor;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            g.DrawImage(crop, new RectangleF(x + 150, y + 56, 136 * 1.95f, 96 * 1.6f), new RectangleF(0, 0, 136, 78.8f), GraphicsUnit.Pixel);
                            D.Quality(g);
                        }
                    }
                    using (var state = new Bitmap(20, 20))
                    {
                        using (var q = Graphics.FromImage(state)) { D.Quality(q); logo.Paint(q, 20, D.C(0x1B1B1B)); }
                        D.Fill(g, new RectangleF(x + 24, y + 176, 104, 36), 8, D.C(0xEEF0F5));
                        g.DrawImageUnscaled(state, (int)x + 36, (int)y + 184);
                        D.T(g, "light bar", D.F("Segoe UI", 12), D.C(0x5A6080), new RectangleF(x + 64, y + 176, 60, 36));
                    }
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        static void TraySheet(string path)
        {
            using (var sheet = new Bitmap(1300, 640))
            using (var g = Graphics.FromImage(sheet))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                var logo = Logos.All[Logos.Find("Dimmer")];
                for (int row = 0; row < 2; row++)
                {
                    g.FillRectangle(new SolidBrush(D.C(row == 0 ? 0x202024 : 0xEEEEF2)), 0, row * 320, 1300, 320);
                    int x = 20;
                    foreach (int s in new[] { 16, 20, 24, 32 })
                        using (var glyph = logo.Glyph(s, row == 0 ? Color.White : D.C(0x1B1B1B)))
                        {
                            int zoom = 256 / s;
                            g.DrawImage(glyph, x, row * 320 + 32, s * zoom, s * zoom);
                            g.DrawImage(glyph, x + s * zoom + 8, row * 320 + 32, s, s);
                            x += s * zoom + 60;
                        }
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        static void Web(string folder)
        {
            var logo = Logos.All[Logos.Find("Dimmer")];
            using (var bmp = logo.Tile(64)) bmp.Save(Path.Combine(folder, "icon-64.png"), ImageFormat.Png);
            using (var bmp = logo.Tile(180)) bmp.Save(Path.Combine(folder, "apple-touch-icon.png"), ImageFormat.Png);
            Ico(Path.Combine(folder, "favicon.ico"), logo, 16, 32, 48);
        }

        static void Ico(string path, Logo logo, params int[] sizes)
        {
            var images = sizes.Select(s =>
            {
                using (var bmp = logo.Tile(s))
                using (var stream = new MemoryStream())
                {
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

        static float Ease(float t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);

        static void Demo(int first, int count)
        {
            const int w = 1280, h = 800, fps = 30;
            const float scale = 1.45f, left = 706, top = 118;
            var design = Designs.All[0];
            design.Dress(false);
            var track = design.Track(design.Cell(0, 3));
            Func<int, float, PointF> knob = (row, v) => new PointF(
                left + (Painter.Margin + track.X + track.Width * v / 100) * scale,
                top + (Painter.Margin + design.Cell(row, 3).Y + 46) * scale);
            var steps = new[]
            {
                new { At = 0.9f, For = 1.7f, Row = 1, From = 60f, To = 14f },
                new { At = 3.4f, For = 1.5f, Row = 2, From = 60f, To = 90f },
                new { At = 5.8f, For = 1.7f, Row = 0, From = 52f, To = 100f },
                new { At = 8.4f, For = 2.0f, Row = 0, From = 100f, To = 60f }
            };
            using (var output = Console.OpenStandardOutput())
            using (var frame = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(frame))
            {
                D.Quality(g);
                var bytes = new byte[w * h * 4];
                for (int f = first; f < first + count; f++)
                {
                    float t = f / (float)fps, monitor = 60, laptop = 60, all = 60;
                    var hand = knob(1, 60);
                    bool down = false;
                    for (int i = 0; i < steps.Length; i++)
                    {
                        var s = steps[i];
                        float k = Ease((t - s.At) / s.For), v = s.From + (s.To - s.From) * k;
                        if (t < s.At) { hand = Between(hand, knob(s.Row, s.From), Ease((t - s.At + 0.7f) / 0.6f)); break; }
                        if (s.Row == 1) monitor = v; else if (s.Row == 2) laptop = v; else monitor = laptop = v;
                        all = s.Row == 0 ? v : (monitor + laptop) / 2;
                        hand = knob(s.Row, v);
                        down = t < s.At + s.For;
                    }
                    hand = Between(hand, knob(1, 60), Ease((t - 10.9f) / 0.8f));

                    D.Grad(g, new RectangleF(0, 0, w, h), 90, D.C(0x1A1D38), D.C(0x0E1022));
                    Device(g, new RectangleF(64, 84, 580, 338), monitor / 100, false);
                    Device(g, new RectangleF(160, 512, 388, 226), laptop / 100, true);
                    using (var panel = Painter.Render(design, Sample(all, laptop, monitor), scale, -1, false, "")) g.DrawImageUnscaled(panel, (int)left, (int)top);
                    Pointer(g, hand, down);

                    var data = frame.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                    Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                    frame.UnlockBits(data);
                    output.Write(bytes, 0, bytes.Length);
                }
            }
        }

        static PointF Between(PointF a, PointF b, float k) => new PointF(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k);

        static void Device(Graphics g, RectangleF r, float v, bool laptop)
        {
            D.Halo(g, r.X + r.Width / 2, r.Y + r.Height / 2, r.Width * 0.72f, D.A(D.Ramp(v, 0x6A5BD0, 0xFFB987, 0xBFE4FF), v * 0.3f));
            if (laptop) D.Fill(g, new RectangleF(r.X - 46, r.Bottom + 8, r.Width + 92, 15), 7, D.C(0x3B3F5E));
            else
            {
                D.Fill(g, new RectangleF(r.X + r.Width / 2 - 30, r.Bottom, 60, 44), 0, D.C(0x2A2E4A));
                D.Fill(g, new RectangleF(r.X + r.Width / 2 - 86, r.Bottom + 40, 172, 9), 4, D.C(0x3B3F5E));
            }
            D.Fill(g, RectangleF.Inflate(r, 11, 11), 15, D.C(0x05060D));
            D.Stroke(g, RectangleF.Inflate(r, 11, 11), 15, D.C(0x3B3F5E), 1.5f);
            D.Card(g, r, 5, q =>
            {
                Horizon.Scene(q, r, 0.9f, r.X + r.Width * 0.7f);
                using (var b = new SolidBrush(Color.FromArgb((int)((1 - v) * 205), 0, 0, 8))) q.FillRectangle(b, r);
            });
        }

        static void Pointer(Graphics g, PointF p, bool down)
        {
            if (down) D.Disc(g, p.X, p.Y, 24, Color.FromArgb(70, 255, 255, 255));
            var shape = new[] { new PointF(0, 0), new PointF(0, 25), new PointF(6, 19.5f), new PointF(10, 29), new PointF(14.5f, 27), new PointF(10.5f, 18), new PointF(18.5f, 17.5f) }.Select(a => new PointF(a.X + p.X, a.Y + p.Y)).ToArray();
            using (var b = new SolidBrush(Color.White)) g.FillPolygon(b, shape);
            using (var pen = new Pen(D.C(0x10122A), 1.8f) { LineJoin = LineJoin.Round }) g.DrawPolygon(pen, shape);
        }

        static int AutoTest()
        {
            int bad = 0;
            Action<string, double, double> check = (what, got, want) =>
            {
                bool ok = Math.Abs(got - want) < 0.011;
                if (!ok) Interlocked.Increment(ref bad);
                Console.WriteLine((ok ? "PASS " : "FAIL ") + what + " got " + got.ToString("0.##") + " want " + want.ToString("0.##"));
            };
            Action<string, bool> yes = (what, got) => check(what, got ? 1 : 0, 1);
            Hide();
            FullScreen.State = () => 5;
            TestShortcuts(yes);
            TestLevelBar(yes);
            TestMissing(yes);
            TestNames(yes);
            TestHidden(yes);
            TestLimits(yes);
            TestBrightnessKeys(yes);
            TestPanelWatch(yes);
            TestWake(yes);
            TestAutoAfterWake(yes);
            TestFirstAuto(yes);
            TestAutoInGame(yes);
            TestCrashes(yes);
            TestReport(yes);
            TestKeyboard(yes);
            TestPanelKeys(yes);
            TestSilent(yes);
            TestContrast(yes);
            TestStill(yes);
            TestTyping(yes);
            TestDifference(yes);
            TestCommands(yes);
            TestSun(yes);
            TestLayout(yes);
            Directory.Delete(Settings.Folder, true);
            const int day = 420, night = 1140;
            check("noon", Auto.Daylight(720, day, night), 1);
            check("3 am", Auto.Daylight(180, day, night), 0);
            check("half way up", Auto.Daylight(450, day, night), 0.5);
            check("half way down", Auto.Daylight(1170, day, night), 0.5);
            check("just before day", Auto.Daylight(419.9, day, night), 0);
            check("night shift noon", Auto.Daylight(720, 1200, 480), 0);
            check("night shift 11 pm", Auto.Daylight(1380, 1200, 480), 1);
            check("over midnight fade", Auto.Daylight(15, 600, 1425), 0.5);
            check("same times means always day", Auto.Daylight(1000, 420, 420), 1);
            foreach (float light in new[] { 0f, 0.3f, 0.5f, 0.8f, 1f })
            {
                int d = 80, n = 40;
                int want = Auto.Blend(d, n, light) + 5;
                Auto.Teach(ref d, ref n, want, light);
                check("learns at daylight " + light, Auto.Blend(d, n, light), want);
            }
            var queue = new WriteQueue();
            int first = 0, second = 0;
            for (int i = 0; i < 100; i++)
            {
                queue.Put("a", i);
                queue.Put("b", i);
                queue.Take(out string id, out int value);
                if (id == "a") first++; else second++;
            }
            check("both screens get writes during a drag", first, second);
            queue.Put("a", 77);
            queue.Take(out string x, out int newest);
            check("only the newest value is sent", x == "a" ? newest : 77, 77);
            var groups = new Action<Action<string, double, double>>[] { AddsUpWheelSteps, MakesPersianShortcut, StopsTheOldCopy, WaitsForLockedFile, RemovesEverything, KeepsLastValue, ReachesEveryScreen, KeepsSkippedScreen, KeepsLaptop, KeepsTrying, SurvivesBrokenScan, GivesUpOnRefusals, DropsDeadScreen, KeepsWriteOnlyScreen, KeepsLimits, PutsLevelsBack, LeavesLevelsAlone, KeepsLevelWithCharger, LeavesHiddenScreensAlone };
            Task.WaitAll(groups.Select(g => Task.Factory.StartNew(() => g(check), TaskCreationOptions.LongRunning)).ToArray());
            return bad;
        }

        static void AddsUpWheelSteps(Action<string, double, double> check)
        {
            int total = 0;
            Func<int, int, int> scroll = (delta, times) => Enumerable.Range(0, times).Sum(_ => Flyout.Notches(ref total, delta));
            check("seven small steps up do nothing yet", scroll(15, 7), 0);
            check("the eighth small step up is one notch", scroll(15, 1), 1);
            check("seven small steps down do nothing yet", scroll(-15, 7), 0);
            check("the eighth small step down is one notch", scroll(-15, 1), -1);
            check("one mouse wheel click is one notch", scroll(120, 1), 1);
            check("a fast wheel sends several notches at once", scroll(-360, 1), -3);
            scroll(100, 1);
            check("turning around starts over", scroll(-120, 1), -1);
        }

        static void MakesPersianShortcut(Action<string, double, double> check)
        {
            WithPersianFolder(folder =>
            {
                string target = Path.Combine(folder, "app.exe"), link = Path.Combine(folder, "app.lnk");
                File.WriteAllText(target, "");
                check("shortcut in a persian folder is made", Shortcut.Create(link, target, folder) ? 1 : 0, 1);
                check("shortcut points at the persian folder", File.Exists(link) && Holds(File.ReadAllBytes(link), Path.GetFileName(folder)) ? 1 : 0, 1);
                check("a missing start menu folder does not stop the install", Shortcut.Create(Path.Combine(folder, "gone", "app.lnk"), target, folder) ? 1 : 0, 0);
                using (File.Open(link, FileMode.Open, FileAccess.Read, FileShare.None))
                    check("a locked shortcut does not stop the install", Shortcut.Create(link, target, folder) ? 1 : 0, 0);
            });
        }

        static int Helper(bool stubborn)
        {
            if (stubborn)
            {
                var nobody = new RawSecurityDescriptor("D:");
                var bytes = new byte[nobody.BinaryLength];
                nobody.GetBinaryForm(bytes, 0);
                const int accessList = 4;
                if (!SetKernelObjectSecurity(new IntPtr(-1), accessList, bytes)) return 1;
            }
            Console.WriteLine("ready");
            Console.In.ReadToEnd();
            return 0;
        }

        [DllImport("advapi32.dll")] static extern bool SetKernelObjectSecurity(IntPtr handle, int kind, byte[] descriptor);

        static void StopsTheOldCopy(Action<string, double, double> check)
        {
            WithPersianFolder(folder =>
            {
                string name = "light-check-" + Guid.NewGuid().ToString("N"), quit = @"Local\" + name;
                string exe = Path.Combine(folder, name + ".exe");
                File.Copy(Process.GetCurrentProcess().MainModule.FileName, exe);
                var locked = new EventWaitHandleSecurity();
                locked.AddAccessRule(new EventWaitHandleAccessRule(WindowsIdentity.GetCurrent().User, EventWaitHandleRights.FullControl, AccessControlType.Deny));
                using (new EventWaitHandle(false, EventResetMode.AutoReset, quit, out _, locked))
                    foreach (var kind in new[] { "normal", "stubborn" })
                        using (var helper = Process.Start(new ProcessStartInfo(exe, "helper " + kind) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true }))
                        {
                            bool ready = helper.StandardOutput.ReadLine() == "ready", stopped = Running.Stop(name, quit);
                            check(kind + " old copy was running", ready ? 1 : 0, 1);
                            check(kind + " old copy reported as stopped", stopped ? 1 : 0, kind == "normal" ? 1 : 0);
                            helper.StandardInput.Close();
                            helper.WaitForExit(5000);
                        }
                check("nothing to stop is fine", Running.Stop(name, quit) ? 1 : 0, 1);
            });
        }

        static void WaitsForLockedFile(Action<string, double, double> check)
        {
            WithPersianFolder(folder =>
            {
                string path = Path.Combine(folder, "app.exe");
                File.WriteAllText(path, "old");
                var held = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using (new Timer(_ => held.Dispose(), null, 300, Timeout.Infinite))
                    Files.Write(path, new MemoryStream(new byte[] { 1, 2, 3, 4 }));
                check("install waits for a locked file", new FileInfo(path).Length, 4);
            });
        }

        static void RemovesEverything(Action<string, double, double> check)
        {
            WithPersianFolder(folder =>
            {
                string app = Path.Combine(folder, "app"), exe = Path.Combine(app, "app.exe"), settings = Path.Combine(folder, "settings.ini");
                Directory.CreateDirectory(app);
                File.WriteAllText(exe, "");
                File.WriteAllText(settings, "");
                using (File.Open(settings, FileMode.Open, FileAccess.Read, FileShare.None)) Files.Delete(settings);
                check("a locked file does not stop the uninstall", File.Exists(settings) ? 1 : 0, 1);
                Files.Delete(settings);
                Files.Delete(Path.Combine(folder, "gone", "settings.ini"));
                Files.Delete(folder);
                check("a folder with files in it is kept", Directory.Exists(app) ? 1 : 0, 1);
                check("a free file is removed", File.Exists(settings) ? 1 : 0, 0);
                var held = File.Open(exe, FileMode.Open, FileAccess.Read, FileShare.Read);
                using (new Timer(_ => held.Dispose(), null, 2500, Timeout.Infinite))
                {
                    Files.DeleteLater(exe);
                    var watch = Stopwatch.StartNew();
                    while (Directory.Exists(app) && watch.ElapsedMilliseconds < 10000) Thread.Sleep(20);
                }
                check("the app folder goes away once its file is free", Directory.Exists(app) ? 1 : 0, 0);
            });
        }

        static void WithPersianFolder(Action<string> use)
        {
            string folder = Path.Combine(Path.GetTempPath(), "\u0631\u0648\u0634\u0646\u0627\u06cc\u06cc " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try { use(folder); }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        static bool Holds(byte[] data, string text)
        {
            var find = Encoding.Unicode.GetBytes(text);
            return Enumerable.Range(0, data.Length - find.Length + 1).Any(i => !find.Where((b, k) => data[i + k] != b).Any());
        }

        static void KeepsLastValue(Action<string, double, double> check)
        {
            using (var bench = new Bench("A"))
            {
                bench.Start();
                bench.Hardware.Silent.Add("A");
                bench.Scan();
                check("failed read keeps the last value", bench.Value("A"), 70);
                bench.Engine.Set("A", 40);
                check("write after a failed read is right", bench.Wait(() => bench.Hardware.Level["A"] == 40) ? 40 : -1, 40);
                check("zero is never written", bench.Hardware.Writes.Count(w => w.Value == 0), 0);
            }
            using (var bench = new Bench("A"))
            {
                bench.Hardware.Silent.Add("A");
                bench.Start();
                bench.Engine.Set("A", 40);
                Thread.Sleep(50);
                check("a screen that never answered gets no writes", bench.Hardware.Writes.Count, 0);
            }
        }

        static void ReachesEveryScreen(Action<string, double, double> check)
        {
            using (var bench = new Bench("A", "B"))
            {
                bench.Start();
                bench.Hardware.WriteMs = 10;
                for (int i = 1; i <= 100; i++)
                {
                    bench.Engine.Set("A", i % 100);
                    bench.Engine.Set("B", i % 100);
                    Thread.Sleep(2);
                }
                var writes = bench.Hardware.Writes;
                int a = writes.Count(w => w.Key == "A"), b = writes.Count(w => w.Key == "B");
                check("dragging all moves both screens together", a > 3 && Math.Min(a, b) * 2 > Math.Max(a, b) ? 1 : 0, 1);
                bench.Engine.Set("A", 33);
                bench.Engine.Set("B", 33);
                check("both screens end on the last value", bench.Wait(() => bench.Hardware.Level["A"] == 33 && bench.Hardware.Level["B"] == 33) ? 33 : -1, 33);
            }
        }

        static void KeepsSkippedScreen(Action<string, double, double> check)
        {
            using (var bench = new Bench("A", "B"))
            {
                bench.Start();
                bench.Hardware.Shut.Add("A");
                bench.Scan();
                check("a skipped screen keeps its slider", bench.Value("A"), 70);
                bench.Hardware.Shut.Clear();
                int scans = bench.Hardware.Scans;
                check("a skipped screen is searched for again", bench.Wait(() => bench.Hardware.Scans > scans) ? 1 : 0, 1);
            }
            using (var bench = new Bench("A"))
            {
                bench.Start();
                bench.Hardware.Unplugged.Add("A");
                bench.Scan();
                check("an unplugged screen goes away", bench.Value("A"), -1);
                int empty = bench.Hardware.Scans;
                check("finding no screens at all is tried again", bench.Wait(() => bench.Hardware.Scans > empty) ? 1 : 0, 1);
                bench.Hardware.Unplugged.Clear();
                bench.Hardware.Silent.Add("A");
                bench.Scan();
                check("a screen that comes back silent keeps its slider", bench.Value("A"), 70);
            }
        }

        static void KeepsLaptop(Action<string, double, double> check)
        {
            using (var bench = new Bench("A", "LAPTOP"))
            {
                bench.Hardware.Panel["LAPTOP"] = 55;
                bench.Start();
                bench.Hardware.Panel.Clear();
                bench.Scan();
                check("laptop slider stays when windows does not answer", bench.Value("LAPTOP"), 55);
                check("laptop is still a laptop", bench.Engine.Snapshot().Count(d => d.Internal && d.Name == "Laptop"), 1);
                bench.Hardware.Panel["LAPTOP"] = 20;
                check("laptop is read again", bench.Wait(() => bench.Value("LAPTOP") == 20) ? 20 : -1, 20);
            }
        }

        static void KeepsTrying(Action<string, double, double> check)
        {
            using (var bench = new Bench("A"))
            {
                bench.Hardware.Shut.Add("A");
                bench.Engine.Retries = new[] { 50, 50, 1500 };
                bench.Start();
                for (int i = 0; i < 6; i++) bench.Scan();
                bench.Hardware.Shut.Clear();
                check("opening the panel does not use up the retries", bench.Wait(() => bench.Value("A") == 70) ? 70 : -1, 70);
            }
            using (var bench = new Bench("A"))
            {
                bench.Hardware.Shut.Add("A");
                bench.Engine.Retries = new[] { 20 };
                bench.Start();
                Thread.Sleep(150);
                bench.Hardware.Shut.Clear();
                Thread.Sleep(100);
                check("retries stop in the end", bench.Value("A"), -1);
                bench.Hardware.Shut.Add("A");
                int scans = bench.Hardware.Scans;
                bench.Engine.Search(20);
                bench.Wait(() => bench.Hardware.Scans > scans);
                bench.Hardware.Shut.Clear();
                check("a display change starts the retries again", bench.Wait(() => bench.Value("A") == 70) ? 70 : -1, 70);
            }
            using (var bench = new Bench("A"))
            {
                bench.Start();
                int scans = bench.Hardware.Scans;
                bench.Engine.Search(300);
                bench.Scan();
                check("opening the panel keeps a planned search", bench.Wait(() => bench.Hardware.Scans >= scans + 2, 1000) ? 1 : 0, 1);
            }
            using (var bench = new Bench("A"))
            {
                bench.Start();
                bench.Engine.Quiet = 300;
                int scans = bench.Hardware.Scans;
                bench.Engine.Woke();
                bench.Engine.Search(20);
                bench.Engine.Refresh();
                Thread.Sleep(150);
                check("nothing is asked right after sleep", bench.Hardware.Scans, scans);
                check("screens are read once they had time to wake", bench.Wait(() => bench.Hardware.Scans > scans) ? 1 : 0, 1);
            }
        }

        static void SurvivesBrokenScan(Action<string, double, double> check)
        {
            using (var bench = new Bench("A", "B"))
            {
                bench.Engine.Retries = new int[0];
                bench.Start();
                bench.Hardware.Broken.Add("A");
                bench.Scan();
                bench.Engine.Set("B", 25);
                check("sliders still work after a broken search", bench.Wait(() => bench.Hardware.Level["B"] == 25) ? 25 : -1, 25);
                bench.Hardware.Broken.Clear();
                bench.Scan();
                check("a broken search leaves nothing open", bench.Hardware.Live, 2);
            }
        }

        static void DropsDeadScreen(Action<string, double, double> check)
        {
            using (var bench = new Bench("A", "B"))
            {
                var hardware = bench.Hardware;
                Func<int> scans = () => hardware.Scans;
                hardware.Silent.Add("B");
                bench.Start();
                Thread.Sleep(1500);
                int quiet = scans();
                Thread.Sleep(300);
                check("the other screen has used up its retries", scans() - quiet, 0);

                hardware.Refusing.Add("A");
                bench.Engine.Set("A", 30);
                bench.Wait(() => bench.Value("A") == 70);
                hardware.Silent.Add("A");
                bench.Engine.Retries = new[] { 300, 300, 300 };
                bench.Scan();
                check("a dead screen keeps its slider while retries run", bench.Value("A"), 70);
                check("a dead screen loses its slider after the retries", bench.Wait(() => bench.Value("A") == -1, 5000) ? 1 : 0, 1);
                quiet = scans();
                Thread.Sleep(700);
                check("a dead screen is not searched for without end", scans() - quiet, 0);
                check("a dead screen is still listed as not answering", bench.Engine.Snapshot().Count(d => d.Id == "A" && !d.Ok), 1);

                bench.Engine.Search();
                bench.Wait(() => scans() > quiet);
                Thread.Sleep(400);
                check("searching alone does not bring it back", bench.Value("A"), -1);
                hardware.Silent.Remove("A");
                check("a good read brings it back", bench.Wait(() => bench.Value("A") == 70) ? 70 : -1, 70);

                hardware.Silent.Add("A");
                bench.Scan();
                check("a screen that came back gets all its retries again", bench.Value("A"), 70);
                bench.Engine.Set("A", 30);
                check("it can go away again", bench.Wait(() => bench.Value("A") == -1, 5000) ? 1 : 0, 1);
                hardware.Refusing.Remove("A");
                bench.Engine.Search();
                check("a good write brings it back", bench.Wait(() => bench.Value("A") == 70) ? 70 : -1, 70);
            }
        }

        static void KeepsWriteOnlyScreen(Action<string, double, double> check)
        {
            using (var bench = new Bench("A"))
            {
                var hardware = bench.Hardware;
                bench.Start();
                hardware.Silent.Add("A");
                bench.Scan();
                Thread.Sleep(1500);
                bench.Scan();
                check("failed reads alone never remove a slider", bench.Value("A"), 70);
                bench.Engine.Set("A", 45);
                bench.Wait(() => hardware.Level["A"] == 45);
                bench.Scan();
                check("a screen that only takes writes keeps its slider", bench.Value("A"), 45);

                hardware.Refusing.Add("A");
                bench.Engine.Retries = new[] { 800, 800, 800 };
                bench.Engine.Search();
                bench.Engine.Set("A", 90);
                bench.Wait(() => hardware.Refused > 1);
                Thread.Sleep(1000);
                check("a refused level is not remembered", bench.Value("A"), 45);
            }
        }

        static void KeepsLimits(Action<string, double, double> check)
        {
            foreach (uint max in new uint[] { 100, 255, 50, 1000 })
            {
                int same = 0, steady = 0, ends = 0, open = 0;
                for (int v = 0; v <= 100; v++)
                {
                    if (Limits.None.ToRaw(v, max) == (uint)Math.Round(v * max / 100.0)) same++;
                    var narrow = new Limits(20, 45);
                    if (narrow.ToSlider(narrow.ToRaw(v, max), max, v) == v) steady++;
                    double percent = narrow.ToRaw(v, max) * 100.0 / max;
                    if (percent >= 19 && percent <= 46) ends++;
                    uint raw = (uint)Math.Round(v * max / 100.0);
                    if (Limits.None.ToSlider(raw, max, null) == (int)Math.Round(raw * 100.0 / max)) open++;
                }
                check("no limits writes the same levels as before, max " + max, same, 101);
                check("no limits reads the same levels as before, max " + max, open, 101);
                check("a narrow range never makes the slider jump, max " + max, steady, 101);
                check("limits are never passed, max " + max, ends, 101);
            }
            using (var bench = new Bench("A", "LAPTOP"))
            {
                var hardware = bench.Hardware;
                hardware.Max["A"] = 255;
                hardware.Level["A"] = 255;
                hardware.Panel["LAPTOP"] = 50;
                bench.Engine.Limit("A", new Limits(20, 60), false);
                bench.Start();
                check("a level above the highest shows as 100", bench.Value("A"), 100);
                check("loading limits changes no screen", hardware.Writes.Count, 0);
                bench.Engine.Set("A", 0);
                check("0 is the lowest level", bench.Wait(() => hardware.Level["A"] == 51) ? 51 : hardware.Level["A"], 51);
                bench.Engine.Set("A", 100);
                check("100 is the highest level", bench.Wait(() => hardware.Level["A"] == 153) ? 153 : hardware.Level["A"], 153);
                bench.Engine.Limit("A", new Limits(20, 80), true);
                check("a new limit moves the screen at once", bench.Wait(() => hardware.Level["A"] == 204) ? 204 : hardware.Level["A"], 204);
                check("a new limit keeps the slider", bench.Value("A"), 100);
                Thread.Sleep(450);
                bench.Scan();
                check("reading it back keeps the slider", bench.Value("A"), 100);
                bench.Engine.Limit("LAPTOP", new Limits(40, 80), true);
                check("the laptop screen has limits too", bench.Wait(() => hardware.Panel["LAPTOP"] == 60) ? 60 : hardware.Panel["LAPTOP"], 60);
                Thread.Sleep(450);
                bench.Scan();
                check("the laptop slider stays too", bench.Value("LAPTOP"), 50);
                hardware.Level["A"] = 102;
                bench.Scan();
                check("a level set on the monitor itself is converted", bench.Value("A"), 33);

                int writes = hardware.Writes.Count;
                bench.Engine.Limit("A", new Limits(0, 80), false);
                Thread.Sleep(50);
                check("a hidden screen does not move with its limit", hardware.Writes.Count, writes);
                check("a hidden screen still gets the right slider", bench.Value("A"), 50);
                hardware.Silent.Add("A");
                Thread.Sleep(450);
                bench.Scan();
                check("a screen that stops answering keeps its slider with limits", bench.Value("A"), 50);
            }
        }

        static void PutsLevelsBack(Action<string, double, double> check)
        {
            var hidden = new HashSet<string>();
            using (var bench = new Bench("A", "B"))
            {
                var hardware = bench.Hardware;
                Func<string, int> writes = id => hardware.Writes.Count(w => w.Key == id);
                hardware.Max["A"] = 255;
                hardware.Level["A"] = 100;
                bench.Engine.PutBack(true, hidden);
                bench.Start();
                check("starting the app puts nothing back", hardware.Writes.Count, 0);

                hardware.Level["A"] = 120;
                bench.Scan();
                check("a change with the monitor's own buttons is kept", hardware.Level["A"], 120);

                bench.Engine.Slept();
                hardware.Level["A"] = 255;
                bench.Engine.Woke();
                check("a forgotten level comes back after sleep", bench.Wait(() => hardware.Level["A"] == 120) ? 120 : hardware.Level["A"], 120);
                Thread.Sleep(300);
                check("only one write for one wake", writes("A"), 1);
                check("a screen that kept its level gets no write", writes("B"), 0);
                check("the slider shows the level that came back", bench.Value("A"), 47);

                hardware.Level["A"] = 200;
                bench.Scan();
                Thread.Sleep(50);
                check("a later change is not undone", hardware.Level["A"], 200);
                hardware.Level["B"] = 35;
                bench.Scan();
                Thread.Sleep(50);
                check("a later change on a screen that kept its level is not undone", hardware.Level["B"], 35);

                bench.Engine.Slept();
                hardware.Level["A"] = 255;
                bench.Scan();
                check("nothing is written while the screens are off", hardware.Level["A"], 255);
                int before = writes("A"), dark = hardware.Scans;
                Thread.Sleep(300);
                check("no retries run while the screens are off", hardware.Scans, dark);
                bench.Engine.Woke();
                check("the level still comes back after that", bench.Wait(() => hardware.Level["A"] == 200) ? 200 : hardware.Level["A"], 200);
                Thread.Sleep(300);
                check("the same wake does not write twice", writes("A") - before, 1);
                hardware.Level["A"] = 90;
                bench.Scan();

                bench.Engine.Slept();
                bench.Scan();
                hardware.Level["A"] = 255;
                bench.Engine.Woke();
                check("a search while falling asleep does not lose it", bench.Wait(() => hardware.Level["A"] == 90) ? 90 : hardware.Level["A"], 90);

                bench.Scan();
                hardware.Unplugged.Add("A");
                bench.Scan();
                hardware.Level["A"] = 255;
                hardware.Unplugged.Remove("A");
                bench.Scan();
                check("a screen that was plugged in again gets its level", hardware.Level["A"], 90);

                hardware.Silent.Add("A");
                bench.Engine.Woke();
                Thread.Sleep(250);
                hardware.Level["A"] = 255;
                hardware.Silent.Remove("A");
                check("a slow screen gets its level when it answers", bench.Wait(() => hardware.Level["A"] == 90) ? 90 : hardware.Level["A"], 90);

                bench.Engine.Set("A", 80);
                bench.Wait(() => hardware.Level["A"] == 204);
                bench.Engine.Woke();
                bench.Engine.Set("A", 10);
                Thread.Sleep(500);
                check("a change right after waking wins", hardware.Level["A"], 26);
            }
            using (var bench = new Bench("A"))
            {
                var hardware = bench.Hardware;
                bench.Engine.PutBack(true, hidden);
                bench.Start();
                hardware.RefuseNext = 1;
                hardware.Level["A"] = 100;
                int scans = hardware.Scans;
                bench.Engine.Woke();
                check("a level refused once is sent again", bench.Wait(() => hardware.Level["A"] == 70) ? 70 : hardware.Level["A"], 70);
                Thread.Sleep(300);
                check("that needs no other search", hardware.Scans - scans, 1);
                check("a level refused once is written once", hardware.Writes.Count, 1);

                hardware.RefuseNext = 5;
                hardware.Level["A"] = 100;
                bench.Engine.Woke();
                check("a level refused for a while comes back with a retry", bench.Wait(() => hardware.Level["A"] == 70) ? 70 : hardware.Level["A"], 70);
                bench.Wait(() => bench.Value("A") == 70);
                check("the slider shows it then", bench.Value("A"), 70);

                hardware.Refused = 0;
                hardware.Refusing.Add("A");
                hardware.Level["A"] = 100;
                bench.Engine.Woke();
                bench.Wait(() => hardware.Refused > 0);
                check("a level that is still refused shows what the screen has", bench.Wait(() => bench.Value("A") == 100) ? 100 : bench.Value("A"), 100);
                Thread.Sleep(2000);
                check("refusing until the retries are used up stops the sending", hardware.Refused, 8);
                scans = hardware.Scans;
                Thread.Sleep(500);
                check("it stops the searching too", hardware.Scans, scans);
                hardware.Refusing.Clear();
                bench.Scan();
                check("then the level of the screen is accepted", hardware.Level["A"], 100);
                hardware.Level["A"] = 20;
                bench.Engine.Woke();
                check("the accepted level is the one to keep", bench.Wait(() => hardware.Level["A"] == 100) ? 100 : hardware.Level["A"], 100);
            }
            foreach (int chosen in new[] { 30, 100, 70 })
                using (var bench = new Bench("A"))
                {
                    var hardware = bench.Hardware;
                    bench.Engine.PutBack(true, hidden);
                    bench.Start();
                    bench.Engine.Retries = new[] { 600, 600, 600 };
                    hardware.Refusing.Add("A");
                    hardware.Level["A"] = 100;
                    bench.Engine.Woke();
                    bench.Wait(() => bench.Value("A") == 100);
                    hardware.Refusing.Clear();
                    bench.Engine.Set("A", chosen);
                    bench.Wait(() => hardware.Level["A"] == chosen);
                    Thread.Sleep(1000);
                    check("a user change to " + chosen + " cancels the put-back", hardware.Level["A"], chosen);
                    check("and is written at most once, " + chosen, hardware.Writes.Count, chosen == 100 ? 0 : 1);
                }
        }

        static void LeavesLevelsAlone(Action<string, double, double> check)
        {
            foreach (string why in new[] { "off", "hidden" })
                using (var bench = new Bench("A"))
                {
                    bench.Engine.PutBack(why != "off", new HashSet<string>(why == "hidden" ? new[] { "A" } : new string[0]));
                    bench.Start();
                    bench.Hardware.Level["A"] = 100;
                    int scans = bench.Hardware.Scans;
                    bench.Engine.Woke();
                    bench.Wait(() => bench.Hardware.Scans > scans && (why == "hidden" || bench.Value("A") == 100));
                    check("nothing is put back when " + why, bench.Hardware.Writes.Count, 0);
                    bench.Engine.PutBack(true, new HashSet<string>());
                    bench.Scan();
                    check("switching it on later does not move a screen, " + why, bench.Hardware.Writes.Count, 0);
                }
            using (var bench = new Bench("LAPTOP"))
            {
                bench.Engine.PutBack(true, new HashSet<string>());
                bench.Hardware.Panel["LAPTOP"] = 50;
                bench.Start();
                bench.Hardware.Panel["LAPTOP"] = 90;
                bench.Engine.Woke();
                check("the laptop screen gets its level back after sleep", bench.Wait(() => bench.Hardware.Panel["LAPTOP"] == 50) ? 50 : bench.Hardware.Panel["LAPTOP"], 50);
                bench.Scan();
                check("the laptop slider shows it", bench.Value("LAPTOP"), 50);
                check("the laptop screen is written once", bench.Hardware.Writes.Count, 1);
                bench.Hardware.Panel["LAPTOP"] = 80;
                bench.Scan();
                check("a later laptop change is not undone", bench.Hardware.Panel["LAPTOP"], 80);

                bench.Engine.Slept();
                bench.Engine.Heard("LAPTOP", 15, false);
                bench.Hardware.Panel["LAPTOP"] = 15;
                bench.Engine.Woke();
                check("a level windows picks while waking is not kept", bench.Wait(() => bench.Hardware.Panel["LAPTOP"] == 80) ? 80 : bench.Hardware.Panel["LAPTOP"], 80);
                bench.Wait(() => bench.Value("LAPTOP") == 80);

                int writes = bench.Hardware.Writes.Count, scans = bench.Hardware.Scans;
                bench.Engine.Slept();
                bench.Hardware.Panel["LAPTOP"] = 15;
                bench.Engine.Woke();
                bench.Hardware.Panel["LAPTOP"] = 25;
                bench.Engine.Heard("LAPTOP", 25, true);
                bench.Wait(() => bench.Hardware.Scans > scans);
                bench.Scan();
                check("a laptop key press after waking wins", bench.Hardware.Panel["LAPTOP"], 25);
                check("and nothing is written then", bench.Hardware.Writes.Count, writes);
            }
            foreach (string why in new[] { "off", "hidden" })
                using (var bench = new Bench("LAPTOP"))
                {
                    bench.Engine.PutBack(why != "off", new HashSet<string>(why == "hidden" ? new[] { "LAPTOP" } : new string[0]));
                    bench.Hardware.Panel["LAPTOP"] = 50;
                    bench.Start();
                    bench.Hardware.Panel["LAPTOP"] = 90;
                    bench.Engine.Woke();
                    check("the laptop screen is left to windows when " + why, bench.Wait(() => bench.Value("LAPTOP") == 90) ? bench.Hardware.Writes.Count : -1, 0);
                }
            using (var bench = new Bench("A"))
            {
                var hardware = bench.Hardware;
                bench.Engine.PutBack(true, new HashSet<string>());
                bench.Start();
                hardware.Refusing.Add("A");
                bench.Engine.Set("A", 30);
                bench.Wait(() => bench.Value("A") == 70);
                hardware.Silent.Add("A");
                bench.Scan();
                bench.Wait(() => bench.Value("A") == -1, 5000);
                hardware.Refusing.Clear();
                hardware.Level["A"] = 100;
                bench.Engine.Woke();
                check("a dead screen comes back at the same level", bench.Wait(() => hardware.Level["A"] == 70) ? 70 : hardware.Level["A"], 70);
                hardware.Silent.Clear();
                bench.Scan();
                check("both ways of coming back make one write", hardware.Writes.Count, 1);
            }
        }

        static void KeepsLevelWithCharger(Action<string, double, double> check)
        {
            foreach (string order in new[] { "level first", "charger first" })
                using (var bench = new Bench("A", "LAPTOP"))
                {
                    var hardware = bench.Hardware;
                    Action<int, bool> change = (level, byUser) => { hardware.Panel["LAPTOP"] = level; bench.Engine.Heard("LAPTOP", level, byUser); };
                    Action<int> plug = level =>
                    {
                        if (order == "level first") { change(level - 5, true); change(level, true); bench.Engine.Charger(); }
                        else { bench.Engine.Charger(); change(level - 5, false); change(level, false); }
                    };
                    hardware.Panel["LAPTOP"] = 50;
                    bench.Engine.PutBack(true, new HashSet<string>());
                    bench.Start();
                    plug(90);
                    check("the laptop keeps its level with the charger, " + order, bench.Wait(() => hardware.Panel["LAPTOP"] == 50) ? 50 : hardware.Panel["LAPTOP"], 50);
                    bench.Wait(() => bench.Value("LAPTOP") == 50);
                    check("the slider keeps it too, " + order, bench.Value("LAPTOP"), 50);
                    change(90, false);
                    bench.Scan();
                    Thread.Sleep(300);
                    check("windows gets no second answer, " + order, hardware.Writes.Count, 1);
                    check("the monitor is left alone, " + order, hardware.Level["A"], 70);

                    plug(40);
                    change(65, true);
                    int scans = hardware.Scans;
                    bench.Wait(() => hardware.Scans > scans);
                    bench.Scan();
                    check("a change by the user after that wins, " + order, hardware.Panel["LAPTOP"], 65);

                    foreach (bool saverFirst in new[] { true, false })
                    {
                        scans = hardware.Scans;
                        if (saverFirst) bench.Engine.PowerSaver();
                        plug(30);
                        if (!saverFirst) bench.Engine.PowerSaver();
                        bench.Wait(() => hardware.Scans > scans, 1700);
                        bench.Scan();
                        check("the energy saver may be darker, " + order + (saverFirst ? ", saver first" : ""), hardware.Panel["LAPTOP"], 30);
                        Thread.Sleep(1600);
                    }
                    check("only one write in all, " + order, hardware.Writes.Count, 1);
                }
            using (var bench = new Bench("LAPTOP"))
            {
                bench.Hardware.Panel["LAPTOP"] = 50;
                bench.Engine.PutBack(false, new HashSet<string>());
                int told = 0;
                bench.Engine.Forgot += id => Interlocked.Increment(ref told);
                bench.Start();
                bench.Engine.Charger();
                bench.Hardware.Panel["LAPTOP"] = 90;
                check("auto brightness hears about the charger", bench.Wait(() => told == 1) ? 1 : told, 1);
                check("nothing is written with the switch off", bench.Hardware.Writes.Count, 0);
            }
            using (var bench = new Bench("A"))
            {
                bench.Start();
                int scans = bench.Hardware.Scans;
                bench.Engine.Charger();
                bench.Engine.PowerSaver();
                Thread.Sleep(1700);
                check("a pc without a laptop screen does nothing for the charger", bench.Hardware.Scans, scans);
            }
        }

        static void LeavesHiddenScreensAlone(Action<string, double, double> check)
        {
            var none = new HashSet<string>();
            var onlyA = new HashSet<string> { "A" };
            using (var bench = new Bench("A", "B"))
            {
                var hardware = bench.Hardware;
                bench.Engine.PutBack(true, onlyA);
                hardware.Silent.Add("A");
                bench.Start();
                int scans = hardware.Scans;
                Thread.Sleep(600);
                check("a hidden screen is not searched for again", hardware.Scans, scans);
                bench.Engine.Slept();
                bench.Engine.Woke();
                bench.Wait(() => hardware.Scans > scans);
                bench.Scan();
                check("a hidden screen is asked nothing", hardware.Asked("A"), 0);
                check("the other screen still works", bench.Value("B"), 70);
                check("a hidden screen stays in the list", bench.Engine.Snapshot().Count(d => d.Id == "A" && d.Skipped), 1);
                check("a hidden screen takes no level", bench.Engine.Set("A", 10) ? 1 : 0, 0);
                hardware.Silent.Clear();
                bench.Engine.PutBack(true, none);
                check("a screen shown again is read at once", bench.Wait(() => bench.Value("A") == 70) ? 70 : -1, 70);
                check("showing a screen writes nothing", hardware.Writes.Count, 0);

                bench.Engine.PutBack(true, onlyA);
                int asked = hardware.Asked("A");
                bench.Engine.Limit("A", new Limits(0, 80), false);
                bench.Engine.Slept();
                hardware.Level["A"] = 100;
                scans = hardware.Scans;
                bench.Engine.Woke();
                bench.Wait(() => hardware.Scans > scans);
                bench.Scan();
                check("hiding a screen stops the messages", hardware.Asked("A"), asked);
                bench.Engine.Limit("A", Limits.None, false);
                bench.Engine.PutBack(true, none);
                check("a level changed while hidden is kept", bench.Wait(() => bench.Value("A") == 100) ? hardware.Level["A"] : -1, 100);
                check("nothing old is put back on it", hardware.Writes.Count, 0);
            }
            using (var bench = new Bench("A", "B"))
            {
                var hardware = bench.Hardware;
                bench.Start();
                hardware.WriteMs = 200;
                bench.Engine.Set("B", 20);
                bench.Wait(() => hardware.Asked("B") > 2);
                bench.Engine.Set("A", 20);
                bench.Engine.PutBack(true, onlyA);
                bench.Wait(() => hardware.Level["B"] == 20);
                Thread.Sleep(400);
                check("a level still waiting is dropped when the screen is hidden", hardware.Level["A"], 70);
            }
            using (var bench = new Bench("A", "LAPTOP"))
            {
                bench.Hardware.Panel["LAPTOP"] = 50;
                bench.Engine.PutBack(true, new HashSet<string> { "LAPTOP" });
                bench.Start();
                bench.Engine.Panel(out string id, out int level);
                check("the keys of a hidden laptop screen are still followed", id == "LAPTOP" ? level : -1, 50);
                check("a hidden laptop screen takes no level", bench.Engine.Set("LAPTOP", 10) ? 1 : 0, 0);
                bench.Hardware.Panel.Clear();
                bench.Scan();
                int scans = bench.Hardware.Scans;
                Thread.Sleep(400);
                check("a hidden laptop screen is not searched for again", bench.Hardware.Scans, scans);
                check("a hidden laptop screen is asked nothing", bench.Hardware.Asked("LAPTOP"), 0);
            }
        }

        static void GivesUpOnRefusals(Action<string, double, double> check)
        {
            string saved = Settings.Folder;
            WithPersianFolder(folder =>
            {
                Settings.Use(folder);
                Settings.Auto = true;
                foreach (var id in new[] { "A", "B" }) Settings.SetLevels(id, 40, 40);
                using (var bench = new Bench("A", "B"))
                using (var auto = new Auto(bench.Engine))
                {
                    var hardware = bench.Hardware;
                    var todo = new ConcurrentQueue<Action>();
                    Func<Func<bool>, int, bool> pump = (ready, ms) => bench.Wait(() =>
                    {
                        while (todo.TryDequeue(out var next)) next();
                        return ready();
                    }, ms);
                    Func<int> refused = () => hardware.Refused;
                    Action rest = () =>
                    {
                        int seen = -1;
                        for (int i = 0; i < 4 && seen != refused(); i++) { seen = refused(); pump(() => false, 900); }
                    };
                    bench.Engine.Changed += () => todo.Enqueue(auto.Tick);
                    bench.Engine.WriteFailed += id => todo.Enqueue(() => auto.Missed(id));
                    hardware.Refusing.Add("A");
                    bench.Engine.Start();
                    pump(() => false, 3000);
                    int scans = hardware.Scans, tries = refused();
                    check("a refused auto change is tried more than once", tries > 2 ? 1 : 0, 1);
                    pump(() => false, 1500);
                    check("searching stops when a screen keeps refusing", hardware.Scans - scans, 0);
                    check("sending stops when a screen keeps refusing", refused() - tries, 0);
                    check("the refusing screen shows its real level", bench.Value("A"), 70);
                    check("the other screen got the auto level", hardware.Level["B"], 40);

                    foreach (var id in new[] { "A", "B" }) Settings.SetLevels(id, 55, 55);
                    auto.Tick();
                    check("the other screen still follows auto", pump(() => hardware.Level["B"] == 55, 3000) ? 55 : -1, 55);
                    check("a new auto level is not sent to the refusing screen", refused() - tries, 0);

                    bench.Engine.Search();
                    check("find screens again tries it again", pump(() => refused() > tries, 3000) ? 1 : 0, 1);
                    rest();
                    tries = refused();
                    bench.Engine.Woke();
                    check("waking up tries it again", pump(() => refused() > tries, 3000) ? 1 : 0, 1);
                    rest();
                    tries = refused();
                    bench.Engine.Set("A", 20);
                    check("a user change tries it again", pump(() => refused() > tries, 3000) ? 1 : 0, 1);
                    rest();

                    hardware.Refusing.Clear();
                    bench.Engine.Set("A", 25);
                    check("a user change gets through later", pump(() => hardware.Level["A"] == 25, 3000) ? 25 : -1, 25);
                    Settings.SetLevels("A", 60, 60);
                    auto.Tick();
                    check("auto works again after one good write", pump(() => hardware.Level["A"] == 60, 3000) ? 60 : -1, 60);
                }
            });
            Settings.Use(saved);
        }

        sealed class Bench : IDisposable
        {
            public readonly FakeHardware Hardware;
            public readonly Engine Engine;
            readonly AutoResetEvent done = new AutoResetEvent(false);

            public Bench(params string[] monitors)
            {
                Hardware = new FakeHardware(monitors);
                Engine = new Engine(Hardware) { Retries = new[] { 100, 100, 100 }, Quiet = 100 };
                Engine.Changed += () => done.Set();
            }

            public void Start() { Engine.Start(); done.WaitOne(3000); }
            public void Scan() { done.Reset(); Engine.Refresh(); done.WaitOne(3000); }
            public int Value(string id) => Engine.Snapshot().Find(d => d.Id == id && d.Ok)?.Value ?? -1;
            public void Dispose() => Engine.Dispose();

            public bool Wait(Func<bool> ready, int ms = 3000)
            {
                var watch = Stopwatch.StartNew();
                while (!ready()) { if (watch.ElapsedMilliseconds > ms) return false; Thread.Sleep(5); }
                return true;
            }
        }

        sealed class FakeHardware : Hardware
        {
            readonly string[] ids;
            readonly Dictionary<IntPtr, string> live = new Dictionary<IntPtr, string>();
            readonly List<KeyValuePair<string, int>> writes = new List<KeyValuePair<string, int>>();
            int next;
            public readonly ConcurrentDictionary<string, uint> Level = new ConcurrentDictionary<string, uint>();
            public readonly ConcurrentDictionary<string, int> Panel = new ConcurrentDictionary<string, int>();
            public readonly ConcurrentDictionary<string, uint> Max = new ConcurrentDictionary<string, uint>();
            public readonly HashSet<string> Silent = new HashSet<string>(), Shut = new HashSet<string>(), Unplugged = new HashSet<string>(), Broken = new HashSet<string>(), Refusing = new HashSet<string>();
            public volatile int Scans, WriteMs, Refused, RefuseNext;
            public Action<string, int> OnPanel;
            readonly ConcurrentDictionary<string, int> asked = new ConcurrentDictionary<string, int>();

            public FakeHardware(string[] ids)
            {
                this.ids = ids;
                foreach (var id in ids) Level[id] = 70;
            }

            public int Asked(string id) => asked.TryGetValue(id, out int n) ? n : 0;
            void Ask(string id) => asked.AddOrUpdate(id ?? "", 1, (_, n) => n + 1);
            public int Live { get { lock (live) return live.Count; } }
            public List<KeyValuePair<string, int>> Writes { get { lock (writes) return writes.ToList(); } }

            string Id(IntPtr handle) { lock (live) return live.TryGetValue(handle, out string id) ? id : null; }

            public override List<IntPtr> Monitors()
            {
                Scans++;
                return Enumerable.Range(0, ids.Length).Where(i => !Unplugged.Contains(ids[i])).Select(i => new IntPtr(i + 1)).ToList();
            }

            public override List<string> Keys(IntPtr monitor) => new List<string> { ids[(int)monitor - 1] };
            public override Dictionary<string, string> Names() => ids.ToDictionary(id => id, id => "Screen " + id);
            public override Dictionary<string, int> Panels() => Panel.ToDictionary(p => p.Key, p => p.Value);
            public override void Close(IntPtr handle) { lock (live) live.Remove(handle); }

            public override IntPtr[] Open(IntPtr monitor)
            {
                string id = ids[(int)monitor - 1];
                Ask(id);
                if (Shut.Contains(id)) return null;
                lock (live) live[new IntPtr(next)] = id;
                return new[] { new IntPtr(next++) };
            }

            public override bool Get(IntPtr handle, out uint current, out uint max)
            {
                string id = Id(handle);
                Ask(id);
                if (id != null && Broken.Contains(id)) throw new InvalidOperationException();
                bool ok = id != null && id != "LAPTOP" && !Silent.Contains(id);
                current = ok ? Level[id] : 0;
                max = !ok ? 0 : Max.TryGetValue(id, out uint top) ? top : 100;
                return ok;
            }

            public override bool Put(IntPtr handle, uint value)
            {
                string id = Id(handle);
                if (id == null) return false;
                Ask(id);
                if (Refusing.Contains(id) || RefuseNext > 0) { if (RefuseNext > 0) RefuseNext--; Refused++; return false; }
                Thread.Sleep(WriteMs);
                lock (writes) writes.Add(new KeyValuePair<string, int>(id, (int)value));
                Level[id] = value;
                return true;
            }

            public override bool PutPanel(string id, int value)
            {
                if (!Panel.ContainsKey(id)) return false;
                lock (writes) writes.Add(new KeyValuePair<string, int>(id, value));
                Panel[id] = value;
                OnPanel?.Invoke(id, value);
                return true;
            }
        }


        static void TestShortcuts(Action<string, bool> yes)
        {
            var fallback = Hotkeys.Suggested[0];
            var odd = new Hotkey(Hotkey.Ctrl | Hotkey.Alt | Hotkey.Shift, Keys.F23);
            var odder = new Hotkey(Hotkey.Ctrl | Hotkey.Alt | Hotkey.Shift, Keys.F22);
            yes("keys survive saving", Hotkey.Load(odd.Save(), fallback).Equals(odd));
            foreach (string bad in new[] { "", "x", "3", "0,33", "4,33", "3,17", "16,33", "-1,33", "3,9999", "3,33,1", "3,x" })
                yes("bad saved keys '" + bad + "' use the suggested ones", Hotkey.Load(bad, fallback).Equals(fallback));
            yes("suggested keys are allowed", Hotkeys.Suggested.Take(2).All(k => k.Good));
            yes("a key needs ctrl, alt or win", !new Hotkey(0, Keys.F5).Good && !new Hotkey(Hotkey.Shift, Keys.A).Good && new Hotkey(Hotkey.Win, Keys.F5).Good);
            yes("ctrl alone is not a shortcut", !new Hotkey(Hotkey.Ctrl, Keys.ControlKey).Good);
            yes("keys read well", fallback.ToString() == "Ctrl + Alt + Page Up" && new Hotkey(Hotkey.Ctrl | Hotkey.Shift | Hotkey.Win, Keys.D5).ToString() == "Ctrl + Shift + Win + 5");

            yes("shortcuts start off", !Settings.Shortcuts);
            Settings.SetShortcut(0, odd);
            Settings.SetShortcut(1, odder);
            Settings.Use(Settings.Folder);
            yes("chosen keys are in the file", Settings.Shortcut(0).Equals(odd) && Settings.Shortcut(1).Equals(odder));

            using (var ours = new Hotkeys())
            using (var theirs = new Hotkeys())
            {
                ours.Apply();
                yes("nothing is taken while off", Free(theirs, odd));
                Settings.Shortcuts = true;
                ours.Apply();
                yes("free keys give no message", ours.Trouble(0) == "" && ours.Trouble(1) == "");
                theirs.Apply();
                yes("keys another app owns are named", theirs.Trouble(0) == "Another app uses Ctrl + Alt + Shift + F23");
                yes("a taken choice is refused", !theirs.Offer(0, odd) && Settings.Shortcut(0).Equals(odd));
                yes("both ways cannot share keys", !ours.Offer(0, odder) && ours.Trouble(0) == "Already used for dimmer");
                yes("a bare key is refused", !ours.Offer(0, new Hotkey(0, Keys.A)) && ours.Trouble(0) == "Add Ctrl, Alt or Win");
                ours.Apply();

                int moved = 0;
                ours.Pressed += way => moved += way;
                const uint hotkey = 0x312;
                SendMessage(ours.Handle, hotkey, (IntPtr)1, IntPtr.Zero);
                yes("brighter moves up", moved == 1);
                SendMessage(ours.Handle, hotkey, (IntPtr)1, IntPtr.Zero);
                yes("a held key does not run away", moved == 1);
                Thread.Sleep(70);
                SendMessage(ours.Handle, hotkey, (IntPtr)1, IntPtr.Zero);
                yes("a held key repeats", moved == 2);
                SendMessage(ours.Handle, hotkey, (IntPtr)2, IntPtr.Zero);
                yes("dimmer moves down", moved == 1);

                ours.Pause(true);
                yes("keys are free while a box is open", Free(theirs, odd));
                ours.Pause(false);
                yes("keys are taken again after", !Free(theirs, odd));
                Settings.Shortcuts = false;
                ours.Apply();
                yes("turning off frees the keys", Free(theirs, odd));
                Settings.Shortcuts = true;
                ours.Apply();
            }
            using (var next = new Hotkeys()) yes("quitting frees the keys", Free(next, odd));
            Settings.Shortcuts = false;
            TestPanelShortcut(yes, odd);
        }

        static void TestPanelShortcut(Action<string, bool> yes, Hotkey brighter)
        {
            var chosen = new Hotkey(Hotkey.Ctrl | Hotkey.Alt | Hotkey.Shift, Keys.F20);
            Settings.Shortcuts = true;
            using (var engine = Fake(Screen("a", "DELL", true, 40)))
            using (var auto = new Auto(engine))
            using (var flyout = new Flyout(engine, auto))
            using (var ours = new Hotkeys())
            using (var theirs = new Hotkeys())
            {
                ours.Apply();
                yes("the sliders have no keys at first", !Settings.Shortcut(Hotkeys.Panel).Good && ours.Trouble(Hotkeys.Panel) == "");
                yes("the sliders cannot share keys", !ours.Offer(Hotkeys.Panel, brighter) && ours.Trouble(Hotkeys.Panel) == "Already used for brighter");
                yes("the sliders take free keys", ours.Offer(Hotkeys.Panel, chosen));
                Settings.Use(Settings.Folder);
                ours.Apply();
                yes("the keys of the sliders are in the file", Settings.Shortcut(Hotkeys.Panel).Equals(chosen) && ours.Trouble(Hotkeys.Panel) == "" && !Free(theirs, chosen));
                yes("brighter cannot use the keys of the sliders", !ours.Offer(0, chosen) && ours.Trouble(0) == "Already used for sliders");
                ours.Apply();

                int moved = 0;
                ours.Pressed += way => moved++;
                ours.Toggled += () => flyout.Toggle(System.Windows.Forms.Screen.PrimaryScreen.Bounds);
                flyout.Sync(true);
                Action press = () => { Thread.Sleep(70); SendMessage(ours.Handle, 0x312, (IntPtr)(Hotkeys.Panel + 1), IntPtr.Zero); };
                press();
                yes("the shortcut opens the sliders", flyout.Visible);
                yes("the first slider is marked when keys open the panel", (bool)typeof(Flyout).GetField("cues", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(flyout));
                press();
                yes("the shortcut closes the sliders", !flyout.Visible);
                press();
                yes("it opens again at once", flyout.Visible);
                flyout.Dismiss();
                yes("the shortcut changes no level", moved == 0 && engine.Snapshot()[0].Value == 40);

                ours.Clear(Hotkeys.Panel);
                ours.Apply();
                yes("the keys of the sliders can be removed", !Settings.Shortcut(Hotkeys.Panel).Good && ours.Trouble(Hotkeys.Panel) == "" && Free(theirs, chosen));
                Settings.Use(Settings.Folder);
                yes("removed keys stay away", !Settings.Shortcut(Hotkeys.Panel).Good);
            }
            Settings.Shortcuts = false;
        }

        static void TestMissing(Action<string, bool> yes)
        {
            var good = Screen("a", "DELL", true, 40);
            var bad = Screen("b", "LG", false);
            var panel = Screen("p", "BOE", false);
            Func<Dictionary<string, Link>> inside = () => new Dictionary<string, Link> { { "p", new Link { Inside = true } }, { "a", new Link { Inside = true } } };
            Func<Dictionary<string, Link>> never = () => throw new InvalidOperationException();
            yes("no question to Windows when all screens answer", Screens.Mark(new List<Display> { good }, never).Count == 1);
            var marked = Screens.Mark(new List<Display> { good, bad, panel }, inside);
            yes("a silent laptop screen is known as built in", panel.Internal && panel.Name == "Laptop" && !bad.Internal && !good.Internal && marked.Count == 3);
            yes("nothing missing means no notice", Screens.Missing(new List<Display>(), false) == null);
            yes("one missing screen is named", Screens.Missing(new List<Display> { bad }, false).Title == "LG");
            yes("a laptop screen has its own text", Screens.Missing(new List<Display> { panel }, false).Text != Screens.Missing(new List<Display> { bad }, false).Text);
            TestReasons(yes);
            yes("the first search shows no problem", Screens.Empty(false, new List<Display>(), false) == "Looking for screens");

            foreach (var d in Designs.All)
                for (int n = 1; n <= 5; n++)
                {
                    var strip = Painter.Strip(d, n);
                    RectangleF retry = Painter.Button(d, n, Painter.Retry, true), why = Painter.Button(d, n, Painter.Why, true);
                    var parts = Enumerable.Range(0, n).Select(i => d.Cell(i, n)).Concat(new[] { retry, why, Painter.Button(d, n, Painter.AutoSwitch, true), Painter.Button(d, n, Painter.Menu, true) }).ToList();
                    bool apart = true;
                    for (int i = 0; i < parts.Count; i++)
                        for (int j = i + 1; j < parts.Count; j++)
                        {
                            var shared = RectangleF.Intersect(parts[i], parts[j]);
                            if (shared.Width > 0.01f && shared.Height > 0.01f) apart = false;
                        }
                    float high = Painter.SizeOf(d, n, 1, true).Height - Painter.Margin * 2;
                    yes(d.Name + " with " + n + " screens keeps its parts apart", apart && strip.Contains(retry) && strip.Contains(why) && parts.All(p => p.Bottom <= high));
                    yes(d.Name + " with " + n + " screens has no retry when all answer", Painter.Button(d, n, Painter.Retry).IsEmpty && Painter.SizeOf(d, n, 1).Height == Painter.SizeOf(d, n, 1, true).Height - Design.Note);
                }

            using (var engine = Fake(bad, Screen("q", "BOE", false)))
            {
                int asked = 0;
                Screens.AskWindows = () => { asked++; return new Dictionary<string, Link> { { "q", new Link { Inside = true } } }; };
                Screens.Searched();
                for (int i = 0; i < 20; i++) Screens.InUse(engine);
                yes("Windows is asked for the built-in screen once per search", asked == 1 && Screens.List(engine).Last().Internal);
                Screens.Searched();
                Screens.List(engine);
                yes("a new search asks again", asked == 2);
                Screens.AskWindows = Screens.Links;
                Screens.Searched();
            }
            using (var engine = Fake())
            using (var auto = new Auto(engine))
            using (var flyout = new Flyout(engine, auto))
            {
                flyout.Sync();
                yes("no notice before the first search ends", flyout.Notice == null);
                Fake(engine, Screen("a", "DELL", true, 40), Screen("b", "LG", false));
                flyout.Sync(true);
                yes("the panel names the silent screen", flyout.Notice.Title == "LG" && flyout.Level == 40);
                Fake(engine, Screen("a", "DELL", true, 40), Screen("b", "LG", true, 60));
                flyout.Sync(true);
                yes("the notice goes when the screen answers", flyout.Notice == null && flyout.Level == 50);
            }
        }

        static void TestReasons(Action<string, bool> yes)
        {
            Func<Link, bool, bool, Why> why = (link, builtIn, answered) =>
            {
                var d = Screen("x", "LG", false, 0, builtIn);
                d.Answered = answered;
                Screens.Mark(new List<Display> { d }, () => new Dictionary<string, Link> { { "x", link } });
                return d.Why;
            };
            yes("a silent monitor has no sure reason", why(new Link { Technology = 10 }, false, false) == Why.Unknown);
            yes("a monitor that answered before stopped", why(new Link { Technology = 10 }, false, true) == Why.Stopped);
            yes("HDR is named", why(new Link { Technology = 10, Hdr = true }, false, true) == Why.Hdr);
            yes("a USB dock is named", why(new Link { Technology = 16, Hdr = true }, false, false) == Why.Usb);
            yes("a wireless screen is named", why(new Link { Technology = 15 }, false, false) == Why.Wireless);
            yes("a screen made by an app is named", why(new Link { Technology = 17 }, false, false) == Why.Virtual);
            yes("a missing driver is named", why(new Link { Technology = 10, BasicDriver = true }, false, false) == Why.BasicDriver);
            yes("a laptop screen without a driver is named", why(new Link { Inside = true, BasicDriver = true }, false, false) == Why.BasicDriver);
            yes("HDR is not blamed for a laptop screen", why(new Link { Inside = true, Hdr = true }, false, false) == Why.Laptop);
            var lost = Screen("y", "LG", false);
            Screens.Mark(new List<Display> { lost }, () => new Dictionary<string, Link>());
            yes("a screen Windows says nothing about is safe", lost.Why == Why.Unknown && !lost.Internal);
            Screens.Remote = () => true;
            yes("Remote Desktop is named", why(new Link(), false, false) == Why.Remote && Screens.Empty(true, new List<Display>(), false).Contains("Remote Desktop"));
            Screens.Remote = () => false;

            Func<Why, Display> silent = w => { var d = Screen("s" + w, "LG " + w, false); d.Why = w; return d; };
            yes("the notice names HDR", Screens.Missing(new List<Display> { silent(Why.Hdr) }, false).Text == "HDR is on. See why");
            yes("two reasons give a general notice", Screens.Missing(new List<Display> { silent(Why.Hdr), silent(Why.Usb) }, false).Text == "Do not answer. See why");
            using (var page = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(page))
                foreach (Why w in Enum.GetValues(typeof(Why)))
                {
                    var r = Reason.Of(w);
                    D.Quality(g);
                    Func<string, float, float> wide = (text, px) => g.MeasureString(text, D.F("Segoe UI", px), 9999, StringFormat.GenericTypographic).Width;
                    yes("the words for " + w + " fit", wide(r.Fix, 13) < 570 && wide(r.Short, 12) < 200);
                    foreach (var d in Designs.All)
                    {
                        Func<string, float, float> drawn = (text, px) => g.MeasureString(text, D.F(d.Face, px), 9999, StringFormat.GenericTypographic).Width;
                        float hint = drawn(r.Hint, 13), note = drawn(r.Short + ". See why", 12), room = Painter.Button(d, 1, Painter.Retry, true).X - Painter.Strip(d, 1).X - 20;
                        if (hint >= d.Measure(1).Width - Design.Pad * 2 || note >= room) Console.WriteLine(d.Name + " " + w + " hint " + hint + " note " + note + " room " + room);
                        yes("the panel has room for " + w + " in " + d.Name, hint < d.Measure(1).Width - Design.Pad * 2 && note < room);
                    }
                }
            foreach (var link in Screens.Links()) Console.WriteLine("this PC: built in " + link.Value.Inside + ", HDR " + link.Value.Hdr + ", basic driver " + link.Value.BasicDriver + ", connection " + link.Value.Technology);

            using (var engine = Fake(silent(Why.Hdr), Screen("ok", "DELL", true, 40)))
            using (var hotkeys = new Hotkeys())
            {
                Screens.AskWindows = () => new Dictionary<string, Link> { { "sHdr", new Link { Technology = 10, Hdr = true } } };
                Screens.Searched();
                using (var window = new SettingsWindow(engine, hotkeys, new Rectangle(0, 0, 4000, 4000), 1))
                {
                    window.Show();
                    Func<List<string>> words = () => All(window).OfType<Words>().Select(w => w.Text).ToList();
                    yes("settings give the one real reason", words().Contains(Reason.Of(Why.Hdr).Fix) && words().Contains("LG Hdr") && !words().Contains("DisplayLink dock"));
                    Settings.Hide("sHdr", true);
                    yes("a hidden screen needs no reason", words().Contains("DDC/CI is off") && words().Contains("DisplayLink dock"));
                    Settings.Hide("sHdr", false);
                    Screens.AskWindows = () => new Dictionary<string, Link>();
                    Screens.Searched();
                    window.ShowScreens();
                    yes("without a sure reason only what is still possible is listed", words().Contains(Reason.Of(Why.Unknown).Fix) && words().Contains("Cable or adapter") && !words().Contains("HDR is on") && !words().Contains("DisplayLink dock"));
                    window.Close();
                }
                Screens.AskWindows = Screens.Links;
                Screens.Searched();
            }
        }

        static void TestNames(Action<string, bool> yes)
        {
            yes("line breaks and tabs leave a name", Screens.Clean("  Left\r\nscreen\t \u2028 2 ") == "Left screen 2");
            yes("a long name is cut", Screens.Clean(new string('x', 5000)).Length == Screens.LongestName);
            string smile = "\U0001F600", cut = Screens.Clean(new string('x', Screens.LongestName - 1) + smile);
            yes("a cut never splits a symbol", cut == new string('x', Screens.LongestName - 1));

            const string id = "DISPLAY\\GSM5B09\\5&2F1A&0&UID43", strange = "A=B%3D\r\nlook=light\n%0A=";
            Settings.Rename(id, "Left = main \u00e9 " + smile);
            Settings.Rename(strange, "odd\r\ntheme=Hearts");
            Settings.SetLevels(id, 70, 30);
            Settings.Flush();
            string theme = Settings.Theme;
            Settings.Use(Settings.Folder);
            yes("a name with = and symbols survives saving", Settings.ScreenName(id) == "Left = main \u00e9 " + smile);
            yes("a strange id survives saving", Settings.ScreenName(strange) == "odd theme=Hearts");
            yes("a name cannot change other settings", Settings.Theme == theme && Settings.Look != "light");
            yes("levels are saved as before", File.ReadAllLines(Path.Combine(Settings.Folder, "settings.ini")).Contains("level " + id + "=70,30"));
            File.AppendAllText(Path.Combine(Settings.Folder, "settings.ini"), "name long=" + new string('y', 9000) + "\n");
            Settings.Use(Settings.Folder);
            yes("a long name in the file is cut", Settings.ScreenName("long").Length == Screens.LongestName);

            using (var engine = Fake(Screen(id, "LG", true, 40), Screen("b", "DELL", false)))
            using (var auto = new Auto(engine))
            using (var hotkeys = new Hotkeys())
            using (var flyout = new Flyout(engine, auto))
            using (var window = new SettingsWindow(engine, hotkeys, new Rectangle(0, 0, 4000, 4000), 1))
            {
                window.Show();
                window.Open(SettingsWindow.ScreensPage);
                Application.DoEvents();
                var boxes = All(window).OfType<TextBox>().ToList();
                yes("each screen has a name box a screen reader can name", boxes.Count == 2 && boxes[0].AccessibleName == "Name of LG" && boxes[0].Text == Settings.ScreenName(id));
                boxes[1].Text = "Right";
                boxes[1].Focus();
                boxes[0].Focus();
                flyout.Sync(true);
                yes("a typed name is saved on leaving the box", Settings.ScreenName("b") == "Right" && flyout.Notice.Title == "Right");
                boxes[1].Text = "DELL";
                boxes[1].Focus();
                boxes[0].Focus();
                yes("the old name typed back is not stored", Settings.ScreenName("b") == null);
                boxes[1].Focus();
                boxes[1].Text = "Unplugged";
                Fake(engine, Screen(id, "LG", true, 40), Screen("c", "NEW", true, 10), Screen("d", "NEWER", true, 10));
                window.ShowScreens();
                yes("unplugging a screen while typing its name is safe", All(window).OfType<TextBox>().Count() == 3 && Settings.ScreenName("b") == "Unplugged");
                All(window).OfType<TextBox>().Last().Text = "Closed";
                window.Close();
                yes("closing the window keeps a typed name", Settings.ScreenName("d") == "Closed");
                foreach (string other in new[] { "b", "d" }) Settings.Rename(other, "");
            }
            Settings.Rename(id, "");
            yes("a cleared name is gone", Settings.ScreenName(id) == null);
        }

        static void TestHidden(Action<string, bool> yes)
        {
            var screens = new[] { Screen("a", "DELL", true, 40), Screen("b", "LG", true, 60), Screen("tv", "TV", true, 20), Screen("old", "OLD", false) };
            using (var engine = Fake(screens))
            using (var auto = new Auto(engine))
            using (var hotkeys = new Hotkeys())
            using (var flyout = new Flyout(engine, auto))
            {
                Func<string, int> level = id => engine.Snapshot().First(d => d.Id == id).Value;
                Settings.Hide("tv", true);
                Settings.Hide("old", true);
                Settings.Use(Settings.Folder);
                yes("hidden screens are saved", Settings.Hidden("tv") && Settings.Hidden("old") && !Settings.Hidden("a"));
                yes("hidden screens are listed for the engine", Settings.HiddenScreens.SetEquals(new[] { "tv", "old" }));
                yes("putting levels back is on until switched off", Settings.PutBack);
                flyout.Sync(true);
                yes("a hidden screen is not named as missing", flyout.Notice == null && flyout.Level == 50);
                flyout.NudgeAll(5);
                yes("the wheel and shortcuts skip a hidden screen", level("a") == 45 && level("b") == 65 && level("tv") == 20);
                flyout.Apply(0, 70);
                yes("all skips a hidden screen", level("a") == 60 && level("b") == 80 && level("tv") == 20);

                foreach (string id in new[] { "a", "b", "tv" }) Settings.SetLevels(id, 90, 90);
                Settings.Auto = true;
                auto.Tick();
                yes("auto brightness skips a hidden screen", level("a") == 90 && level("b") == 90 && level("tv") == 20);
                Settings.Auto = false;
                auto.Tick();

                using (var window = new SettingsWindow(engine, hotkeys, new Rectangle(0, 0, 4000, 4000), 1))
                {
                    window.Show();
                    window.Open(SettingsWindow.ScreensPage);
                    var show = All(window).OfType<Switch>().First(x => x.AccessibleName == "Show TV");
                    yes("a hidden screen is off in settings", !show.Checked);
                    show.Checked = true;
                    window.Close();
                }
                flyout.Sync();
                flyout.NudgeAll(5);
                yes("a screen shown again moves", !Settings.Hidden("tv") && level("tv") == 25);

                foreach (string id in new[] { "a", "b", "tv" }) Settings.Hide(id, true);
                flyout.Sync();
                flyout.NudgeAll(5);
                yes("hiding every screen is safe", flyout.Level == null && level("a") == 95 && Screens.Empty(true, new List<Display>(), true) == "Your screens are hidden in settings");
                foreach (string id in new[] { "a", "b", "tv", "old" }) Settings.Hide(id, false);

                Fake(engine, Screen("a", "DELL", true, 40), new Display { Id = "tv", Name = "TV", Skipped = true });
                flyout.Sync();
                yes("a screen just shown again is not named as missing", flyout.Notice == null && flyout.Level == 40);
                using (var window = new SettingsWindow(engine, hotkeys, new Rectangle(0, 0, 4000, 4000), 1))
                {
                    window.Show();
                    window.Open(SettingsWindow.ScreensPage);
                    yes("settings say it is being looked for", All(window).OfType<Words>().Any(x => x.Text == "Looking for it" && !x.Alert));
                    window.Close();
                }
            }
        }

        static void TestLimits(Action<string, bool> yes)
        {
            string file = Path.Combine(Settings.Folder, "settings.ini");
            Func<string, bool> stored = id => File.ReadAllText(file).Contains("limits " + id);
            Settings.SetLimits("a", new Limits(20, 80));
            Settings.Use(Settings.Folder);
            yes("limits are saved", Settings.Limits("a").Low == 20 && Settings.Limits("a").High == 80 && Settings.LimitedScreens.Contains("a"));
            Settings.SetLimits("a", Limits.None);
            yes("no limits stores nothing", !stored("a") && !Settings.LimitedScreens.Any());
            foreach (string bad in new[] { "", "x", "20", "80,20", "50,50", "-5,80", "20,101", "a,b", "20,80,3", "99999999999,5" })
            {
                var read = Limits.Load(bad);
                yes("bad limits \"" + bad + "\" mean none", read.Low == 0 && read.High == 100);
            }

            using (var engine = Fake(Screen("a", "DELL", true, 40), Screen("b", "LG", false)))
            using (var hotkeys = new Hotkeys())
            using (var window = new SettingsWindow(engine, hotkeys, new Rectangle(0, 0, 4000, 4000), 1))
            {
                window.Show();
                window.Open(SettingsWindow.ScreensPage);
                Func<string, Stepper> box = name => All(window).OfType<Stepper>().First(x => x.AccessibleName == name);
                Action<Stepper, Keys> press = (at, key) => typeof(Stepper).GetMethod("OnKeyDown", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(at, new object[] { new KeyEventArgs(key) });
                var low = box("Lowest level of DELL");
                var high = box("Highest level of DELL");
                press(low, Keys.Right);
                press(high, Keys.Left);
                yes("limits change with the keyboard", Settings.Limits("a").Low == 5 && Settings.Limits("a").High == 95);
                yes("a screen reader hears the limit", low.AccessibilityObject.Value == "5%" && high.AccessibilityObject.Value == "95%");
                for (int i = 0; i < 30; i++) press(low, Keys.Right);
                yes("the lowest level stays below the highest", Settings.Limits("a").Low == 85 && Settings.Limits("a").High == 95);
                press(high, Keys.Left);
                yes("the highest level stays above the lowest", Settings.Limits("a").High == 95);
                for (int i = 0; i < 30; i++) { press(low, Keys.Left); press(high, Keys.Right); }
                yes("going back to 0 and 100 stores nothing", !stored("a"));
                press(box("Lowest level of LG"), Keys.Right);
                yes("a screen that does not answer can get limits", Settings.Limits("b").Low == 5);
                window.Close();
            }
            Settings.SetLimits("b", Limits.None);
        }

        static void TestBrightnessKeys(Action<string, bool> yes)
        {
            Func<int, int> same = v => v;
            Func<KeyFilter, long, int?> pass = (f, now) => f.Pass(now, same, out int by) ? by : (int?)null;
            Func<int, KeyFilter> at = level => { var f = new KeyFilter(); f.Settle(level); return f; };

            var filter = at(50);
            yes("a key press shows at once", filter.Heard(60, 10000));
            yes("a key press waits for a power message", pass(filter, 10100) == null && filter.Waiting);
            yes("then the others follow by the same amount", pass(filter, 10300) == 10 && !filter.Waiting);
            for (int i = 1; i <= 4; i++) filter.Heard(60 + i * 10, 11000 + i * 30);
            yes("holding the key adds up to one change", pass(filter, 11500) == 40);
            filter.Heard(90, 12000);
            filter.Heard(100, 12050);
            yes("down then up again adds up to nothing", pass(filter, 12500) == 0);

            filter = at(50);
            filter.Heard(80, 10000);
            filter.Power(10200);
            yes("a charger message after the change stops it", pass(filter, 10400) == null);
            yes("a change after a charger message still shows", filter.Heard(40, 11000));
            yes("a change after a charger message moves nothing", pass(filter, 11400) == null);
            filter.Heard(45, 10200 + KeyFilter.Calm);
            yes("keys work again after that from the new level", pass(filter, 14000) == 5);

            filter = at(50);
            filter.Display(false, 10000);
            yes("dimming before the screen turns off is not shown", !filter.Heard(15, 20000));
            yes("dimming moves nothing", pass(filter, 21000) == null);
            filter.Display(true, 30000);
            filter.Heard(50, 30100);
            yes("the end of dimming moves nothing", pass(filter, 31000) == null);
            filter.Heard(60, 40000);
            yes("keys work again after dimming", pass(filter, 41000) == 10);

            filter = at(50);
            filter.Wrote(80, 10000);
            yes("the level this app set is no key press", !filter.Heard(80, 10100) && pass(filter, 10500) == null);
            filter.Wrote(20, 12000);
            filter.Heard(60, 12050);
            filter.Heard(40, 12100);
            filter.Heard(22, 12150);
            yes("steps on the way to it are no key press", pass(filter, 12600) == null);
            filter.Heard(32, 14000);
            yes("a key press later counts from there", pass(filter, 14500) == 10);
            filter.Wrote(80, 20000);
            filter.Heard(90, 23000);
            yes("a key press counts from the level this app set without an echo", pass(filter, 23300) == 10);
            filter.Heard(95, 30000);
            filter.Wrote(40, 30100);
            filter.Heard(50, 32000);
            yes("a write between two key presses is left out", pass(filter, 32300) == 15);

            var screens = new[] { Screen("p", "Laptop", true, 50, true), Screen("a", "DELL", true, 40), Screen("b", "LG", true, 95), Screen("tv", "TV", true, 20), Screen("old", "OLD", false) };
            screens[0].Raw = 50;
            using (var engine = Fake(screens))
            using (var auto = new Auto(engine))
            using (var keys = new BrightnessKeys(engine, auto, a => a()))
            {
                Func<string, int> level = id => engine.Snapshot().First(d => d.Id == id).Value;
                int moved = 0;
                keys.Moved += () => moved++;
                Settings.Hide("tv", true);
                yes("the switch starts on", Settings.BrightnessKeys && keys.Find());
                keys.Hear("p", 60, 10000);
                yes("the laptop level is new at once", level("p") == 60 && moved == 1 && level("a") == 40);
                keys.Pass(10300);
                yes("every other screen follows", level("a") == 50 && level("b") == 100 && level("tv") == 20 && level("p") == 60);
                keys.Hear("someone else", 5, 10400);
                yes("other panels are ignored", level("p") == 60);

                Settings.Hide("p", true);
                keys.Hear("p", 50, 11000);
                keys.Pass(11300);
                yes("keys of a hidden laptop screen still move the others", level("a") == 40 && level("b") == 95);
                Settings.Hide("p", false);

                foreach (string id in new[] { "p", "a", "b" }) Settings.SetLevels(id, 60, 60);
                Settings.Auto = true;
                keys.Hear("p", 80, 12000);
                keys.Pass(12300);
                Func<string, bool> learned = id => Settings.Levels(id, out int day, out int night) && (day != 60 || night != 60);
                yes("auto brightness learns from the keys", learned("p") && learned("a") && learned("b"));
                Settings.Auto = false;
                foreach (string id in new[] { "p", "a", "b" }) Settings.SetLevels(id, 60, 60);
                Settings.Auto = true;
                keys.Power(13000);
                keys.Hear("p", 30, 13100);
                keys.Pass(13500);
                yes("the charger shows on the laptop only", level("p") == 30 && level("a") == 70);
                yes("auto brightness learns nothing from the charger", !learned("p") && !learned("a"));
                Settings.Auto = false;

                engine.Limit("p", new Limits(0, 50), false);
                keys.Find();
                keys.Hear("p", 35, 20000);
                keys.Pass(20300);
                yes("with limits the others move as far as the laptop slider", level("p") == 70 && level("a") == 80);

                Settings.BrightnessKeys = false;
                yes("the laptop keys are still heard for the level after sleep", keys.Find());
                keys.Hear("p", 10, 30000);
                keys.Pass(30300);
                yes("nothing follows while the switch is off", level("p") == 20 && level("a") == 80);
                Settings.PutBack = false;
                yes("nothing listens when both switches are off", !keys.Find());
                Settings.BrightnessKeys = Settings.PutBack = true;
            }
            using (var engine = Fake(Screen("a", "DELL", true, 40), Screen("p", "Laptop", false, 0, true)))
            using (var auto = new Auto(engine))
            using (var keys = new BrightnessKeys(engine, auto, a => a()))
                yes("no laptop screen means no watcher", !keys.Find());

            using (var bench = new Bench("A", "LAPTOP"))
            using (var auto = new Auto(bench.Engine))
            using (var keys = new BrightnessKeys(bench.Engine, auto, a => a()))
            {
                var hardware = bench.Hardware;
                hardware.Panel["LAPTOP"] = 50;
                bench.Start();
                keys.Find();
                hardware.OnPanel = (id, value) => keys.Hear(id, value, 0);
                bench.Engine.Set("LAPTOP", 90);
                bench.Wait(() => hardware.Panel["LAPTOP"] == 90);
                Thread.Sleep(50);
                keys.Pass(100000);
                Thread.Sleep(50);
                yes("this app moving the laptop screen moves nothing else", hardware.Level["A"] == 70 && bench.Value("A") == 70);
                hardware.WriteMs = 60;
                for (int i = 1; i <= 20; i++) { keys.Hear("LAPTOP", 90 - i * 3, 200000 + i * 30); keys.Pass(200000 + i * 30); Thread.Sleep(10); }
                keys.Pass(300000);
                yes("a slow monitor ends on the newest value", bench.Wait(() => hardware.Level["A"] == 10));
                int sent = hardware.Writes.Count(w => w.Key == "A");
                yes("a slow monitor skips the values in between", sent < 10 && bench.Value("LAPTOP") == 30);
                yes("following the keys never writes to the laptop screen", hardware.Writes.Count(w => w.Key == "LAPTOP") == 1);
            }
            Settings.Hide("tv", false);
        }

        static void TestPanelWatch(Action<string, bool> yes)
        {
            Func<Func<bool>, bool> wait = ready =>
            {
                for (var watch = Stopwatch.StartNew(); !ready(); Thread.Sleep(10)) if (watch.ElapsedMilliseconds > 8000) return false;
                return true;
            };
            var bad = new PanelWatch { Query = "SELECT * FROM NoSuchThing" };
            int told = 0;
            bad.Power += () => Interlocked.Increment(ref told);
            bad.Want(true);
            yes("a watcher that fails gives up quietly", wait(() => told > 0) && wait(() => !bad.Running));
            bad.Want(false);

            var good = new PanelWatch();
            bool? on = null;
            good.Display += state => on = state;
            var slow = Stopwatch.StartNew();
            good.Want(true);
            yes("starting the watcher does not hold up the window", slow.ElapsedMilliseconds < 100);
            yes("windows says if the screen is on", wait(() => on != null));
            lock (typeof(PanelWatch).GetField("turn", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(good)) Console.WriteLine("watcher runs on this PC: " + good.Running);
            good.Want(false);
            yes("the watcher stops", wait(() => !good.Running));
        }

        static void TestWake(Action<string, bool> yes)
        {
            Func<Action<Wake>, string> tell = script =>
            {
                string log = "";
                using (var wake = new Wake(a => { }))
                {
                    wake.Slept += () => log += "s";
                    wake.Woke += () => log += "w";
                    script(wake);
                }
                return log;
            };
            yes("the first state is no wake", tell(w => w.Show(Wake.On)) == "");
            yes("starting with the screens off is no wake", tell(w => w.Show(Wake.Off)) == "s");
            yes("off then on is a wake", tell(w => { w.Show(Wake.On); w.Show(Wake.Off); w.Show(Wake.On); }) == "sw");
            yes("every sleep has its own wake", tell(w => { w.Show(Wake.On); for (int i = 0; i < 2; i++) { w.Show(Wake.Off); w.Show(Wake.On); } }) == "swsw");
            yes("a late resume message is the same wake", tell(w => { w.Show(Wake.Off); w.Show(Wake.On); w.Resume(); }) == "sw");
            yes("a resume message alone is a wake", tell(w => { w.Show(Wake.On); w.Resume(); }) == "w");
            yes("a resume message works when windows tells nothing about the screens", tell(w => { w.Suspend(); w.Resume(); w.Suspend(); w.Resume(); }) == "swsw");
            yes("dimmed then on is no wake", tell(w => { w.Show(Wake.On); w.Show(Wake.Dimmed); w.Show(Wake.On); }) == "");
            yes("dimmed then off then on is one wake", tell(w => { w.Show(Wake.Dimmed); w.Show(Wake.Off); w.Show(Wake.Dimmed); w.Show(Wake.On); }) == "sw");
            foreach (string order in new[] { "0srO", "0sOr", "s0rO", "s0Or", "srO" })
                yes("both sources make one wake, " + order, tell(w =>
                {
                    w.Show(Wake.On);
                    foreach (char step in order)
                        if (step == 's') w.Suspend(); else if (step == 'r') w.Resume(); else w.Show(step == '0' ? Wake.Off : Wake.On);
                }) == "sw");
            yes("a sleep after an unpaid resume message still wakes", tell(w => { w.Show(Wake.Off); w.Show(Wake.On); w.Suspend(); w.Resume(); }) == "swsw");

            Settings.BrightnessKeys = false;
            var todo = new ConcurrentQueue<Action>();
            using (var bench = new Bench("A"))
            using (var wake = new Wake(todo.Enqueue))
            {
                var hardware = bench.Hardware;
                int woke = 0;
                Func<bool> told = () => { while (todo.TryDequeue(out var next)) next(); return wake.Heard; };
                wake.Slept += bench.Engine.Slept;
                wake.Woke += () => { woke++; bench.Engine.Woke(); };
                yes("windows tells the state of the screens with the keys switched off", bench.Wait(told, 8000) && woke == 0);
                bench.Engine.PutBack(true, new HashSet<string>());
                bench.Engine.Quiet = 400;
                bench.Start();
                wake.Show(Wake.Off);
                hardware.Level["A"] = 100;
                int scans = hardware.Scans;
                var since = Stopwatch.StartNew();
                wake.Show(Wake.On);
                Thread.Sleep(250);
                wake.Resume();
                yes("the wait after waking holds", hardware.Scans == scans);
                yes("a wake puts the level back with the keys switched off", bench.Wait(() => hardware.Level["A"] == 70));
                yes("a late resume message does not start the wait again", since.ElapsedMilliseconds < 620);
                Thread.Sleep(500);
                yes("one wake is one search with one write", hardware.Scans == scans + 1 && hardware.Writes.Count == 1);
            }
            Settings.BrightnessKeys = true;
            for (int i = 0; i < 50; i++) new Wake(a => a()).Dispose();
            yes("quitting while windows calls is safe", true);
        }

        static void TestAutoAfterWake(Action<string, bool> yes)
        {
            Settings.SetLevels("A", 40, 40);
            Settings.Auto = true;
            foreach (bool slow in new[] { false, true })
                using (var bench = new Bench("A"))
                using (var auto = new Auto(bench.Engine))
                {
                    var hardware = bench.Hardware;
                    var todo = new ConcurrentQueue<Action>();
                    Func<int, int, bool> reaches = (level, ms) => bench.Wait(() =>
                    {
                        while (todo.TryDequeue(out var next)) next();
                        return hardware.Level["A"] == level;
                    }, ms);
                    bench.Engine.Changed += () => todo.Enqueue(auto.Tick);
                    bench.Engine.Forgot += id => todo.Enqueue(() => auto.Missed(id));
                    bench.Start();
                    yes("auto sets its level", reaches(40, 3000));
                    Thread.Sleep(450);
                    bench.Scan();
                    reaches(-1, 100);
                    bench.Engine.Slept();
                    hardware.Level["A"] = 100;
                    if (slow) hardware.Silent.Add("A");
                    auto.Forget();
                    bench.Engine.Woke();
                    auto.Tick();
                    if (slow) Thread.Sleep(250);
                    hardware.Silent.Clear();
                    yes("auto brings its level back after waking" + (slow ? ", slow screen" : ""), reaches(40, 3000));
                    Thread.Sleep(450);
                    hardware.Level["A"] = 60;
                    bench.Scan();
                    reaches(-1, 300);
                    yes("auto still leaves the monitor's own buttons alone" + (slow ? ", slow screen" : ""), hardware.Level["A"] == 60);
                }
            Settings.Auto = false;
        }

        static void TestFirstAuto(Action<string, bool> yes)
        {
            int run = 0;
            foreach (float light in new[] { 0f, 0.05f, 0.4f, 0.5f, 0.6f, 0.95f, 1f })
                foreach (int level in new[] { 0, 5, 50, 95, 100 })
                {
                    string id = "first" + run++, when = level + " at daylight " + light;
                    using (var engine = Fake(Screen(id, "DELL", true, level)))
                    using (var auto = new Auto(engine) { Now = () => light })
                    {
                        Func<int> now = () => engine.Snapshot()[0].Value;
                        Settings.Auto = false;
                        auto.Tick();
                        Settings.Auto = true;
                        auto.Tick();
                        yes("turning on auto the first time leaves the screen alone, " + when, now() == level);
                        auto.Tick();
                        yes("it stays there, " + when, now() == level);
                        Settings.Levels(id, out int day, out int night);
                        int start = Auto.Blend(day, night, light);
                        yes("the levels fit unless one is at its end, " + when, start == level || day == 0 || day == 100 || night == 0 || night == 100);
                    }
                }
            using (var engine = Fake(Screen("saved", "DELL", true, 50)))
            using (var auto = new Auto(engine) { Now = () => 0.5f })
            {
                Settings.SetLevels("saved", 80, 40);
                auto.Tick();
                yes("a screen with saved levels still gets its level", engine.Snapshot()[0].Value == 60);
            }
            Settings.Auto = false;
        }

        static void TestAutoInGame(Action<string, bool> yes)
        {
            var before = FullScreen.State;
            int state = 5;
            FullScreen.State = () => state;
            Settings.Auto = true;
            foreach (int busy in new[] { 2, 3, 4 })
            {
                string a = "gameA" + busy, b = "gameB" + busy, when = ", state " + busy;
                float light = 1;
                Settings.SetLevels(a, 80, 40);
                Settings.SetLevels(b, 60, 20);
                using (var engine = Fake(Screen(a, "DELL", true, 50), Screen(b, "LG", true, 50)))
                using (var auto = new Auto(engine) { Now = () => light })
                {
                    Func<string, int> level = id => engine.Snapshot().First(d => d.Id == id).Value;
                    state = 5;
                    auto.Tick();
                    yes("auto sets the day level before the game" + when, level(a) == 80 && level(b) == 60);
                    state = busy;
                    light = 0.5f;
                    auto.Tick();
                    light = 0;
                    auto.Tick();
                    yes("auto waits while a game is open" + when, level(a) == 80 && level(b) == 60);
                    engine.Set(a, 50);
                    auto.Learn(a, 50);
                    auto.Tick();
                    Settings.Levels(a, out int day, out int night);
                    yes("a slider still works and teaches the night level" + when, level(a) == 50 && day == 80 && night == 50);
                    state = 5;
                    auto.Tick();
                    yes("auto catches up after the game" + when, level(a) == 50 && level(b) == 20);
                    state = busy;
                    engine.Set(b, 90);
                    auto.Missed(b);
                    auto.Tick();
                    yes("a screen that lost its level gets it back during a game" + when, level(b) == 20);
                    Settings.Auto = false;
                    auto.Tick();
                    engine.Set(b, 70);
                    Settings.Auto = true;
                    auto.Tick();
                    light = 1;
                    auto.Tick();
                    Settings.Levels(b, out day, out night);
                    yes("turning auto on during a game keeps the level and teaches it once" + when, level(b) == 70 && day == 60 && night == 70);
                    state = 5;
                    auto.Tick();
                    yes("then it catches up too" + when, level(b) == 60);
                }
            }
            foreach (int free in new[] { 0, 1, 5, 6, 7 })
            {
                state = free;
                yes("auto does not wait in state " + free, !FullScreen.Busy);
            }
            Settings.Auto = false;
            FullScreen.State = before;
        }

        static int Crash(string folder)
        {
            const uint noErrorWindows = 3;
            SetErrorMode(noErrorWindows);
            Settings.Use(folder);
            Crashes.Watch();
            var thread = new Thread(() => throw new InvalidOperationException("broke in the background"));
            thread.Start();
            thread.Join();
            return 0;
        }

        [DllImport("kernel32.dll")] static extern uint SetErrorMode(uint mode);

        static Exception Thrown(string message, Exception inner = null)
        {
            try { throw new InvalidOperationException(message, inner); } catch (InvalidOperationException e) { return e; }
        }

        static void TestCrashes(Action<string, bool> yes)
        {
            string usual = Settings.Folder, folder = Path.Combine(usual, "crash check"), file = Path.Combine(folder, Crashes.FileName);
            Settings.Use(folder);
            yes("no crash means nothing in the report", Crashes.Read().Count == 0 && Report.LastCrashes(Crashes.Read()) == "");
            for (int i = 1; i <= 7; i++) Crashes.Note(Thrown("number " + i));
            var kept = Crashes.Read();
            yes("the last five crashes are kept, newest first", kept.Count == 5 && kept[0].Contains("number 7") && kept[4].Contains("number 3"));
            yes("a crash has its time, version and place in the code", kept[0].StartsWith(DateTime.Now.ToString("yyyy-MM-dd ", System.Globalization.CultureInfo.InvariantCulture)) && kept[0].Contains(", version ") && kept[0].Contains("Dev.Thrown"));

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var leaks = new[]
            {
                "Could not find '" + home + "\\Secret folder\\Private file.txt' at all", "No access to C:\\Users\\Secret person\\Private",
                "Could not load file:///C:/Users/Secret person/Private.dll", "Bad screen DISPLAY\\GSM5B09\\5&2F1A&0&UID43SERIAL77", "Bad serial SERIAL77 or 12345678",
                "Hello " + Environment.UserName + " on " + Environment.MachineName + ".", "two\r\n\r\nlines \\\\server\\Secret share\\Private"
            };
            foreach (string leak in leaks) Crashes.Note(Thrown("outside", Thrown(leak)));
            string text = string.Join("\n", leaks.Select(l => Crashes.Describe(Thrown("outside", Thrown(l)), DateTime.Now))) + File.ReadAllText(file) + Report.Make(new List<Display>());
            foreach (string secret in new[] { "Secret", "Private", "GSM5B09", "SERIAL77", "12345678", "\\", "C:/" })
                yes("a crash leaves out private data", text.IndexOf(secret, StringComparison.OrdinalIgnoreCase) < 0);
            foreach (string name in new[] { Environment.UserName, Environment.MachineName })
                yes("a crash leaves out the names of the user and the computer", Crashes.Clean("Hello " + name + ".") == "Hello [left out].");
            yes("a crash says what caused it", text.Contains("Caused by System.InvalidOperationException"));
            yes("a line break in the error does not split a crash", Crashes.Read().Count == 5);
            yes("an error code stays", Crashes.Clean("Failed (0x80070005)") == "Failed (0x80070005)");
            yes("the report has the crashes", Report.Make(new List<Display>()).Contains("Last crashes, newest first\r\n" + Crashes.Read()[0]));

            var ask = Crashes.Ask;
            int asked = 0;
            Crashes.Ask = e => { asked++; return DialogResult.Cancel; };
            Crashes.OnWindowError(null, new ThreadExceptionEventArgs(Thrown("broke in a window")));
            Crashes.Ask = ask;
            yes("an error in a window is kept and the user is still asked", asked == 1 && Crashes.Read()[0].Contains("broke in a window"));

            using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Crashes.Note(Thrown("locked"));
                yes("a locked crash file does no harm", Crashes.Read().Count == 0);
            }

            var start = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "crash \"" + folder + "\"") { UseShellExecute = false, RedirectStandardError = true, CreateNoWindow = true };
            using (var child = Process.Start(start))
            {
                child.ErrorDataReceived += (s, e) => { };
                child.BeginErrorReadLine();
                bool ended = child.WaitForExit(20000);
                if (!ended) child.Kill();
                yes("a crash in the background is kept", ended && child.ExitCode != 0 && Crashes.Read().FirstOrDefault()?.Contains("broke in the background") == true);
            }

            Settings.Look = "dark";
            yes("the check has files to remove", File.Exists(file) && File.Exists(Path.Combine(folder, "settings.ini")));
            Settings.Erase();
            yes("uninstall removes the crashes and the settings", !Directory.Exists(folder));
            Settings.Use(usual);
        }

        static void TestReport(Action<string, bool> yes)
        {
            const string id = "DISPLAY\\GSM5B09\\5&2F1A&0&UID43SERIAL77";
            var screens = new List<Display> { Screen(id, "LG ULTRAWIDE", false), Screen("p", "Laptop", true, 50, true), Screen("tv", "TV", true, 20) };
            Settings.Rename(id, "Private name");
            Settings.Hide("tv", true);
            string text = Report.Write("1.2.3.4", "Windows 11", new List<string> { "Card, driver 5.6" }, screens);
            yes("report states the facts", text == string.Join("\r\n", "Let There Be Light 1.2.3.4", "Windows 11", "Graphics: Card, driver 5.6",
                "Screen 1: LG ULTRAWIDE, external, does not answer", "Screen 2: Laptop, built in, answers, 50%", "Screen 3: TV, external, answers, 20%, hidden", ""));
            screens[2] = new Display { Id = "tv", Name = "TV", Skipped = true };
            yes("report does not blame a hidden screen", Report.Write("1", "Windows", new List<string>(), screens).Contains("Screen 3: TV, external, not asked, hidden"));
            string real = Report.Make(screens);
            Console.WriteLine(real);
            foreach (string secret in new[] { Environment.UserName, Environment.MachineName, "GSM5B09", "SERIAL77", "UID43", "Private name", "\\", ":\\" })
                yes("report leaves out private data", real.IndexOf(secret, StringComparison.OrdinalIgnoreCase) < 0);
            yes("report has the Windows and driver versions", real.Contains(Environment.OSVersion.Version.Build.ToString()) && real.Contains(", driver "));
            yes("report works with no screens", Report.Write("1", "Windows", new List<string>(), new List<Display>()).Contains("No screens found"));
            Settings.Rename(id, "");
        }

        static void TestKeyboard(Action<string, bool> yes)
        {
            Settings.Shortcuts = true;
            using (var engine = Fake(Screen("a", "DELL", true, 40), Screen("b", "LG", false)))
            using (var hotkeys = new Hotkeys())
            using (var window = new SettingsWindow(engine, hotkeys, new Rectangle(0, 0, 4000, 4000), 1))
            {
                window.Show();
                window.Activate();
                for (int page = 0; page < SettingsWindow.Tabs.Length; page++)
                {
                    window.Open(page);
                    Application.DoEvents();
                    var wanted = All(window).Where(c => c.Visible && c.Enabled && c.TabStop && c.CanSelect && !(c is Panel)).ToList();
                    var reached = new HashSet<Control>();
                    for (var at = window.GetNextControl(window, true); at != null; at = window.GetNextControl(at, true)) reached.Add(at);
                    yes("tab reaches everything on " + SettingsWindow.Tabs[page], wanted.Count > 3 && wanted.All(reached.Contains));
                    yes("everything has a name on " + SettingsWindow.Tabs[page], wanted.All(c => !string.IsNullOrEmpty(c.AccessibilityObject.Name)));
                    if (page == 0) yes("the clock switch is there when windows has the setting", wanted.Any(c => c is Switch && c.AccessibilityObject.Name == "Keep the icon next to the clock") == Pin.Able);
                }
                window.Open(SettingsWindow.BrightnessPage);
                var field = All(window).OfType<KeyField>().First();
                field.Focus();
                Func<Keys, bool> press = keys =>
                {
                    var message = new Message();
                    return (bool)typeof(KeyField).GetMethod("ProcessCmdKey", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(field, new object[] { message, keys });
                };
                var chosen = new Hotkey(Hotkey.Ctrl | Hotkey.Alt | Hotkey.Shift, Keys.F21);
                yes("pressing keys in a box picks them", press(Keys.Control | Keys.Alt | Keys.Shift | Keys.F21) && Settings.Shortcut(0).Equals(chosen) && field.AccessibilityObject.Value == chosen.ToString());
                yes("a bare key says what is missing", press(Keys.A) && Settings.Shortcut(0).Equals(chosen) && field.AccessibilityObject.Description == "Add Ctrl, Alt or Win");
                yes("tab still leaves the box", !press(Keys.Tab) && !press(Keys.Shift | Keys.Tab));
                yes("delete keeps the keys for brighter", press(Keys.Delete) && Settings.Shortcut(0).Equals(chosen));
                field = All(window).OfType<KeyField>().Last();
                field.Focus();
                yes("the box for the sliders starts empty", field.AccessibilityObject.Name == "Sliders" && field.AccessibilityObject.Value == "Not set");
                yes("the box for the sliders takes keys", press(Keys.Control | Keys.Alt | Keys.Shift | Keys.F20) && field.AccessibilityObject.Value == "Ctrl + Alt + Shift + F20");
                yes("delete empties the box for the sliders", press(Keys.Delete) && field.AccessibilityObject.Value == "Not set" && !Settings.Shortcut(Hotkeys.Panel).Good);
                window.Close();
            }
            Settings.Shortcuts = false;
        }

        static void TestPanelKeys(Action<string, bool> yes)
        {
            Settings.Auto = false;
            using (var engine = Fake(Screen("a", "DELL", true, 40), Screen("b", "LG", false), Screen("p", "Laptop", true, 60, true)))
            using (var auto = new Auto(engine))
            using (var flyout = new Flyout(engine, auto))
            {
                int settings = 0, help = 0;
                flyout.SettingsWanted += () => settings++;
                flyout.HelpWanted += () => help++;
                flyout.Sync(true);
                flyout.Popup(System.Windows.Forms.Screen.PrimaryScreen.Bounds);
                Application.DoEvents();
                var method = typeof(Flyout).GetMethod("ProcessCmdKey", BindingFlags.NonPublic | BindingFlags.Instance);
                Func<Keys, bool> press = k => (bool)method.Invoke(flyout, new object[] { new Message(), k });
                Func<string, int> level = id => engine.Snapshot().Find(d => d.Id == id).Value;
                var voice = flyout.AccessibilityObject;
                Func<List<AccessibleObject>> parts = () => Enumerable.Range(0, voice.GetChildCount()).Select(voice.GetChild).ToList();
                Func<string> at = () => voice.GetFocused()?.Name;

                yes("a screen reader finds every part", string.Join("|", parts().Select(p => p.Name + "," + p.Role + "," + p.Value)) ==
                    "All screens,Slider,50%|DELL,Slider,40%|Laptop,Slider,60%|LG: Does not answer. See why,PushButton,|Retry,PushButton,|Auto brightness,CheckButton,|Settings,PushButton,");
                yes("every part has a place in the panel", parts().All(p => p.Bounds.Width > 10 && p.Bounds.Height > 10 && flyout.Bounds.Contains(p.Bounds) && p.Parent == voice));
                yes("a point in a part finds that part", parts().Where(p => p.Role == AccessibleRole.Slider).All(p => voice.HitTest(p.Bounds.X + p.Bounds.Width / 2, p.Bounds.Y + p.Bounds.Height / 2) == p));
                yes("the panel starts on the first slider", at() == "All screens");

                var seen = new List<string>();
                for (int i = 0; i < 7; i++) { press(Keys.Tab); seen.Add(at()); }
                yes("tab goes through every part and around", string.Join("|", seen) == "DELL|Laptop|LG: Does not answer. See why|Retry|Auto brightness|Settings|All screens");
                press(Keys.Shift | Keys.Tab);
                yes("shift and tab goes back", at() == "Settings");
                yes("enter opens settings", press(Keys.Enter) && settings == 1);
                press(Keys.Shift | Keys.Tab);
                yes("space turns auto on", press(Keys.Space) && Settings.Auto && (voice.GetFocused().State & AccessibleStates.Checked) != 0);
                yes("space turns auto off", press(Keys.Space) && !Settings.Auto && (voice.GetFocused().State & AccessibleStates.Checked) == 0);
                yes("a held space switches once", (bool)method.Invoke(flyout, new object[] { new Message { LParam = (IntPtr)0x40390001 }, Keys.Space }) && !Settings.Auto);
                yes("arrows on a button change nothing", !press(Keys.Up) && level("a") == 40 && level("p") == 60);
                for (int i = 0; i < 2; i++) press(Keys.Shift | Keys.Tab);
                yes("enter on the notice opens help", press(Keys.Enter) && help == 1);
                press(Keys.Tab);
                yes("retry looks again", press(Keys.Enter) && flyout.Notice.Busy && (voice.GetFocused().State & AccessibleStates.Unavailable) != 0);
                flyout.Sync(true);

                for (int i = 0; i < 3; i++) press(Keys.Shift | Keys.Tab);
                yes("back on the first monitor", at() == "DELL");
                press(Keys.End);
                yes("end is full brightness for that screen only", level("a") == 100 && level("p") == 60);
                press(Keys.Home);
                yes("home is the lowest level", level("a") == 0);
                press(Keys.D7);
                yes("seven is 70%", level("a") == 70 && voice.GetFocused().Value == "70%");
                press(Keys.NumPad3);
                yes("the number pad works too", level("a") == 30);
                press(Keys.D0);
                yes("zero is 100%", level("a") == 100);
                press(Keys.PageDown);
                yes("page down is 20 less", level("a") == 80);
                press(Keys.Up);
                yes("an arrow is 5 more", level("a") == 85 && level("p") == 60);
                press(Keys.Shift | Keys.Right);
                press(Keys.Shift | Keys.Up);
                yes("shift and an arrow is 1 more", level("a") == 87 && level("p") == 60);
                press(Keys.Shift | Keys.Left);
                press(Keys.Shift | Keys.Down);
                yes("shift and an arrow is 1 less", level("a") == 85);
                yes("other keys with shift or ctrl do nothing", !press(Keys.Shift | Keys.End) && !press(Keys.Shift | Keys.D5) && !press(Keys.Control | Keys.Up) && !press(Keys.Control | Keys.Shift | Keys.Up) && level("a") == 85);
                voice.GetFocused().Value = "45%";
                yes("a screen reader can set a level", level("a") == 45);
                voice.GetFocused().Value = "loud";
                yes("a wrong level is ignored", level("a") == 45);
                voice.GetChild(0).Select(AccessibleSelection.TakeFocus);
                press(Keys.D5);
                yes("the first slider moves every screen", at() == "All screens" && voice.GetFocused().Value == "50%" && level("a") == 42 && level("p") == 57);

                for (int i = 0; i < 4; i++) press(Keys.Tab);
                yes("on retry before the screen comes back", at() == "Retry");
                var kept = voice.GetFocused();
                Fake(engine, Screen("a", "DELL", true, 40), Screen("b", "LG", true, 30), Screen("p", "Laptop", true, 60, true));
                flyout.Sync(true);
                yes("the focus is never on a part that is gone", at() == "All screens" && kept.Bounds.IsEmpty && (kept.State & AccessibleStates.Invisible) != 0);
                Fake(engine);
                flyout.Sync(true);
                yes("without screens the panel says why", voice.Name.Contains("No screen here") && at() == "Auto brightness" && press(Keys.Tab) && at() == "Settings");
                yes("number keys without a slider are safe", !press(Keys.D5) && !press(Keys.Home));
                Fake(engine, Screen("a", "DELL", true, 40));
                press(Keys.Tab);
                flyout.Sync(true);
                yes("arrows work as soon as the screens are found", at() == "DELL" && press(Keys.Up) && level("a") == 45);
                var click = typeof(Flyout).GetMethod("OnMouseDown", BindingFlags.NonPublic | BindingFlags.Instance);
                var spot = voice.GetChild(1).Bounds;
                click.Invoke(flyout, new object[] { new MouseEventArgs(MouseButtons.Left, 1, spot.X + spot.Width / 2 - flyout.Left, spot.Y + spot.Height / 2 - flyout.Top, 0) });
                yes("a click on auto leaves the arrows on the slider", Settings.Auto && at() == "DELL" && press(Keys.Up) && level("a") == 50);
                Settings.Auto = false;
                yes("escape closes", press(Keys.Escape) && !flyout.Visible);
            }
        }

        static void TestStill(Action<string, bool> yes)
        {
            Settings.Auto = false;
            using (var engine = Fake(Screen("a", "DELL", true, 40), Screen("p", "Laptop", true, 60, true)))
            using (var auto = new Auto(engine))
            using (var flyout = new Flyout(engine, auto))
            {
                const BindingFlags inside = BindingFlags.NonPublic | BindingFlags.Instance;
                Func<string, object> get = name => typeof(Flyout).GetField(name, inside).GetValue(flyout);
                Func<bool> done = () => (float)get("reveal") == 1 && ((List<Item>)get("items")).All(i => i.Shown == i.Value) && !((System.Windows.Forms.Timer)get("frames")).Enabled;
                Action finish = () => { for (var watch = Stopwatch.StartNew(); !done() && watch.ElapsedMilliseconds < 3000;) { Application.DoEvents(); Thread.Sleep(5); } };
                bool moves = true;
                flyout.Moves = () => moves;
                flyout.Sync(true);
                flyout.Popup(System.Windows.Forms.Screen.PrimaryScreen.Bounds);
                yes("the panel slides in", !done());
                finish();
                yes("and comes to rest", done());
                flyout.NudgeAll(20);
                yes("the sliders glide", !done());
                moves = false;
                flyout.NudgeAll(5);
                yes("switching animations off works at once", done() && flyout.Level == 75);
                flyout.Dismiss();
                flyout.Popup(System.Windows.Forms.Screen.PrimaryScreen.Bounds);
                yes("the panel is just there without animations", done() && flyout.Visible);
                Fake(engine, Screen("a", "DELL", true, 10), Screen("p", "Laptop", true, 20, true));
                flyout.Sync();
                yes("a level that changed elsewhere jumps too", done() && flyout.Level == 15);
                moves = true;
                flyout.NudgeAll(20);
                yes("switching them on again works", !done());
                finish();
                yes("and comes to rest too", done());
                flyout.Dismiss();
            }
            using (var engine = Fake())
            using (var auto = new Auto(engine))
            using (var flyout = new Flyout(engine, auto))
            {
                const uint clientAreaAnimation = 0x1042;
                SystemParametersInfo(clientAreaAnimation, 0, out int on, 0);
                yes("windows is asked about animations", flyout.Moves() == (on != 0));
            }
        }

        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint what, uint number, out int value, uint how);

        static void TestTyping(Action<string, bool> yes)
        {
            Settings.Auto = false;
            using (var engine = Fake(Screen("a", "DELL", true, 40), Screen("p", "Laptop", true, 60, true)))
            using (var auto = new Auto(engine))
            using (var flyout = new Flyout(engine, auto))
            {
                const BindingFlags inside = BindingFlags.NonPublic | BindingFlags.Instance;
                Func<Keys, bool> press = k => (bool)typeof(Flyout).GetMethod("ProcessCmdKey", inside).Invoke(flyout, new object[] { new Message(), k });
                Func<string, int> level = id => engine.Snapshot().Find(d => d.Id == id).Value;
                Action<string, Point> mouse = (what, at) => typeof(Flyout).GetMethod("OnMouse" + what, inside).Invoke(flyout, new object[] { new MouseEventArgs(MouseButtons.Left, 1, at.X, at.Y, 0) });
                Action<string, int> set = (id, to) => flyout.Change(id, to, false);
                var voice = flyout.AccessibilityObject;
                foreach (var design in Designs.All)
                {
                    Settings.Theme = design.Name;
                    flyout.Redress();
                    flyout.Sync(true);
                    flyout.Popup(System.Windows.Forms.Screen.PrimaryScreen.Bounds);
                    set("a", 40);
                    set("p", 60);
                    var digits = design.Digits(design.Cell(1, 3));
                    var number = new Point((int)((digits.X + digits.Width / 2 + Painter.Margin) * flyout.Zoom), (int)((digits.Y + digits.Height / 2 + Painter.Margin) * flyout.Zoom));
                    yes("the number is inside its slider, " + design.Name, RectangleF.Inflate(design.Cell(1, 3), 8, 4).Contains(digits));
                    mouse("Down", number);
                    mouse("Move", new Point(number.X + 1, number.Y));
                    mouse("Up", number);
                    yes("a click on the number changes nothing yet, " + design.Name, level("a") == 40 && voice.GetChild(1).Name == "DELL, type a level and press Enter");
                    yes("typing shows, " + design.Name, press(Keys.D7) && press(Keys.NumPad3) && voice.GetChild(1).Value == "73" && level("a") == 40);
                    yes("enter sets it, " + design.Name, press(Keys.Enter) && level("a") == 73 && level("p") == 60 && voice.GetChild(1).Name == "DELL" && flyout.Visible);
                    mouse("Down", number);
                    mouse("Move", new Point(number.X - 12, number.Y + 12));
                    mouse("Move", new Point(number.X - 14, number.Y + 14));
                    mouse("Up", number);
                    yes("dragging from the number still moves the slider, " + design.Name, level("a") != 73 && voice.GetChild(1).Name == "DELL");
                    flyout.Dismiss();
                }
                Settings.Theme = "Horizon";
                flyout.Redress();
                flyout.Popup(System.Windows.Forms.Screen.PrimaryScreen.Bounds);
                set("a", 40);
                set("p", 60);
                press(Keys.Tab);
                yes("enter on a slider starts typing", press(Keys.Enter) && press(Keys.D5) && voice.GetFocused().Value == "5");
                yes("escape leaves the level and the panel", press(Keys.Escape) && level("a") == 40 && flyout.Visible && voice.GetFocused().Value == "40%");
                press(Keys.F2);
                press(Keys.D1);
                press(Keys.D0);
                press(Keys.D1);
                yes("more than 100 cannot be typed", voice.GetFocused().Value == "10");
                press(Keys.D0);
                yes("100 can", voice.GetFocused().Value == "100");
                press(Keys.Back);
                press(Keys.Back);
                press(Keys.Back);
                press(Keys.Back);
                yes("backspace takes it away", voice.GetFocused().Value == "40%");
                yes("enter on nothing changes nothing", press(Keys.Enter) && level("a") == 40 && voice.GetFocused().Name == "DELL");
                press(Keys.Enter);
                press(Keys.D0);
                press(Keys.D0);
                press(Keys.D7);
                yes("zeros in front do not count", voice.GetFocused().Value == "7" && press(Keys.Enter) && level("a") == 7);
                press(Keys.Enter);
                press(Keys.D9);
                yes("tab leaves without a change", press(Keys.Tab) && level("a") == 7 && voice.GetFocused().Name == "Laptop" && voice.GetChild(1).Name == "DELL");
                press(Keys.Shift | Keys.Tab);
                press(Keys.Enter);
                press(Keys.D9);
                flyout.Sync(true);
                yes("a search does not interrupt typing", voice.GetFocused().Value == "9");
                Fake(engine, Screen("p", "Laptop", true, 60, true));
                flyout.Sync(true);
                yes("a screen that goes away ends it", !Enumerable.Range(0, voice.GetChildCount()).Any(i => voice.GetChild(i).Name.Contains("type a level")) && press(Keys.D5) && level("p") == 50);
                press(Keys.Enter);
                press(Keys.D9);
                flyout.Dismiss();
                flyout.Popup(System.Windows.Forms.Screen.PrimaryScreen.Bounds);
                yes("closing forgets what was typed", voice.GetFocused().Name == "Laptop" && level("p") == 50);
                Fake(engine, Screen("a", "DELL", true, 40), Screen("p", "Laptop", true, 60, true));
                flyout.Sync(true);
                voice.GetChild(0).Select(AccessibleSelection.TakeFocus);
                press(Keys.Enter);
                press(Keys.D7);
                press(Keys.D0);
                yes("typing on all keeps the difference", press(Keys.Enter) && level("a") == 60 && level("p") == 80);
                yes("escape still closes", press(Keys.Escape) && !flyout.Visible);
            }
        }

        static void TestDifference(Action<string, bool> yes)
        {
            Settings.Auto = false;
            using (var engine = Fake(Screen("a", "DELL", true, 30), Screen("b", "LG", true, 50)))
            using (var auto = new Auto(engine))
            using (var keys = new BrightnessKeys(engine, auto, a => a()))
            using (var flyout = new Flyout(engine, auto))
            {
                Func<string> now = () => string.Join(" ", engine.Snapshot().Select(d => d.Value));
                Action<int, int> nudge = (by, times) => { for (int i = 0; i < times; i++) flyout.NudgeAll(by); };
                flyout.Sync(true);
                nudge(-5, 8);
                yes("one screen waits at 0 for the other", now() == "0 10");
                nudge(-5, 40);
                yes("all screens reach 0", now() == "0 0");
                nudge(5, 4);
                yes("the brighter screen starts first, right away", now() == "0 20");
                nudge(5, 6);
                yes("the difference comes back after 0", now() == "30 50");
                nudge(5, 60);
                yes("all screens reach 100", now() == "100 100");
                nudge(-5, 10);
                yes("the difference comes back after 100", now() == "50 70");
                nudge(-100, 1);
                nudge(3, 1);
                yes("one big step and a small one", now() == "0 3");
                flyout.Change("a", 10, false);
                nudge(5, 1);
                yes("moving one screen alone makes a new difference", now() == "15 8");
                nudge(-20, 1);
                flyout.Change("a", 0, false);
                nudge(20, 1);
                yes("putting a screen where it already is changes nothing", now() == "20 13");
                nudge(-100, 1);
                Fake(engine, Screen("a", "DELL", true, 60), Screen("b", "LG", true, 20));
                flyout.Sync(true);
                nudge(10, 1);
                yes("a level that changed elsewhere is where it starts", now() == "70 30");
                nudge(-100, 1);
                Fake(engine, Screen("a", "DELL", true, 0), Screen("b", "LG", true, 0), Screen("c", "TV", true, 25));
                flyout.Sync(true);
                nudge(5, 1);
                yes("a new screen starts from its own level", now() == "5 0 30");
                nudge(5, 8);
                yes("and the others keep theirs", now() == "45 5 70");
                Fake(engine);
                flyout.Sync(true);
                nudge(5, 1);
                yes("without screens nothing happens", now() == "");

                Fake(engine, Screen("a", "DELL", true, 30), Screen("b", "LG", true, 51));
                flyout.Sync(true);
                bool follows = true;
                foreach (int to in Enumerable.Range(0, 101).Concat(Enumerable.Range(0, 101).Reverse()).Concat(new[] { 100, 0, 73, 41 }))
                {
                    flyout.Apply(0, to);
                    follows &= flyout.Level == to;
                    flyout.Sync();
                    follows &= flyout.Level == to;
                }
                yes("the all slider stays under the pointer", follows);
                yes("the all slider keeps the difference", now() == "30 51");
                flyout.Apply(0, 0);
                yes("the all slider reaches 0 on every screen", now() == "0 0");
                flyout.Apply(0, 100);
                yes("and 100", now() == "100 100");
                flyout.Apply(0, 41);
                yes("and brings the difference back", now() == "30 51");
                flyout.Change("b", 40, false);
                flyout.Apply(0, 45);
                yes("one screen moved alone makes a new difference for the all slider", now() == "40 50");
                flyout.Change(null, 40, false);
                yes("a typed level still sets every screen the same", now() == "40 40");

                var panel = Screen("p", "Laptop", true, 60, true);
                panel.Raw = 60;
                Fake(engine, Screen("a", "DELL", true, 30), Screen("b", "LG", true, 90), panel);
                keys.Find();
                long time = 10000;
                Action<int> press = level => { keys.Hear("p", level, time); keys.Pass(time + 300); time += 1000; };
                press(10);
                yes("the laptop keys stop one monitor at 0", now() == "0 40 10");
                press(60);
                yes("and bring its level back", now() == "30 90 60");
                press(100);
                press(60);
                yes("the same at 100", now() == "30 90 60");

                var spread = new Spread();
                Func<int, int, Dictionary<string, int>> at = (a, p) => new Dictionary<string, int> { { "a", a }, { "p", p } };
                spread.Move(at(30, 60), 0);
                spread.Follow(new Dictionary<string, int> { { "a", 30 } }, -45);
                spread.Put("p", 15);
                var after = spread.Move(at(0, 15), 25);
                yes("scrolling after the laptop keys knows the difference too", after["a"] == 10 && after["p"] == 40);
            }
        }

        static void TestSilent(Action<string, bool> yes)
        {
            string[] none = { "/S" }, noPin = { "/S", "/NOPIN" }, noStartup = { "/S", "/NOSTARTUP" };
            yes("a first silent install does not start with windows", !Silent.Startup(none, false));
            yes("a first silent install leaves the clock alone", Silent.Launch(none, null) == "--tray");
            yes("a silent update keeps starting with windows", Silent.Startup(none, true));
            yes("a silent update keeps the pin", Silent.Launch(none, 1) == "--tray --pin");
            yes("a silent update keeps the pin off", Silent.Launch(none, 0) == "--tray --unpin");
            yes("a silent install can still switch both off", !Silent.Startup(noStartup, true) && Silent.Launch(noPin, 1) == "--tray --unpin");
        }

        static void TestCommands(Action<string, bool> yes)
        {
            Func<string, string> wrong = line => { Command.Read(line.Split(' '), out string why); return why; };
            foreach (string good in new[] { "--set 0", "--set 100", "--set 40%", "--set +10", "--set -10", "--set 40 --screen DELL", "--screen DELL --set 40", "--auto on", "--auto off", "--list", "--help", "--SET 40" })
                yes("understands " + good, wrong(good) == null);
            foreach (string bad in new[] { "--set", "--set 101", "--set -101", "--set bright", "--set 1.5", "--set 99999999999", "--auto", "--auto maybe", "--screen DELL", "--set 40 --screen", "--set 40 --list", "--sett 40", "40", "--tray --set" })
                yes("refuses " + bad, !string.IsNullOrEmpty(wrong(bad)));
            yes("a step is not a level", Command.Read(new[] { "--set", "-10" }, out _).By && !Command.Read(new[] { "--set", "10" }, out _).By);
            yes("the ways the app starts itself are not commands", !Command.Asked(new string[0]) && !Command.Asked(new[] { "--tray", "--pin" }) && !Command.Asked(new[] { "--uninstall", "/S" }) && Command.Asked(new[] { "--list" }));

            Settings.Auto = false;
            using (var engine = Fake(Screen("a", "DELL U2720Q", true, 40), Screen("b", "LG", false), Screen("c", "DELL P24", true, 20), Screen("p", "Laptop", true, 60, true)))
            using (var auto = new Auto(engine))
            using (var flyout = new Flyout(engine, auto))
            {
                Func<string, string> run = line => Commands.Do(Command.Read(line.Split('|'), out _), engine, flyout);
                Func<string, int> level = id => engine.Snapshot().Find(d => d.Id == id).Value;
                yes("a command waits for the first search", run("--list") == null);
                flyout.Sync(true);
                yes("list names every screen", run("--list") == "0DELL U2720Q: 40%\r\nLG: does not answer\r\nDELL P24: 20%\r\nLaptop: 60%");
                yes("set moves every screen", run("--set|70") == "0DELL U2720Q: 70%\r\nDELL P24: 70%\r\nLaptop: 70%" && level("a") == 70 && level("p") == 70);
                yes("one screen by part of its name", run("--set|30|--screen|laptop") == "0Laptop: 30%" && level("p") == 30 && level("a") == 70);
                yes("a step keeps the difference", run("--set|+10")[0] == '0' && level("a") == 80 && level("p") == 40);
                yes("a step for one screen", run("--set|-25|--screen|p24")[0] == '0' && level("c") == 55 && level("a") == 80);
                yes("a name that fits two screens is refused", run("--set|10|--screen|dell").StartsWith("1More than one") && level("a") == 80);
                yes("an unknown name is refused", run("--set|10|--screen|BENQ").StartsWith("1No screen is called BENQ") && level("a") == 80);
                yes("a silent screen is an error", run("--set|10|--screen|LG") == "1LG: does not answer");
                Settings.Rename("a", "P24");
                yes("a whole name wins over a part", run("--set|15|--screen|p24") == "0P24: 15%" && level("a") == 15 && level("c") == 55);
                Settings.Rename("a", "");
                Settings.Hide("c", true);
                flyout.Sync();
                yes("a hidden screen is left alone", run("--set|90")[0] == '0' && level("c") == 55 && run("--set|10|--screen|P24")[0] == '1');
                Settings.Hide("c", false);
                yes("auto on and off", run("--auto|on") == "0Auto brightness is on" && Settings.Auto && run("--auto|off") == "0Auto brightness is off" && !Settings.Auto);
                Fake(engine);
                flyout.Sync(true);
                yes("no screens is an error for set", run("--set|10")[0] == '1' && run("--list") == "0No screens found");
            }

            yes("a plain word or another case still opens the app", !Command.Asked(new[] { "--uninstall", "/s" }) && !Command.Asked(new[] { "--TRAY" }) && !Command.Asked(new[] { "file.txt" }) && Command.Asked(new[] { "--sett", "40" }) && Command.Asked(new[] { "/?" }));
            var fake = new FakeHardware(new[] { "A", "B" });
            using (var engine = new Engine(fake))
            {
                engine.Start();
                for (int i = 0; i < 100 && engine.Snapshot().Count(d => d.Ok) < 2; i++) Thread.Sleep(20);
                var ids = engine.Snapshot().Select(d => d.Id).ToList();
                var set = new Command();
                set.Moved.AddRange(ids);
                foreach (var id in ids) engine.Set(id, 25);
                yes("the answer waits for the monitors", Commands.Settle(set, engine, "0fine", 3000) == "0fine" && fake.Level["A"] == 25 && fake.Level["B"] == 25);
                lock (fake.Refusing) fake.Refusing.Add("B");
                foreach (var id in ids) engine.Set(id, 60);
                string told = Commands.Settle(set, engine, "0fine", 3000);
                yes("a monitor that refuses is an error", told[0] == '1' && told.EndsWith(" did not take the new level") && !told.Contains("\n") && fake.Level["A"] == 60);
                lock (fake.Refusing) fake.Refusing.Clear();
                foreach (var id in ids) engine.Set(id, 35);
                yes("and works again once it listens", Commands.Settle(set, engine, "0fine", 3000) == "0fine");
            }

            string name = "LightDev" + Process.GetCurrentProcess().Id;
            int calls = 0;
            using (var server = new CommandServer(name, c => { calls++; return c.Screen == "slow" ? null : "0" + c.Level + c.Screen; }, 400))
            {
                yes("a command gets its answer", Commands.Send(name, new[] { "--set", "40", "--screen", "\u0645\u0627\u0646\u06cc\u062a\u0648\u0631" }, 3000) == "040\u0645\u0627\u0646\u06cc\u062a\u0648\u0631");
                yes("a wrong command never runs", Commands.Send(name, new[] { "--format", "c" }, 3000).StartsWith("2Unknown command") && calls == 1);
                yes("help over the pipe is safe", Commands.Send(name, new[] { "--help" }, 3000).StartsWith("0LetThereBeLight.exe") && calls == 1);
                yes("still looking is said", Commands.Send(name, new[] { "--set", "1", "--screen", "slow" }, 3000).StartsWith("1Still looking"));
                using (var silent = new System.IO.Pipes.NamedPipeClientStream(".", name)) silent.Connect(2000);
                yes("a caller that hangs up does no harm", Commands.Send(name, new[] { "--set", "2" }, 5000) == "02");
                using (var silent = new System.IO.Pipes.NamedPipeClientStream(".", name))
                {
                    silent.Connect(2000);
                    var wait = Stopwatch.StartNew();
                    string late = null;
                    while (late == null && wait.ElapsedMilliseconds < 6000) late = Commands.Send(name, new[] { "--set", "3" }, 5000);
                    yes("a caller that says nothing is dropped", late == "03");
                }
                using (var loud = new System.IO.Pipes.NamedPipeClientStream(".", name))
                {
                    loud.Connect(2000);
                    var junk = Enumerable.Repeat((byte)65, 40000).ToArray();
                    try { loud.Write(junk, 0, junk.Length); } catch (IOException) { }
                }
                yes("a caller that says too much is dropped", Commands.Send(name, new[] { "--set", "4" }, 5000) == "04");
                yes("ten callers in a row", Enumerable.Range(0, 10).All(i => Commands.Send(name, new[] { "--set", i.ToString() }, 5000) == "0" + i));
                var all = Task.WhenAll(Enumerable.Range(0, 5).Select(i => Task.Run(() => Commands.Send(name, new[] { "--set", i.ToString() }, 5000) == "0" + i)));
                yes("five callers at once", all.Wait(15000) && all.Result.All(x => x));
            }
            Thread.Sleep(200);
            yes("no answer after the app is gone", Commands.Send(name, new[] { "--list" }, 500) == null);
        }

        // Compares with times worked out another way, one "city|month|day|rise|set" on each line, in UTC minutes of 2027.
        static int CompareSun(string file)
        {
            double worst = 0;
            int wrong = 0;
            foreach (string line in File.ReadAllLines(file))
            {
                var p = line.Split('|');
                var got = Sun.On(new DateTime(2027, int.Parse(p[1]), int.Parse(p[2])), Cities.Find(p[0]), TimeZoneInfo.Utc);
                bool always = p[3] == "up" || p[3] == "down";
                if (got.AlwaysUp != (p[3] == "up") || got.AlwaysDown != (p[3] == "down")) { wrong++; Console.WriteLine("differs " + line); continue; }
                if (always) continue;
                Func<int, string, double> off = (a, b) => { double d = Math.Abs(a - double.Parse(b, System.Globalization.CultureInfo.InvariantCulture)); return Math.Min(d, 1440 - d); };
                double most = Math.Max(off(got.Rise, p[3]), off(got.Set, p[4]));
                if (most > 2) Console.WriteLine(most.ToString("0.0") + " minutes off " + line);
                worst = Math.Max(worst, most);
            }
            Console.WriteLine("worst difference in minutes: " + worst.ToString("0.00") + ", wrong kind: " + wrong);
            return wrong;
        }

        static void TestSun(Action<string, bool> yes)
        {
            var toronto = Cities.Find("Toronto, Canada");
            var tromso = Cities.Find("Tromso, Norway");
            var eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
            Func<int, int, int> at = (h, m) => h * 60 + m;
            Func<int, int, bool> near = (a, b) => Math.Abs(a - b) <= 2;

            yes("many cities, no name twice", Cities.All.Count > 600 && Cities.All.Select(c => c.ToString()).Distinct().Count() == Cities.All.Count);
            yes("every place is on the map", Cities.All.All(c => Math.Abs(c.Lat) < 79 && Math.Abs(c.Lon) <= 180 && c.Code.Length == 2));
            var winter = Sun.On(new DateTime(2026, 12, 21), toronto, eastern);
            yes("shortest day in Toronto is 7:48 to 16:43", near(winter.Rise, at(7, 48)) && near(winter.Set, at(16, 43)));
            var summer = Sun.On(new DateTime(2026, 6, 21), toronto, eastern);
            yes("longest day in Toronto is 5:36 to 21:03 on summer time", near(summer.Rise, at(5, 36)) && near(summer.Set, at(21, 3)));
            yes("the clock change moves the sunrise by an hour", near(Sun.On(new DateTime(2026, 3, 8), toronto, eastern).Rise - Sun.On(new DateTime(2026, 3, 7), toronto, eastern).Rise, 58));
            yes("north of the Arctic Circle the sun stays up in June", Sun.On(new DateTime(2026, 6, 21), tromso, TimeZoneInfo.Utc).AlwaysUp && Sun.Daylight(new DateTime(2026, 6, 21, 1, 0, 0), tromso) == 1);
            yes("and stays down in December", Sun.On(new DateTime(2026, 12, 21), tromso, TimeZoneInfo.Utc).AlwaysDown && Sun.Daylight(new DateTime(2026, 12, 21, 12, 0, 0), tromso) == 0);
            yes("the south has its long days in December", Sun.On(new DateTime(2026, 12, 21), Cities.Find("Ushuaia, Argentina"), TimeZoneInfo.Utc).Rise != Sun.On(new DateTime(2026, 6, 21), Cities.Find("Ushuaia, Argentina"), TimeZoneInfo.Utc).Rise);

            Func<string, double, string> guess = (code, hours) => Cities.Guess(code, TimeSpan.FromHours(hours)).ToString();
            yes("guesses the city from the region and the time zone", guess("CA", -5) == "Toronto, Canada" && guess("CA", -8) == "Vancouver, Canada" && guess("US", -6) == "Chicago, United States" && guess("US", -8) == "Los Angeles, United States" && guess("ES", 1) == "Madrid, Spain" && guess("FR", 1) == "Paris, France" && guess("IR", 3.5) == "Tehran, Iran" && guess("CA", -6) == "Winnipeg, Canada" && guess("RU", 3) == "Moscow, Russia" && guess("AU", 8) == "Perth, Australia" && guess("BR", -3) == "Sao Paulo, Brazil");
            Func<string, string, string> away = (code, zone) => { var z = TimeZoneInfo.FindSystemTimeZoneById(zone); return Cities.Guess(code, z.BaseUtcOffset, z.DisplayName).ToString(); };
            Console.WriteLine("away: " + string.Join(" | ", away("US", "India Standard Time"), away("GB", "India Standard Time"), away("US", "Iran Standard Time"), away("US", "Tokyo Standard Time"), away("US", "W. Europe Standard Time"), away("GB", "AUS Eastern Standard Time")));
            yes("a region that does not fit the time zone is not used", away("US", "India Standard Time").EndsWith("India") && away("GB", "India Standard Time").EndsWith("India") && away("US", "Iran Standard Time") == "Tehran, Iran" && away("US", "Tokyo Standard Time").EndsWith("Japan") && away("GB", "AUS Eastern Standard Time").EndsWith("Australia"));
            yes("a guess is never far from the time zone", TimeZoneInfo.GetSystemTimeZones().Where(z => z.BaseUtcOffset.TotalHours > -12 && z.BaseUtcOffset.TotalHours <= 12).All(z => new[] { "US", "GB", "FR", "RU", "ZZ" }.All(c => Math.Abs(Cities.Guess(c, z.BaseUtcOffset, z.DisplayName).Lon - z.BaseUtcOffset.TotalHours * 15) <= 30)));
            yes("an unknown region still gets a city", Cities.Guess("ZZ", TimeSpan.FromHours(3)) != null);

            Func<double, int, int, float> light = (now, day, night) => Auto.Daylight(now, day, night);
            yes("a short day never jumps", Enumerable.Range(0, 1440).All(m => Math.Abs(light(m, 700, 730) - light((m + 1) % 1440, 700, 730)) < 0.03) && light(730, 700, 730) == 0.5f);
            yes("a short night never jumps", Enumerable.Range(0, 1440).All(m => Math.Abs(light(m, 30, 10) - light((m + 1) % 1440, 30, 10)) < 0.03) && light(30, 30, 10) > 0.6f);
            foreach (var c in new[] { toronto, tromso, Cities.Find("Suva, Fiji"), Cities.Find("Sydney, Australia") })
            {
                float before = Sun.Daylight(new DateTime(2026, 1, 1), c), jump = 0;
                for (var t = new DateTime(2026, 1, 1); t.Year == 2026; t = t.AddMinutes(5))
                {
                    float now = Sun.Daylight(t, c);
                    if (!TimeZoneInfo.Local.IsInvalidTime(t) && t.TimeOfDay.TotalHours > 0.1) jump = Math.Max(jump, Math.Abs(now - before));
                    before = now;
                }
                yes("a year in " + c.Name + " fades without a jump", jump < 0.2f);
            }

            Func<int, int, int, int> night = (rise, set, earliest) => new SunTimes { Rise = rise, Set = set }.NightFrom(earliest).Set;
            yes("an early night waits for the chosen time", night(at(7, 48), at(16, 43), at(20, 0)) == at(20, 0));
            yes("a late night stays where it is", night(at(5, 36), at(21, 3), at(20, 0)) == at(21, 3) && night(at(2, 0), at(0, 30), at(20, 0)) == at(0, 30));
            yes("a day without sun stays dark", new SunTimes { AlwaysDown = true }.NightFrom(at(20, 0)).AlwaysDown && Sun.Daylight(new DateTime(2026, 12, 21, 18, 0, 0), new SunTimes { AlwaysDown = true }.NightFrom(at(20, 0))) == 0);
            yes("it is light until the chosen time and dark an hour later", Sun.Daylight(new DateTime(2026, 12, 21, 20, 0, 0), winter.NightFrom(at(20, 0))) == 1 && Sun.Daylight(new DateTime(2026, 12, 21, 21, 1, 0), winter.NightFrom(at(20, 0))) == 0);
            yes("without a chosen time it is dark by then", Sun.Daylight(new DateTime(2026, 12, 21, 19, 29, 0), winter) == 0);

            Settings.Auto = false;
            yes("set times are the default", !Settings.BySun);
            yes("the night does not wait by default", !Settings.NightWaits);
            using (var engine = Fake(Screen("a", "DELL", true, 40)))
            using (var auto = new Auto(engine))
            using (var hotkeys = new Hotkeys())
            using (var window = new SettingsWindow(engine, hotkeys, new Rectangle(0, 0, 1920, 1080), 1))
            {
                window.Show();
                window.Open(SettingsWindow.BrightnessPage);
                Func<string, object> part = field => typeof(SettingsWindow).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window);
                var box = (CityBox)part("city");
                var times = (List<Stepper>)part("times");
                var bySun = (Segment)part("bySun");
                yes("choices rest while auto is off", !bySun.Enabled && !box.Visible && times.All(t => !t.Enabled));
                Settings.Auto = true;
                yes("the window follows auto from elsewhere", bySun.Enabled && times.All(t => t.Enabled) && times[0].Value == Settings.Day && !box.Visible);
                bySun.Checked = true;
                yes("sunrise mode shows a city and locks the times", Settings.BySun && box.Visible && times.All(t => !t.Enabled) && box.SelectedItem == Cities.Guess());
                Settings.City = toronto;
                var today = Sun.On(DateTime.Today, toronto, TimeZoneInfo.Local);
                yes("the times of today are shown", box.SelectedItem == toronto && times[0].Value == today.Rise && times[1].Value == today.Set);
                yes("auto brightness uses them", auto.Now() == Sun.Daylight(DateTime.Now, toronto));
                var waits = (Switch)part("waits");
                var until = (Stepper)part("waitsUntil");
                yes("the earliest night can be switched on", waits.Visible && waits.Enabled && !waits.Checked && until.Visible && !until.Enabled);
                waits.Checked = true;
                var step = typeof(Stepper).GetMethod("Step", BindingFlags.NonPublic | BindingFlags.Instance);
                step.Invoke(until, new object[] { 5000 });
                yes("the earliest night is saved", Settings.NightWaits && until.Enabled && Settings.NightFrom == at(23, 0) && until.Value == at(23, 0));
                yes("the window shows when the night really starts", times[0].Value == today.Rise && times[1].Value == today.NightFrom(at(23, 0)).Set && times[1].Value >= at(23, 0));
                var late = Sun.Chosen(DateTime.Today);
                yes("auto brightness waits for it too", late.Set == times[1].Value && Math.Abs(auto.Now() - Sun.Daylight(DateTime.Now, late)) < 0.02f);
                step.Invoke(until, new object[] { -5000 });
                yes("a time before noon cannot be picked", Settings.NightFrom == at(12, 0));
                waits.Checked = false;
                yes("switching it off brings the sunset back", !Settings.NightWaits && !until.Enabled && times[1].Value == today.Set);
                var press = typeof(CityBox).GetMethod("OnKeyPress", BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (char k in "tehr") press.Invoke(box, new object[] { new KeyPressEventArgs(k) });
                yes("a half typed name is not saved yet", Settings.City == toronto);
                Action settle = () => typeof(CityBox).GetMethod("Report", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(box, null);
                settle();
                yes("typing finds a city", Settings.City.ToString() == "Tehran, Iran");
                yes("a screen reader hears the box", box.AccessibilityObject.Name == "Closest city" && box.AccessibilityObject.Value == "Tehran, Iran");
                box.SelectedItem = tromso;
                settle();
                yes("a day without a sunrise is said", times[0].Value < 0 == (Sun.On(DateTime.Today, tromso, TimeZoneInfo.Local).AlwaysUp || Sun.On(DateTime.Today, tromso, TimeZoneInfo.Local).AlwaysDown) && times[0].Say(-1) == "Light all day" && times[0].Say(-2) == "Dark all day");
                ((Segment)part("byClock")).Checked = true;
                yes("set times come back as they were", !Settings.BySun && times[0].Value == Settings.Day && times[0].Enabled && !box.Visible && !waits.Visible && !until.Visible);
                window.Close();
            }
            Settings.Auto = false;
        }

        // Pictures draw controls in another order than a real window, so they do not show what lies on top.
        static void TestLayout(Action<string, bool> yes)
        {
            Settings.Shortcuts = Settings.BySun = true;
            foreach (float scale in new[] { 1f, 1.5f })
                using (var engine = Fake(Screen("a", "DELL", true, 40), Screen("b", "LG", false), Screen("c", "TV", true, 10), Screen("d", "BENQ", true, 10), Screen("e", "ACER", true, 10), Screen("p", "Laptop", true, 50, true)))
                using (var hotkeys = new Hotkeys())
                using (var window = new SettingsWindow(engine, hotkeys, new Rectangle(0, 0, 4000, 4000), scale))
                {
                    window.Show();
                    for (int page = 0; page < SettingsWindow.Tabs.Length; page++)
                    {
                        window.Open(page);
                        var seen = All(window).Where(c => c.Visible).ToList();
                        var over = (from a in seen from b in seen where a.Parent == b.Parent && seen.IndexOf(a) < seen.IndexOf(b) && a.Bounds.IntersectsWith(b.Bounds) select a.GetType().Name + " \"" + a.Text + "\" " + a.Bounds + " and " + b.GetType().Name + " \"" + b.Text + "\" " + b.Bounds).ToList();
                        foreach (string pair in over) Console.WriteLine("overlap: " + pair);
                        yes("nothing overlaps on " + SettingsWindow.Tabs[page] + " at " + scale * 100, seen.Count > 10 && over.Count == 0);
                        var cut = seen.OfType<Words>().Where(w => TooLong(w)).ToList();
                        foreach (var w in cut) Console.WriteLine("cut off: " + w.Text);
                        yes("no line is cut off on " + SettingsWindow.Tabs[page] + " at " + scale * 100, cut.Count == 0);
                    }
                    window.Close();
                }
            Settings.Shortcuts = Settings.BySun = false;
        }

        static bool TooLong(Words w)
        {
            using (var g = w.CreateGraphics())
            {
                D.Quality(g);
                return g.MeasureString(w.Text, D.F(w.Strong ? "Segoe UI Semibold" : "Segoe UI", w.Px), 9999, StringFormat.GenericTypographic).Width > w.Width;
            }
        }

        static IEnumerable<Control> All(Control c) => c.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(All(x)));

        static void TestLevelBar(Action<string, bool> yes)
        {
            using (var form = new Form())
            using (var bar = new LevelBar { GameOpen = () => false })
            {
                form.Show();
                form.Activate();
                Application.DoEvents();
                IntPtr before = GetActiveWindow();
                foreach (var screen in System.Windows.Forms.Screen.AllScreens)
                {
                    bar.Show(40, screen.Bounds.Location);
                    Application.DoEvents();
                    GetWindowRect(bar.Handle, out Native.Rect at);
                    var box = Rectangle.FromLTRB(at.Left, at.Top, at.Right, at.Bottom);
                    yes("level bar is on the screen in use", IsWindowVisible(bar.Handle) && screen.WorkingArea.Contains(box));
                    const int layered = 0x80000, clickThrough = 0x20;
                    bool passes = ((int)GetWindowLongPtr(bar.Handle, -20) & (layered | clickThrough)) == (layered | clickThrough);
                    yes("clicks go through the level bar", passes && WindowFromPoint(new Point(box.X + box.Width / 2, box.Y + box.Height / 2)) != bar.Handle);
                }
                yes("level bar never takes focus", before == form.Handle && GetActiveWindow() == before && form.ContainsFocus);
                int style = (int)GetWindowLongPtr(bar.Handle, -20);
                yes("level bar stays out of the taskbar and alt tab", (style & 0x80) != 0 && (style & 0x40000) == 0);
                var watch = Stopwatch.StartNew();
                while (bar.Handle != IntPtr.Zero && watch.ElapsedMilliseconds < 3000) { Application.DoEvents(); Thread.Sleep(10); }
                yes("level bar goes away by itself", watch.ElapsedMilliseconds > 700 && watch.ElapsedMilliseconds < 2000);
                bar.GameOpen = () => true;
                bar.Show(40, Point.Empty);
                yes("level bar stays away from a game", bar.Handle == IntPtr.Zero);
            }
        }

        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Native.Rect r);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtr(IntPtr window, int which);

        static bool Free(Hotkeys probe, Hotkey keys)
        {
            bool was = RegisterHotKey(probe.Handle, 9, (uint)keys.Mods, (uint)keys.Key);
            if (was) UnregisterHotKey(probe.Handle, 9);
            return was;
        }

        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window, int id, uint mods, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);

        static int SelfTest()
        {
            bool good = true;
            using (var engine = new Engine())
            using (var done = new AutoResetEvent(false))
            {
                engine.Changed += () => done.Set();
                engine.Start();
                var watch = Stopwatch.StartNew();
                done.WaitOne(10000);
                Console.WriteLine("scan " + watch.ElapsedMilliseconds + "ms");
                foreach (var d in engine.Snapshot())
                {
                    if (!d.Ok) { Console.WriteLine(d.Name + " no control"); continue; }
                    int target = d.Value >= 90 ? d.Value - 10 : d.Value + 10;
                    for (int i = 1; i <= 10; i++) engine.Set(d.Id, d.Value + (target - d.Value) * i / 10);
                    int read = Reread(engine, done, d.Id);
                    engine.Set(d.Id, d.Value);
                    int back = Reread(engine, done, d.Id);
                    bool ok = read == target && back == d.Value;
                    good &= ok;
                    Console.WriteLine((ok ? "PASS " : "FAIL ") + d.Name + " was " + d.Value + " asked " + target + " read " + read + " restored " + back);
                }
            }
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
