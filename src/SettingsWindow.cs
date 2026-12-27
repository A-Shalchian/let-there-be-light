using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LetThereBeLight
{
    static class Skin
    {
        public static bool Light;
        public static Color Back => Light ? D.C(0xF4F5F9) : D.C(0x15172A);
        public static Color Field => Light ? Color.White : D.C(0x21243D);
        public static Color Text => Light ? D.C(0x1A1D33) : D.C(0xF2F3FA);
        public static Color Dim => Light ? D.C(0x5A6080) : D.C(0xA0A6C6);
        public static Color Line => Light ? D.C(0xD5D9E6) : D.C(0x363A59);
        public static Color Accent => Light ? D.C(0xC2571A) : D.C(0xFFB95C);
        public static Color OnAccent => Light ? Color.White : D.C(0x2A1A10);
    }

    sealed class SettingsWindow : Form
    {
        const int Wide = 760, High = 670, Left0 = 28, PageTop = 60, PageHigh = 546;
        public static readonly string[] Tabs = { "Style", "Brightness" };
        readonly float s;
        readonly Engine engine;
        readonly List<Stepper> times = new List<Stepper>();
        readonly List<Panel> pages = new List<Panel>();
        Control into;

        public SettingsWindow(Engine engine, Rectangle area, float scale)
        {
            this.engine = engine;
            s = scale;
            Text = "Let There Be Light settings";
            AppIcon.Use(this);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            DoubleBuffered = true;
            Build();
            int chrome = Height - ClientSize.Height, high = Math.Min(P(High), area.Height - chrome - P(16));
            AutoScroll = high < P(High);
            ClientSize = new Size(P(Wide) + (AutoScroll ? SystemInformation.VerticalScrollBarWidth : 0), high);
            Location = new Point(area.X + (area.Width - Width) / 2, area.Y + (area.Height - Height) / 2);
            Reskin();
            Settings.Changed += Reskin;
        }

        int P(float v) => (int)Math.Round(v * s);
        Rectangle R(float x, float y, float w, float h) => new Rectangle(P(x), P(y), P(w), P(h));

        void Build()
        {
            into = this;
            var bar = Group(Left0, 16, Tabs.Length * 112, 34);
            for (int i = 0; i < Tabs.Length; i++)
            {
                var page = Group(0, PageTop, Wide, PageHigh);
                page.Visible = i == 0;
                pages.Add(page);
                var tab = new Segment { Text = Tabs[i], Bounds = R(i * 112, 0, 112, 34), Checked = i == 0, Px = P(13) };
                tab.CheckedChanged += (o, e) => page.Visible = tab.Checked;
                bar.Controls.Add(tab);
            }
            into = pages[0];
            LookPage();
            into = pages[1];
            BrightnessPage();
            into = this;
            Footer();
        }

        void LookPage()
        {
            Heading("Theme", 8);
            var themes = Group(Left0, 38, 706, 348);
            for (int i = 0; i < Designs.All.Length; i++)
            {
                var d = Designs.All[i];
                var card = new ThemeCard(d, s) { Bounds = R(i % 3 * 240, i / 3 * 180, 226, 168), Checked = Settings.Theme == d.Name };
                card.CheckedChanged += (o, e) => { if (card.Checked) Settings.Theme = d.Name; };
                themes.Controls.Add(card);
            }

            Row("Look", "Auto follows the Windows light or dark setting.", 404, 440);
            var looks = Group(494, 406, 240, 34);
            string[] names = { "Auto", "Light", "Dark" };
            for (int i = 0; i < 3; i++)
            {
                string key = names[i].ToLowerInvariant();
                var pick = new Segment { Text = names[i], Bounds = R(i * 80, 0, 80, 34), Checked = Settings.Look == key, Px = P(13) };
                pick.CheckedChanged += (o, e) => { if (pick.Checked) Settings.Look = key; };
                looks.Controls.Add(pick);
            }

            Heading("Tray icon", 460);
            var icons = Group(Left0 - 4, 490, 712, 44);
            for (int i = 0; i < Logos.All.Length; i++)
            {
                var logo = Logos.All[i];
                var pick = new IconPick(logo) { Bounds = R(i * 44.4f, 0, 42, 42), Checked = Settings.Icon == logo.Name };
                pick.CheckedChanged += (o, e) => { if (pick.Checked) Settings.Icon = logo.Name; };
                icons.Controls.Add(pick);
            }
        }

        void BrightnessPage()
        {
            Row("Auto brightness", "Fades between a day level and a night level. Move a slider any time and it remembers.", 8);
            var auto = new Switch { AccessibleName = "Auto brightness", Bounds = R(690, 14, 44, 24), Checked = Settings.Auto };
            auto.CheckedChanged += (o, e) => { Settings.Auto = auto.Checked; foreach (var t in times) t.Enabled = auto.Checked; };
            into.Controls.Add(auto);
            Time("Day starts", Left0, 58, Settings.Day, v => Settings.Day = v);
            Time("Night starts", 280, 58, Settings.Night, v => Settings.Night = v);
        }

        void Footer()
        {
            Heading("Start with Windows", 624, 160);
            var login = new Switch { AccessibleName = "Start with Windows", Bounds = R(200, 624, 44, 24), Checked = Settings.AtLogin };
            login.CheckedChanged += (o, e) => Settings.AtLogin = login.Checked;
            Controls.Add(login);

            var find = new Push { Text = "Find screens again", Bounds = R(446, 620, 158, 32), Px = P(13) };
            find.Click += (o, e) => engine.Search();
            var quit = new Push { Text = "Quit the app", Bounds = R(616, 620, 118, 32), Px = P(13) };
            quit.Click += (o, e) => Application.Exit();
            Controls.Add(find);
            Controls.Add(quit);
        }

        Panel Group(float x, float y, float w, float h)
        {
            var p = new Panel { Bounds = R(x, y, w, h) };
            into.Controls.Add(p);
            return p;
        }

        void Heading(string text, float y, float room = 400) => into.Controls.Add(new Words { Text = text, Px = P(16), Strong = true, Bounds = R(Left0, y, room, 24) });

        void Row(string text, string note, float y, float room = 640)
        {
            Heading(text, y);
            if (note != null) into.Controls.Add(new Words { Text = note, Px = P(12), Bounds = R(Left0, y + 23, room, 18) });
        }

        void Time(string label, float x, float y, int minutes, Action<int> set)
        {
            into.Controls.Add(new Words { Text = label, Px = P(13), Bounds = R(x, y + 6, 84, 20) });
            var step = new Stepper { AccessibleName = label, Bounds = R(x + 84, y, 140, 32), Px = P(13), Minutes = minutes, Enabled = Settings.Auto };
            step.Moved += set;
            times.Add(step);
            into.Controls.Add(step);
        }

        public void Open(int page) => ((RadioButton)Controls[0].Controls[page]).Checked = true;

        void Reskin()
        {
            Skin.Light = Settings.Light;
            BackColor = Skin.Back;
            int dark = Skin.Light ? 0 : 1;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            Repaint(this);
        }

        static void Repaint(Control c)
        {
            c.Invalidate();
            foreach (Control child in c.Controls) Repaint(child);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            base.OnKeyDown(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Settings.Changed -= Reskin;
            base.OnFormClosed(e);
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
    }

    sealed class Words : Label
    {
        public int Px;
        public bool Strong;

        protected override void OnPaint(PaintEventArgs e)
        {
            D.Quality(e.Graphics);
            D.T(e.Graphics, Text, D.F(Strong ? "Segoe UI Semibold" : "Segoe UI", Px), Strong ? Skin.Text : Skin.Dim, ClientRectangle);
        }
    }

    abstract class Pick : RadioButton
    {
        protected bool Over;

        protected Pick()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { Over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Over = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Skin.Back);
            D.Quality(e.Graphics);
            Draw(e.Graphics, new RectangleF(1.5f, 1.5f, Width - 3, Height - 3));
        }

        protected void Ring(Graphics g, RectangleF r, float radius)
        {
            var c = Checked ? Skin.Accent : Focused && ShowFocusCues ? Skin.Text : Over ? Skin.Dim : Skin.Line;
            D.Stroke(g, r, radius, c, Checked ? 2.4f : 1.2f);
        }

        protected abstract void Draw(Graphics g, RectangleF r);
    }

    sealed class ThemeCard : Pick
    {
        static readonly Item[] sample =
        {
            new Item { Name = "All", Kind = Kind.All, Shown = 58 },
            new Item { Name = "Laptop", Kind = Kind.Laptop, Shown = 82 },
            new Item { Name = "Monitor", Kind = Kind.Monitor, Shown = 34 }
        };

        readonly Design design;
        readonly float s;
        Bitmap preview;
        bool previewLight;

        public ThemeCard(Design design, float s)
        {
            this.design = design;
            this.s = s;
            AccessibleName = Text = design.Name;
        }

        protected override void Draw(Graphics g, RectangleF r)
        {
            D.Fill(g, r, 10 * s, Skin.Field);
            if (preview == null || previewLight != design.Light)
            {
                preview?.Dispose();
                previewLight = design.Light;
                var size = design.Measure(3);
                float fit = Math.Min((r.Width - 24 * s) / size.Width, (r.Height - 42 * s) / size.Height);
                preview = Painter.Render(design, sample, fit, -1, Settings.Auto, "");
            }
            g.DrawImageUnscaled(preview, (int)(r.X + (r.Width - preview.Width) / 2), (int)(r.Y + (r.Height - 26 * s - preview.Height) / 2 + 2 * s));
            D.T(g, design.Name, D.F(Checked ? "Segoe UI Semibold" : "Segoe UI", 13 * s), Checked ? Skin.Accent : Skin.Text, new RectangleF(r.X, r.Bottom - 27 * s, r.Width, 20 * s), 0);
            Ring(g, r, 10 * s);
        }

        protected override void Dispose(bool disposing)
        {
            preview?.Dispose();
            base.Dispose(disposing);
        }
    }

    sealed class Segment : Pick
    {
        public int Px;

        protected override void Draw(Graphics g, RectangleF r)
        {
            D.Fill(g, r, 7, Checked ? Skin.Accent : Skin.Field);
            Ring(g, r, 7);
            D.T(g, Text, D.F("Segoe UI Semibold", Px), Checked ? Skin.OnAccent : Skin.Text, r, 0);
        }
    }

    sealed class IconPick : Pick
    {
        readonly Logo logo;
        static readonly ToolTip tip = new ToolTip();

        public IconPick(Logo logo)
        {
            this.logo = logo;
            AccessibleName = logo.Name;
            tip.SetToolTip(this, logo.Name);
        }

        protected override void Draw(Graphics g, RectangleF r)
        {
            D.Fill(g, r, 8, Skin.Field);
            Ring(g, r, 8);
            int size = (int)Math.Round(r.Width * 0.27f) * 2;
            using (var glyph = logo.Glyph(size, Checked ? Skin.Accent : Skin.Text))
                g.DrawImage(glyph, new Rectangle((int)(r.X + (r.Width - size) / 2), (int)(r.Y + (r.Height - size) / 2), size, size));
        }
    }

    sealed class Switch : CheckBox
    {
        public Switch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Skin.Back);
            D.Quality(g);
            var r = new RectangleF(1.5f, 1.5f, Width - 3, Height - 3);
            D.Fill(g, r, r.Height / 2, Checked ? Skin.Accent : Skin.Field);
            D.Stroke(g, r, r.Height / 2, Focused && ShowFocusCues ? Skin.Text : Checked ? Skin.Accent : Skin.Dim, 1.3f);
            D.Disc(g, Checked ? r.Right - r.Height / 2 : r.X + r.Height / 2, r.Y + r.Height / 2, r.Height * 0.3f, Checked ? Skin.OnAccent : Skin.Dim);
        }
    }

    sealed class Push : Button
    {
        public int Px;
        bool over;

        public Push()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Skin.Back);
            D.Quality(e.Graphics);
            var r = new RectangleF(1.5f, 1.5f, Width - 3, Height - 3);
            D.Fill(e.Graphics, r, 7, Skin.Field);
            D.Stroke(e.Graphics, r, 7, Focused && ShowFocusCues ? Skin.Text : over ? Skin.Dim : Skin.Line, 1.2f);
            D.T(e.Graphics, Text, D.F("Segoe UI", Px), Skin.Text, r, 0);
        }
    }

    sealed class Stepper : Control
    {
        public int Px;
        public int Minutes;
        public event Action<int> Moved;

        public Stepper()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.SpinButton;
        }

        string Shown => DateTime.Today.AddMinutes(Minutes).ToShortTimeString();

        void Step(int by)
        {
            Minutes = (Minutes + by + 1440) % 1440;
            AccessibleDescription = Shown;
            Invalidate();
            Moved?.Invoke(Minutes);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            Step(e.X < Width / 2 ? -30 : 30);
        }

        protected override bool IsInputKey(Keys key) => key == Keys.Left || key == Keys.Right || base.IsInputKey(key);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Step(-30);
            else if (e.KeyCode == Keys.Right) Step(30);
            else base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Skin.Back);
            D.Quality(g);
            var c = Enabled ? Skin.Text : D.Mix(Skin.Dim, Skin.Back, 0.45f);
            var r = new RectangleF(1.5f, 1.5f, Width - 3, Height - 3);
            D.Fill(g, r, 7, Skin.Field);
            D.Stroke(g, r, 7, Focused ? Skin.Dim : Skin.Line, 1.2f);
            D.T(g, Shown, D.F("Segoe UI", Px), c, r, 0);
            float y = Height / 2f, a = Height * 0.13f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side < 0 ? Height * 0.5f : Width - Height * 0.5f;
                D.Line(g, c, 1.6f, x - side * a * 0.5f, y - a, x + side * a * 0.5f, y, true);
                D.Line(g, c, 1.6f, x + side * a * 0.5f, y, x - side * a * 0.5f, y + a, true);
            }
        }
    }
}
