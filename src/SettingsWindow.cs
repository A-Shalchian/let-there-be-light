using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace LetThereBeLight
{
    static class Skin
    {
        public static bool Light, Contrast;
        public static Color Back => Contrast ? SystemColors.Window : Light ? D.C(0xF4F5F9) : D.C(0x15172A);
        public static Color Field => Contrast ? SystemColors.Window : Light ? Color.White : D.C(0x21243D);
        public static Color Text => Contrast ? SystemColors.WindowText : Light ? D.C(0x1A1D33) : D.C(0xF2F3FA);
        public static Color Dim => Contrast ? SystemColors.WindowText : Light ? D.C(0x5A6080) : D.C(0xA0A6C6);
        public static Color Line => Contrast ? SystemColors.WindowText : Light ? D.C(0xD5D9E6) : D.C(0x363A59);
        public static Color Accent => Contrast ? SystemColors.Highlight : Light ? D.C(0xC2571A) : D.C(0xFFB95C);
        public static Color OnAccent => Contrast ? SystemColors.HighlightText : Light ? Color.White : D.C(0x2A1A10);
        public static Color Mark => Contrast ? SystemColors.WindowText : Accent;
        public static Color Off => Contrast ? SystemColors.GrayText : D.Mix(Dim, Back, 0.45f);
        public static Color OffField => Contrast ? SystemColors.Window : D.Mix(Dim, Back, 0.8f);
        public static Color Focused(Color usual) => Contrast ? SystemColors.Highlight : usual;

        public static void Wear()
        {
            Light = Settings.Light;
            Contrast = Settings.Contrast;
        }
    }

    sealed class SettingsWindow : Form
    {
        const int Wide = 760, High = 670, Left0 = 28, PageTop = 60, PageHigh = 546;
        public static readonly string[] Tabs = { "Style", "Brightness", "Screens" };
        public const int BrightnessPage = 1, ScreensPage = 2;
        readonly float s;
        readonly Engine engine;
        readonly Hotkeys hotkeys;
        readonly List<KeyField> fields = new List<KeyField>();
        readonly List<Words> troubles = new List<Words>();
        readonly List<Stepper> times = new List<Stepper>();
        readonly List<Panel> pages = new List<Panel>();
        readonly List<ScreenRow> rows = new List<ScreenRow>();
        readonly List<Words[]> causes = new List<Words[]>();
        static readonly string[,] usual =
        {
            { "DDC/CI is off", "Turn it on in the monitor's own menu, with the buttons on the monitor." },
            { "HDR is on", "Many monitors lock their brightness in HDR. Turn HDR off in Windows display settings." },
            { "DisplayLink dock", "Most of these docks do not pass brightness on. Plug the screen straight into the PC." },
            { "Graphics driver", "Install the newest driver for your graphics card, then restart the PC." },
            { "Laptop screen", "It has no DDC/CI and no menu. Install the graphics driver from the laptop maker, then restart." }
        };
        static readonly string[,] unsure =
        {
            { "Cable or adapter", "Some adapters and docks drop the DDC/CI signal. Plug the screen straight into the PC." },
            { "Graphics driver", "Install the newest driver for your graphics card, then restart the PC." }
        };
        bool building, copying;
        Switch autoSwitch;
        Segment byClock, bySun;
        CityBox city;
        Words closest, waitsText;
        Switch waits;
        Stepper waitsUntil;
        Panel list;
        Words none;
        Control into;

        public SettingsWindow(Engine engine, Hotkeys hotkeys, Rectangle area, float scale)
        {
            this.engine = engine;
            this.hotkeys = hotkeys;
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
            hotkeys.Changed += ShowTrouble;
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
            BuildStyle();
            into = pages[BrightnessPage];
            BuildBrightness();
            into = pages[ScreensPage];
            BuildScreens();
            into = this;
            Footer();
        }

        void BuildStyle()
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

            Row("Look", "Auto follows the Windows light or dark setting.", 398, 440);
            var looks = Group(494, 400, 240, 34);
            string[] names = { "Auto", "Light", "Dark" };
            for (int i = 0; i < 3; i++)
            {
                string key = names[i].ToLowerInvariant();
                var pick = new Segment { Text = names[i], Bounds = R(i * 80, 0, 80, 34), Checked = Settings.Look == key, Px = P(13) };
                pick.CheckedChanged += (o, e) => { if (pick.Checked) Settings.Look = key; };
                looks.Controls.Add(pick);
            }

            Row("Tray icon", Pin.Able ? "Keep the icon next to the clock." : "In Windows 10, drag the icon out from behind the arrow.", 448);
            var pin = new Switch { AccessibleName = "Keep the icon next to the clock", Bounds = R(690, 454, 44, 24), Checked = Pin.State(Application.ExecutablePath) == 1, Visible = Pin.Able };
            pin.CheckedChanged += (o, e) => Pin.WhenReady(Application.ExecutablePath, pin.Checked);
            into.Controls.Add(pin);
            var icons = Group(Left0 - 4, 500, 712, 44);
            for (int i = 0; i < Logos.All.Length; i++)
            {
                var logo = Logos.All[i];
                var pick = new IconPick(logo) { Bounds = R(i * 44.4f, 0, 42, 42), Checked = Settings.Icon == logo.Name };
                pick.CheckedChanged += (o, e) => { if (pick.Checked) Settings.Icon = logo.Name; };
                icons.Controls.Add(pick);
            }
        }

        void BuildBrightness()
        {
            Row("Auto brightness", "Fades between a day level and a night level. Move a slider any time and it remembers.", 8);
            var auto = new Switch { AccessibleName = "Auto brightness", Bounds = R(690, 14, 44, 24), Checked = Settings.Auto };
            auto.CheckedChanged += (o, e) => Settings.Auto = auto.Checked;
            into.Controls.Add(auto);
            autoSwitch = auto;

            var ways = Group(Left0, 58, 290, 34);
            byClock = new Segment { Text = "Set times", Bounds = R(0, 0, 110, 34), Px = P(13) };
            bySun = new Segment { Text = "Sunrise and sunset", Bounds = R(110, 0, 180, 34), Px = P(13) };
            bySun.CheckedChanged += (o, e) => { if (bySun.Checked != Settings.BySun) Settings.BySun = bySun.Checked; };
            ways.Controls.Add(byClock);
            ways.Controls.Add(bySun);
            city = new CityBox { AccessibleName = "Closest city", Bounds = R(Left0 + 304, 59, 260, 32), Font = D.F("Segoe UI", P(13)), ItemHeight = P(26), DropDownHeight = P(26) * 12 + 2 };
            city.Picked += c => Settings.City = c;
            into.Controls.Add(city);
            closest = new Words { Text = "Pick the closest city.", Px = P(12), Bounds = R(Left0 + 576, 66, 130, 18) };
            into.Controls.Add(closest);
            Time("Day starts", Left0, 102, v => Settings.Day = v);
            Time("Night starts", 280, 102, v => Settings.Night = v);
            waitsText = new Words { Text = "Night never starts before", Px = P(13), Bounds = R(Left0, 150, 164, 20) };
            into.Controls.Add(waitsText);
            waits = new Switch { AccessibleName = waitsText.Text, Bounds = R(690, 148, 44, 24) };
            waits.CheckedChanged += (o, e) => { if (waits.Checked != Settings.NightWaits) Settings.NightWaits = waits.Checked; };
            into.Controls.Add(waits);
            waitsUntil = new Stepper { AccessibleName = "Earliest start of the night", Bounds = R(Left0 + 168, 144, 140, 32), Px = P(13), Say = Clock };
            waitsUntil.Moved += v => Settings.NightFrom = v;
            into.Controls.Add(waitsUntil);
            ShowTimes();

            Row("Keyboard shortcuts", "Change every screen from any app. Click a box, then press the keys you want.", 210);
            var on = new Switch { AccessibleName = "Keyboard shortcuts", Bounds = R(690, 216, 44, 24), Checked = Settings.Shortcuts };
            on.CheckedChanged += (o, e) => { Settings.Shortcuts = on.Checked; foreach (var f in fields) f.Enabled = on.Checked; };
            into.Controls.Add(on);
            for (int i = 0; i < Hotkeys.Names.Length; i++)
            {
                float x = Left0 + i % 2 * 336, y = 260 + i / 2 * 58;
                into.Controls.Add(new Words { Text = Hotkeys.Names[i], Px = P(13), Bounds = R(x, y + 6, 66, 20) });
                var field = new KeyField(hotkeys, i) { Bounds = R(x + 66, y, 230, 32), Px = P(13), Enabled = Settings.Shortcuts };
                var trouble = new Words { Alert = true, Px = P(12), Bounds = R(x + 66, y + 36, 264, 18) };
                fields.Add(field);
                troubles.Add(trouble);
                into.Controls.Add(field);
                into.Controls.Add(trouble);
            }
            into.Controls.Add(new Words { Text = "Opens and closes the sliders. Press Delete in the box for no keys.", Px = P(12), Bounds = R(Left0 + 336, 325, 370, 18) });
            ShowTrouble();

            Option("Brightness keys move every screen", "The brightness keys on a laptop change your monitors by the same amount.", 396, Settings.BrightnessKeys, v => Settings.BrightnessKeys = v);
            Option("Put levels back after sleep", "For screens that lose their level after sleep, a cable change or charging. Auto brightness does this too.", 460, Settings.PutBack, v => Settings.PutBack = v);
        }

        static string Clock(int minutes) => DateTime.Today.AddMinutes(minutes).ToShortTimeString();

        void ShowTimes()
        {
            const int light = -1, dark = -2;
            bool on = Settings.Auto, sun = Settings.BySun;
            autoSwitch.Checked = on;
            (sun ? bySun : byClock).Checked = true;
            byClock.Enabled = bySun.Enabled = city.Enabled = on;
            city.Visible = closest.Visible = sun;
            if (sun && !city.DroppedDown) city.Show(Settings.City);
            var today = sun ? Sun.Chosen(DateTime.Today) : new SunTimes { Rise = Settings.Day, Set = Settings.Night };
            int always = today.AlwaysUp ? light : today.AlwaysDown ? dark : 0;
            times[0].Say = v => v == light ? "Light all day" : v == dark ? "Dark all day" : Clock(v);
            times[1].Say = times[0].Say;
            times[0].Fill(always != 0 ? always : today.Rise, 0, 1439);
            times[1].Fill(always != 0 ? always : today.Set, 0, 1439);
            foreach (var t in times) t.Enabled = on && !sun;
            waitsText.Visible = waits.Visible = waitsUntil.Visible = sun;
            waits.Checked = Settings.NightWaits;
            waits.Enabled = on;
            waitsUntil.Fill(Settings.NightFrom, Settings.EarliestNight, Settings.LatestNight);
            waitsUntil.Enabled = on && waits.Checked;
        }

        void Option(string title, string note, float y, bool on, Action<bool> set)
        {
            Row(title, note, y);
            var option = new Switch { AccessibleName = title, Bounds = R(690, y + 6, 44, 24), Checked = on };
            option.CheckedChanged += (o, e) => set(option.Checked);
            into.Controls.Add(option);
        }

        void BuildScreens()
        {
            Row("Your screens", "Rename, limit or hide a screen.", 8, 290);
            into.Controls.Add(new Words { Text = "Lowest", Px = P(12), Bounds = R(Left0 + 304, 38, 100, 18) });
            into.Controls.Add(new Words { Text = "Highest", Px = P(12), Bounds = R(Left0 + 454, 38, 100, 18) });
            into.Controls.Add(new Words { Text = "Show", Px = P(12), Bounds = R(694, 38, 40, 18) });
            list = Group(Left0, 58, 720, 224);
            list.Width = P(706) + SystemInformation.VerticalScrollBarWidth;
            list.AutoScroll = true;
            none = new Words { Text = "No screens found yet", Px = P(13), Bounds = R(0, 8, 400, 20) };
            list.Controls.Add(none);

            Row("If a screen does not answer", "A PC sets the brightness of a monitor through a feature called DDC/CI. These are the usual problems.", 292);
            for (int i = 0; i < usual.GetLength(0); i++)
            {
                float y = 342 + i * 26;
                var what = new Words { Strong = true, Px = P(13), Bounds = R(Left0, y, 136, 20) };
                var help = new Words { Px = P(13), Bounds = R(Left0 + 136, y, 574, 20) };
                into.Controls.Add(what);
                into.Controls.Add(help);
                causes.Add(new[] { what, help });
            }

            var find = new Push { Text = "Find screens again", Bounds = R(Left0, 484, 158, 32), Px = P(13) };
            find.Click += (o, e) => engine.Search();
            into.Controls.Add(find);
            var copy = new Push { Text = "Copy report", Bounds = R(Left0 + 170, 484, 130, 32), Px = P(13) };
            copy.Click += (o, e) => CopyReport(copy);
            into.Controls.Add(copy);
            into.Controls.Add(new Words { Text = "Your screens, graphics driver, Windows and last crashes. Nothing is sent.", Px = P(12), Bounds = R(Left0 + 314, 491, 396, 18) });
            ShowScreens();
        }

        void CopyReport(Push button)
        {
            if (copying) return;
            copying = true;
            button.Text = "Copying";
            var screens = Screens.List(engine);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string text = Report.Make(screens);
                try { BeginInvoke(new Action(() => { button.Text = Copy(text) ? "Copied" : "Try again"; copying = false; })); }
                catch (InvalidOperationException) { }
            });
        }

        static bool Copy(string text)
        {
            try { Clipboard.SetDataObject(text, true, 5, 100); return true; }
            catch (ExternalException) { return false; }
        }

        // Removing a row that is being typed in saves its name, and saving calls this again.
        public void ShowScreens()
        {
            if (building) return;
            var screens = Screens.List(engine);
            if (!rows.Select(r => r.Id).SequenceEqual(screens.Select(d => d.Id)))
            {
                building = true;
                foreach (var r in rows) r.Dispose();
                building = false;
                rows.Clear();
                list.AutoScrollPosition = Point.Empty;
                for (int i = 0; i < screens.Count; i++)
                {
                    var row = new ScreenRow(engine, screens[i].Id, s) { Bounds = R(0, i * 56, 706, 56) };
                    rows.Add(row);
                    list.Controls.Add(row);
                }
                none.Visible = rows.Count == 0;
            }
            for (int i = 0; i < rows.Count; i++) rows[i].Fill(screens[i]);
            ShowCauses(screens.Where(d => !d.Ok && !d.Skipped && !Settings.Hidden(d.Id)).ToList());
        }

        void ShowCauses(List<Display> missing)
        {
            var lines = missing.Select(d => new[] { Screens.NameOf(d), Reason.Of(d.Why).Fix }).ToList();
            var others = missing.Count == 0 ? usual : missing.Any(d => d.Why == Why.Unknown) ? unsure : new string[0, 2];
            for (int i = 0; i < others.GetLength(0); i++) lines.Add(new[] { others[i, 0], others[i, 1] });
            for (int i = 0; i < causes.Count; i++)
                for (int k = 0; k < 2; k++) causes[i][k].Text = i < lines.Count ? lines[i][k] : "";
        }

        void Footer()
        {
            Heading("Start with Windows", 624, 160);
            var login = new Switch { AccessibleName = "Start with Windows", Bounds = R(200, 624, 44, 24), Checked = Settings.AtLogin };
            login.CheckedChanged += (o, e) => Settings.AtLogin = login.Checked;
            Controls.Add(login);

            var quit = new Push { Text = "Quit the app", Bounds = R(616, 620, 118, 32), Px = P(13) };
            quit.Click += (o, e) => Application.Exit();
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
            if (note != null) into.Controls.Add(new Words { Text = note, Px = P(12), Bounds = R(Left0, y + 24, room, 18) });
        }

        void Time(string label, float x, float y, Action<int> set)
        {
            into.Controls.Add(new Words { Text = label, Px = P(13), Bounds = R(x, y + 6, 84, 20) });
            var step = new Stepper { AccessibleName = label, Bounds = R(x + 84, y, 140, 32), Px = P(13), Around = true };
            step.Moved += set;
            times.Add(step);
            into.Controls.Add(step);
        }

        void ShowTrouble()
        {
            for (int i = 0; i < troubles.Count; i++)
            {
                troubles[i].Text = hotkeys.Trouble(i);
                fields[i].Explain(troubles[i].Text);
            }
        }

        public void Open(int page)
        {
            var tab = (RadioButton)Controls[0].Controls[page];
            tab.Checked = true;
            tab.Select();
        }

        void Reskin()
        {
            Skin.Wear();
            BackColor = Skin.Back;
            int dark = Skin.Light || Skin.Contrast ? 0 : 1;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            ShowScreens();
            ShowTimes();
            city.Reskin();
            Repaint(this);
        }

        static void Repaint(Control c)
        {
            c.Invalidate();
            foreach (Control child in c.Controls) Repaint(child);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && !city.DroppedDown && !rows.Any(r => r.Undo())) Close();
            base.OnKeyDown(e);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            foreach (var r in rows) r.Save();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Settings.Changed -= Reskin;
            hotkeys.Changed -= ShowTrouble;
            hotkeys.Pause(false);
            base.OnFormClosed(e);
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
    }

    sealed class Words : Label
    {
        public int Px;
        public bool Strong, Alert;

        protected override void OnPaint(PaintEventArgs e)
        {
            D.Quality(e.Graphics);
            D.T(e.Graphics, Text, D.F(Strong ? "Segoe UI Semibold" : "Segoe UI", Px), Alert ? Skin.Mark : Strong ? Skin.Text : Skin.Dim, ClientRectangle);
        }
    }

    sealed class ScreenRow : Panel
    {
        public readonly string Id;
        readonly float s;
        readonly NameBox name;
        readonly Words status;
        readonly Switch show;
        readonly Stepper low, high;
        Kind kind;
        string own;

        public ScreenRow(Engine engine, string id, float s)
        {
            Id = id;
            this.s = s;
            DoubleBuffered = true;
            name = new NameBox(P(14)) { Bounds = new Rectangle(P(34), P(4), P(230), P(32)) };
            name.Renamed += text => Settings.Rename(Id, text == own ? "" : text);
            status = new Words { Px = P(12), Bounds = new Rectangle(P(44), P(36), P(220), P(18)) };
            Controls.Add(name);
            Controls.Add(status);
            low = Limit(300);
            high = Limit(450);
            Action limit = () =>
            {
                var to = new Limits(low.Value, high.Value);
                engine.Limit(Id, to, !Settings.Hidden(Id));
                Settings.SetLimits(Id, to);
            };
            low.Moved += _ => limit();
            high.Moved += _ => limit();
            show = new Switch { Bounds = new Rectangle(P(662), P(8), P(44), P(24)) };
            show.CheckedChanged += (o, e) => { if (show.Checked == Settings.Hidden(Id)) Settings.Hide(Id, !show.Checked); };
            Controls.Add(show);
        }

        int P(float v) => (int)Math.Round(v * s);

        Stepper Limit(float x)
        {
            var step = new Stepper { By = 5, Px = P(13), Say = v => v + "%", Bounds = new Rectangle(P(x), P(4), P(130), P(32)) };
            Controls.Add(step);
            return step;
        }

        public void Fill(Display d)
        {
            var limits = Settings.Limits(Id);
            low.Fill(limits.Low, 0, limits.High - Limits.Gap);
            high.Fill(limits.High, limits.Low + Limits.Gap, 100);
            low.AccessibleName = "Lowest level of " + Screens.NameOf(d);
            high.AccessibleName = "Highest level of " + Screens.NameOf(d);
            kind = d.Internal ? Kind.Laptop : Kind.Monitor;
            own = d.Name;
            name.Fill(Screens.NameOf(d), "Name of " + own);
            bool hidden = Settings.Hidden(Id);
            show.AccessibleName = "Show " + Screens.NameOf(d);
            show.Checked = !hidden;
            status.Alert = !d.Ok && !d.Skipped && !hidden;
            status.Text = hidden ? "Hidden" : d.Ok ? d.Value + "%" : d.Skipped ? "Looking for it" : Reason.Of(d.Why).Short;
            Invalidate(true);
        }

        public bool Undo() => name.Undo();
        public void Save() => name.Save();

        protected override void OnPaint(PaintEventArgs e)
        {
            D.Quality(e.Graphics);
            D.Glyph(e.Graphics, kind, 12 * s, 20 * s, 20 * s, Skin.Text);
        }
    }

    sealed class NameBox : Control
    {
        readonly TextBox box;
        string shown = "";
        public event Action<string> Renamed;

        public NameBox(int px)
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            TabStop = false;
            box = new TextBox { BorderStyle = BorderStyle.None, MaxLength = Screens.LongestName, Font = D.F("Segoe UI", px) };
            box.GotFocus += (s, e) => Invalidate();
            box.LostFocus += (s, e) => { Save(); Invalidate(); };
            box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Save(); box.SelectAll(); } };
            Controls.Add(box);
        }

        public void Fill(string name, string label)
        {
            bool typing = box.Text != shown;
            shown = name;
            if (!typing) box.Text = name;
            box.AccessibleName = label;
            box.BackColor = Skin.Field;
            box.ForeColor = Skin.Text;
        }

        public void Save()
        {
            string typed = box.Text;
            if (typed == shown) return;
            box.Text = shown;
            Renamed?.Invoke(typed);
        }

        public bool Undo()
        {
            if (box.Text == shown) return false;
            box.Text = shown;
            box.SelectAll();
            return true;
        }

        protected override void OnMouseDown(MouseEventArgs e) => box.Focus();

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int inset = Height / 3;
            box.SetBounds(inset, (Height - box.Height) / 2, Width - inset * 2, box.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Skin.Back);
            D.Quality(e.Graphics);
            var r = new RectangleF(1.5f, 1.5f, Width - 3, Height - 3);
            D.Fill(e.Graphics, r, 7, Skin.Field);
            D.Stroke(e.Graphics, r, 7, box.Focused ? Skin.Accent : Skin.Line, box.Focused ? 2 : 1.2f);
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
            var c = Checked ? Skin.Accent : Focused && ShowFocusCues ? Skin.Focused(Skin.Text) : Over ? Skin.Dim : Skin.Line;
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
            D.T(g, design.Name, D.F(Checked ? "Segoe UI Semibold" : "Segoe UI", 13 * s), Checked ? Skin.Mark : Skin.Text, new RectangleF(r.X, r.Bottom - 27 * s, r.Width, 20 * s), 0);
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
            var off = Skin.Off;
            D.Fill(g, r, 7, !Checked ? Skin.Field : Enabled ? Skin.Accent : Skin.OffField);
            if (Enabled) Ring(g, r, 7); else D.Stroke(g, r, 7, Skin.Line, Checked && Skin.Contrast ? 2.4f : 1.2f);
            D.T(g, Text, D.F("Segoe UI Semibold", Px), !Enabled ? off : Checked ? Skin.OnAccent : Skin.Text, r, 0);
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
            using (var glyph = logo.Glyph(size, Checked ? Skin.Mark : Skin.Text))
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
            D.Stroke(g, r, r.Height / 2, Focused && ShowFocusCues ? (Checked ? Skin.Text : Skin.Focused(Skin.Text)) : Checked ? Skin.Accent : Skin.Dim, Skin.Contrast && Focused && ShowFocusCues ? 2.4f : 1.3f);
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
            D.Stroke(e.Graphics, r, 7, Focused && ShowFocusCues ? Skin.Focused(Skin.Text) : over ? Skin.Dim : Skin.Line, Skin.Contrast && (over || Focused && ShowFocusCues) ? 2.4f : 1.2f);
            D.T(e.Graphics, Text, D.F("Segoe UI", Px), Skin.Text, r, 0);
        }
    }

    sealed class CityBox : ComboBox
    {
        public event Action<City> Picked;
        readonly System.Windows.Forms.Timer pause = new System.Windows.Forms.Timer { Interval = 700 };
        string typed = "";
        City kept;
        bool chosen;
        readonly System.Diagnostics.Stopwatch sinceKey = System.Diagnostics.Stopwatch.StartNew();

        public CityBox()
        {
            pause.Tick += (s, e) => Report();
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            Cursor = Cursors.Hand;
            Items.AddRange(Cities.All.OrderBy(c => c.ToString(), StringComparer.Ordinal).ToArray());
        }

        public void Show(City city)
        {
            kept = city;
            SelectedItem = city;
        }

        public void Reskin()
        {
            BackColor = Skin.Field;
            ForeColor = Skin.Text;
            if (!IsHandleCreated) return;
            var info = new Info { Size = Marshal.SizeOf(typeof(Info)) };
            if (GetComboBoxInfo(Handle, ref info)) SetWindowTheme(info.List, Skin.Light || Skin.Contrast ? "Explorer" : "DarkMode_Explorer", null);
        }

        void Close(bool keep)
        {
            typed = "";
            if (keep) Report(); else Show(kept);
        }

        void Report()
        {
            pause.Stop();
            if (DroppedDown || SelectedItem == kept || !(SelectedItem is City city)) return;
            kept = city;
            Picked?.Invoke(city);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Reskin(); }
        protected override void OnHandleDestroyed(EventArgs e) { if (pause.Enabled) Report(); base.OnHandleDestroyed(e); }
        protected override void OnDropDown(EventArgs e) { Report(); chosen = false; base.OnDropDown(e); }
        protected override void OnSelectionChangeCommitted(EventArgs e) { chosen = true; base.OnSelectionChangeCommitted(e); }
        protected override void OnDropDownClosed(EventArgs e) { Invalidate(); base.OnDropDownClosed(e); BeginInvoke(new Action(() => Close(chosen))); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); if (pause.Enabled) Report(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            Invalidate();
            base.OnSelectedIndexChanged(e);
            if (DroppedDown || SelectedItem == kept) return;
            pause.Stop();
            pause.Start();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (!DroppedDown) ((HandledMouseEventArgs)e).Handled = true;
            base.OnMouseWheel(e);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar)) { typed = ""; base.OnKeyPress(e); return; }
            const int fresh = 1200;
            if (sinceKey.ElapsedMilliseconds > fresh) typed = "";
            sinceKey.Restart();
            typed += e.KeyChar;
            e.Handled = true;
            var all = Items.Cast<City>().ToList();
            var found = all.Find(c => c.ToString().StartsWith(typed, StringComparison.OrdinalIgnoreCase)) ?? all.Find(c => c.Country.StartsWith(typed, StringComparison.OrdinalIgnoreCase));
            if (found != null) SelectedItem = found;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool here = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(here ? Skin.Accent : Skin.Field)) e.Graphics.FillRectangle(b, e.Bounds);
            D.Quality(e.Graphics);
            var r = new RectangleF(e.Bounds.X + Height * 0.3f, e.Bounds.Y, e.Bounds.Width - Height * 0.4f, e.Bounds.Height);
            D.T(e.Graphics, Items[e.Index].ToString(), Font, here ? Skin.OnAccent : Skin.Text, r);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Skin.Back);
            D.Quality(g);
            var c = Enabled ? Skin.Text : Skin.Off;
            var r = new RectangleF(1.5f, 1.5f, Width - 3, Height - 3);
            D.Fill(g, r, 7, Skin.Field);
            D.Stroke(g, r, 7, Focused ? Skin.Focused(Skin.Dim) : Skin.Line, Focused && Skin.Contrast ? 2.4f : 1.2f);
            D.T(g, SelectedItem?.ToString() ?? "", Font, c, new RectangleF(Height * 0.35f, 0, Width - Height * 1.3f, Height));
            float x = Width - Height * 0.5f, y = Height / 2f, a = Height * 0.13f;
            D.Line(g, c, 1.6f, x - a, y - a / 2, x, y + a / 2, true);
            D.Line(g, c, 1.6f, x, y + a / 2, x + a, y - a / 2, true);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) pause.Dispose();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Info
        {
            public int Size;
            public Rectangle Item, Button;
            public int State;
            public IntPtr Combo, Edit, List;
        }

        [DllImport("user32.dll")] static extern bool GetComboBoxInfo(IntPtr combo, ref Info info);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string ids);
    }

    sealed class Spoken : Control.ControlAccessibleObject
    {
        readonly Func<string> value;
        public Spoken(Control owner, Func<string> value) : base(owner) => this.value = value;
        public override string Value => value();
    }

    sealed class KeyField : Control
    {
        public int Px;
        readonly Hotkeys hotkeys;
        readonly int which;

        public KeyField(Hotkeys hotkeys, int which)
        {
            this.hotkeys = hotkeys;
            this.which = which;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleName = Hotkeys.Names[which];
            AccessibleRole = AccessibleRole.HotkeyField;
        }

        bool Chosen => Settings.Shortcut(which).Good;
        string Shown => Chosen ? Settings.Shortcut(which).ToString() : "Not set";

        public void Explain(string trouble)
        {
            Invalidate();
            if (AccessibleDescription == trouble) return;
            AccessibleDescription = trouble;
            AccessibilityNotifyClients(AccessibleEvents.DescriptionChange, -1);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys data)
        {
            var keys = Hotkey.Pressed(data);
            bool leave = keys.Key == Keys.Tab && (keys.Mods & ~Hotkey.Shift) == 0 || keys.Key == Keys.Escape && keys.Mods == 0 || data == (Keys.Alt | Keys.F4);
            if (leave) return base.ProcessCmdKey(ref msg, data);
            if (which == Hotkeys.Panel && (data == Keys.Delete || data == Keys.Back))
            {
                hotkeys.Clear(which);
                AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            }
            else if (!Hotkey.IsModifier(keys.Key) && hotkeys.Offer(which, keys)) AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            return true;
        }

        protected override void OnMouseDown(MouseEventArgs e) => Focus();
        protected override void OnGotFocus(EventArgs e) { hotkeys.Pause(true); Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { hotkeys.Pause(false); Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Skin.Back);
            D.Quality(e.Graphics);
            var r = new RectangleF(1.5f, 1.5f, Width - 3, Height - 3);
            D.Fill(e.Graphics, r, 7, Skin.Field);
            D.Stroke(e.Graphics, r, 7, Focused ? Skin.Accent : Skin.Line, Focused ? 2 : 1.2f);
            D.T(e.Graphics, Shown, D.F("Segoe UI", Px), !Enabled ? Skin.Off : Chosen ? Skin.Text : Skin.Dim, r, 0);
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new Spoken(this, () => Shown);
    }

    sealed class Stepper : Control
    {
        public int Px;
        public int Value, By = 30, Lowest, Highest = 1439;
        public bool Around;
        public Func<int, string> Say = v => v.ToString();
        public event Action<int> Moved;

        public Stepper()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.SpinButton;
        }

        public void Fill(int value, int lowest, int highest)
        {
            Value = value;
            Lowest = lowest;
            Highest = highest;
            Invalidate();
        }

        void Step(int by)
        {
            int span = Highest - Lowest + 1, next = Around ? (Value + by + span) % span : Math.Max(Lowest, Math.Min(Highest, Value + by));
            if (next == Value) return;
            Value = next;
            AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            Invalidate();
            Moved?.Invoke(Value);
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new Spoken(this, () => Say(Value));

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            Step(e.X < Width / 2 ? -By : By);
        }

        protected override bool IsInputKey(Keys key) => key == Keys.Left || key == Keys.Right || base.IsInputKey(key);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Step(-By);
            else if (e.KeyCode == Keys.Right) Step(By);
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
            var c = Enabled ? Skin.Text : Skin.Off;
            var r = new RectangleF(1.5f, 1.5f, Width - 3, Height - 3);
            D.Fill(g, r, 7, Skin.Field);
            D.Stroke(g, r, 7, Focused ? Skin.Focused(Skin.Dim) : Skin.Line, Focused && Skin.Contrast ? 2.4f : 1.2f);
            D.T(g, Say(Value), D.F("Segoe UI", Px), c, r, 0);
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
