using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Let There Be Light Setup")]
[assembly: AssemblyProduct("Let There Be Light")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace LetThereBeLight
{
    static class Setup
    {
        static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\LetThereBeLight");
        static readonly string Exe = Path.Combine(Folder, "LetThereBeLight.exe");

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Contains("/S"))
            {
                Install(!args.Contains("/NOSTARTUP"));
                if (!args.Contains("/NOLAUNCH")) Process.Start(Exe, "--tray");
                return 0;
            }
            Application.Run(new Window());
            return 0;
        }

        static void Install(bool startup)
        {
            foreach (var p in Process.GetProcessesByName("LetThereBeLight")) { p.Kill(); p.WaitForExit(3000); }
            Directory.CreateDirectory(Folder);
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("app"))
            using (var target = File.Create(Exe)) source.CopyTo(target);

            Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Let There Be Light.lnk"));
            using (var run = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                if (startup) run.SetValue("LetThereBeLight", "\"" + Exe + "\" --tray");
                else run.DeleteValue("LetThereBeLight", false);
            using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LetThereBeLight"))
            {
                k.SetValue("DisplayName", "Let There Be Light");
                k.SetValue("DisplayVersion", "1.0.0");
                k.SetValue("DisplayIcon", Exe);
                k.SetValue("InstallLocation", Folder);
                k.SetValue("UninstallString", "\"" + Exe + "\" --uninstall");
                k.SetValue("QuietUninstallString", "\"" + Exe + "\" --uninstall /S");
                k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        static void Shortcut(string path)
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(type);
            object link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
            link.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { Exe });
            link.GetType().InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Folder });
            link.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
        }

        sealed class Window : Form
        {
            readonly float s;
            readonly CheckBox startup;
            readonly Button go;
            string line = "A small brightness slider for every screen you have.";
            bool installed;

            public Window()
            {
                using (var g = CreateGraphics()) s = g.DpiX / 96f;
                Text = "Let There Be Light Setup";
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                AutoScaleMode = AutoScaleMode.None;
                ClientSize = new Size(P(440), P(290));
                FormBorderStyle = FormBorderStyle.FixedSingle;
                MaximizeBox = false;
                StartPosition = FormStartPosition.CenterScreen;
                DoubleBuffered = true;
                startup = new CheckBox { Text = "Start with Windows", Checked = true, AutoSize = true, ForeColor = Color.White, BackColor = Color.FromArgb(20, 23, 46), Font = new Font("Segoe UI", 10), Location = new Point(P(28), P(240)) };
                go = new Button { Text = "Install", FlatStyle = FlatStyle.Flat, BackColor = D.C(0xFFC163), ForeColor = D.C(0x2A1A10), Font = new Font("Segoe UI Semibold", 10), Size = new Size(P(120), P(38)), Location = new Point(P(292), P(230)), Cursor = Cursors.Hand };
                go.FlatAppearance.BorderSize = 0;
                go.Click += (o, e) => Go();
                Controls.Add(startup);
                Controls.Add(go);
                AcceptButton = go;
                ActiveControl = go;
            }

            int P(float v) => (int)Math.Round(v * s);

            void Go()
            {
                if (installed) { Process.Start(Exe); Close(); return; }
                try
                {
                    Install(startup.Checked);
                    installed = true;
                    line = "Installed. Look for the sun next to your clock.";
                    go.Text = "Open";
                    startup.Visible = false;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    line = "Could not install: " + e.Message;
                }
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                D.Quality(g);
                g.ScaleTransform(s, s);
                var sky = new RectangleF(0, 0, 440, 210);
                D.Grad(g, sky, 90, D.C(0x1B1B4F), D.C(0x7A3F86), D.C(0xF0785A), D.C(0xFFC98A));
                D.Halo(g, 340, 150, 130, Color.FromArgb(220, 255, 236, 180));
                D.Disc(g, 340, 150, 34, D.C(0xFFFBE6));
                using (var b = new SolidBrush(Color.FromArgb(20, 23, 46)))
                {
                    g.FillEllipse(b, -90, 172, 420, 160);
                    g.FillEllipse(b, 220, 184, 380, 140);
                    g.FillRectangle(b, 0, 210, 440, 90);
                }
                D.T(g, "Let There Be Light", D.F("Segoe UI Semibold", 28), Color.White, new RectangleF(28, 26, 390, 40));
                D.T(g, line, D.F("Segoe UI", 14), Color.White, new RectangleF(29, 68, 390, 24));
            }
        }
    }
}
