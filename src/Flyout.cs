using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LetThereBeLight
{
    sealed class Flyout : Form
    {
        readonly Engine engine;
        readonly Auto auto;
        readonly Timer frames = new Timer { Interval = 15 };
        readonly List<Item> items = new List<Item>();
        Design look;
        int wheel;
        Rectangle bar;
        int hot = -1, active = -1, focus;
        float scale = 1, reveal;
        bool dragging, scanned, looking, hidden, cues;
        string typing, typed = "";
        Point? pressed;
        List<Display> missing = new List<Display>();
        Rectangle home;
        Canvas canvas;

        internal Func<bool> Moves = () =>
        {
            const uint clientAreaAnimation = 0x1042;
            return !SystemParametersInfo(clientAreaAnimation, 0, out int on, 0) || on != 0;
        };

        public event Action SettingsWanted, HelpWanted;
        public Notice Notice { get; private set; }
        public bool Scanned => scanned;
        public Rectangle Home => home;
        public float Zoom => scale;
        public int? Level => items.Count == 0 ? (int?)null : items[0].Value;
        public DateTime HiddenAt { get; private set; }

        public Flyout(Engine engine, Auto auto)
        {
            this.engine = engine;
            this.auto = auto;
            Redress();
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Text = "Let There Be Light";
            frames.Tick += (s, e) => Tick();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int layered = 0x80000, toolWindow = 0x80;
                var p = base.CreateParams;
                p.ExStyle |= layered | toolWindow;
                return p;
            }
        }

        public void Redress()
        {
            Designs.Dress(Settings.Light);
            look = Designs.Now;
            if (Visible) { Place(); Draw(); }
        }

        public void Sync(bool found = false)
        {
            if (found) { scanned = true; looking = false; }
            var shown = items.ToDictionary(i => i.Id, i => i.Shown);
            var levels = items.Select(i => i.Value).ToList();
            var told = Notice;
            var all = Screens.InUse(engine);
            var displays = all.Where(d => d.Ok).ToList();
            var size = SizeNow;
            var before = Stops();
            if (dragging && displays.Count == items.Count(i => i.Kind != Kind.All)) return;
            dragging = false;
            missing = all.Where(d => !d.Ok).ToList();
            hidden = all.Count == 0 && engine.Snapshot().Count > 0;
            Notice = Screens.Missing(missing, looking);
            items.Clear();
            if (displays.Count > 1) items.Add(new Item { Id = "*", Name = "All", Kind = Kind.All, Value = Spread.Middle(displays.Select(d => d.Value)) });
            foreach (var d in displays) items.Add(new Item { Id = d.Id, Name = Screens.NameOf(d), Kind = d.Internal ? Kind.Laptop : Kind.Monitor, Value = d.Value });
            foreach (var i in items) i.Shown = shown.TryGetValue(i.Id, out float was) ? was : i.Value;
            if (items.All(i => i.Id != typing)) typing = null;
            bool same = before.SequenceEqual(Stops());
            bool first = before[0] != 0 && items.Count > 0 && focus == before[0];
            if (first || !Stops().Contains(focus)) focus = Stops()[0];
            if (!Visible) return;
            if (!same)
            {
                AccessibilityNotifyClients(AccessibleEvents.Reorder, -1);
                Say(AccessibleEvents.Focus, focus);
            }
            else
            {
                for (int i = 0; i < items.Count; i++) if (items[i].Value != levels[i]) Say(AccessibleEvents.ValueChange, i);
                if (told != null && (told.Text != Notice.Text || told.Title != Notice.Title || told.Busy != Notice.Busy)) SayNotice();
            }
            if (size != SizeNow) Place();
            Animate();
        }

        void Animate()
        {
            if (!Moves()) Settle();
            Draw();
            frames.Enabled = Moving;
        }

        bool Moving => reveal < 1 || items.Any(i => i.Shown != i.Value);

        void Settle()
        {
            reveal = 1;
            foreach (var i in items) i.Shown = i.Value;
        }

        public void Toggle(Rectangle anchor)
        {
            if (Visible) Dismiss(); else Popup(anchor, true);
        }

        public void Popup(Rectangle anchor, bool byKey = false)
        {
            Aim(anchor);
            hot = active = -1;
            typing = null;
            focus = Stops()[0];
            cues = byKey || SystemInformation.MenuAccessKeysUnderlined;
            reveal = 0;
            if (!Moves()) Settle();
            Place();
            Draw();
            Show();
            Activate();
            SetForegroundWindow(Handle);
            Say(AccessibleEvents.Focus, focus);
            Animate();
            engine.RefreshIfStale();
        }

        public void Aim(Rectangle anchor)
        {
            var screen = Screen.FromRectangle(anchor);
            home = screen.WorkingArea;
            bar = anchor;
            scale = ScaleOf(screen);
        }

        public void Dismiss()
        {
            if (!Visible) return;
            frames.Stop();
            dragging = false;
            pressed = null;
            typing = null;
            HiddenAt = DateTime.UtcNow;
            Hide();
            Settings.Flush();
            Painter.Forget();
            canvas?.Dispose();
            canvas = null;
            GC.Collect();
        }

        Size SizeNow => Painter.SizeOf(look, items.Count, scale, Notice != null);

        void Retry()
        {
            if (looking) return;
            looking = true;
            Notice = Screens.Missing(missing, true);
            engine.Search();
            Draw();
            SayNotice();
        }

        void SayNotice()
        {
            Say(AccessibleEvents.NameChange, Painter.Why);
            Say(AccessibleEvents.StateChange, Painter.Retry);
        }

        void Place()
        {
            var size = SizeNow;
            int inset = (int)(Painter.Margin * scale) - (int)(12 * scale);
            var whole = Screen.FromRectangle(home).Bounds;
            bool known = bar.Width < whole.Width / 2;
            var c = known ? new Point(bar.X + bar.Width / 2, bar.Y + bar.Height / 2) : new Point(whole.Right, whole.Bottom);
            int left = home.Left - inset, top = home.Top - inset, right = home.Right - size.Width + inset, bottom = home.Bottom - size.Height + inset;
            int x = Math.Max(left, Math.Min(right, c.X - size.Width / 2)), y = Math.Max(top, Math.Min(bottom, c.Y - size.Height / 2));
            if (home.Left > whole.Left) x = left;
            else if (home.Right < whole.Right) x = right;
            else if (home.Top > whole.Top) y = top;
            else y = bottom - (home.Bottom == whole.Bottom && known ? (int)(48 * scale) : 0);
            Location = new Point(x, y);
        }

        void Tick()
        {
            bool moving = false;
            if (reveal < 1) { reveal = Math.Min(1, reveal + 0.13f); moving = true; }
            foreach (var i in items)
            {
                float gap = i.Value - i.Shown;
                if (gap == 0) continue;
                i.Shown = Math.Abs(gap) < 0.4f ? i.Value : i.Shown + gap * 0.34f;
                moving = true;
            }
            if (moving) Draw(); else frames.Stop();
        }

        void Draw()
        {
            if (!IsHandleCreated) CreateHandle();
            var size = SizeNow;
            if (canvas == null || canvas.Bitmap.Size != size)
            {
                canvas?.Dispose();
                canvas = new Canvas(size);
            }
            foreach (var i in items) i.Typed = i.Id == typing ? typed : null;
            Painter.Render(canvas.Bitmap, look, items, scale, hot, Settings.Auto, Screens.Empty(scanned, missing, hidden), Notice, cues ? focus : -1);
            float ease = 1 - (1 - reveal) * (1 - reveal);
            canvas.Show(Handle, new Point(Left, Top + (int)((1 - ease) * 14 * scale)), (byte)(ease * 255));
        }

        PointF Local(Point p) => new PointF(p.X / scale - Painter.Margin, p.Y / scale - Painter.Margin);

        int Hit(PointF p)
        {
            var d = look;
            int n = Math.Max(1, items.Count);
            for (int b = Painter.AutoSwitch; b <= Painter.Why; b++) if (Painter.Button(d, n, b, Notice != null).Contains(p)) return b;
            for (int i = 0; i < items.Count; i++) if (d.Cell(i, n).Contains(p)) return i;
            return -1;
        }

        public void Apply(int index, int value)
        {
            if (index < 0 || index >= items.Count) return;
            value = Math.Max(0, Math.Min(100, value));
            Put(items[index].Kind == Kind.All ? engine.Spread.MoveTo(Levels, value) : new Dictionary<string, int> { { items[index].Id, value } });
        }

        IEnumerable<Item> Monitors => items.Where(i => i.Kind != Kind.All);
        Dictionary<string, int> Levels => Monitors.ToDictionary(i => i.Id, i => i.Value);

        void Put(Dictionary<string, int> levels)
        {
            if (levels.Count == 0) return;
            var before = items.Select(i => i.Value).ToList();
            foreach (var i in Monitors.Where(i => levels.ContainsKey(i.Id)))
            {
                i.Value = levels[i.Id];
                engine.Set(i.Id, i.Value);
                auto.Learn(i.Id, i.Value);
            }
            if (items[0].Kind == Kind.All) items[0].Value = Spread.Middle(Monitors.Select(i => i.Value));
            if (!Visible) return;
            for (int i = 0; i < items.Count; i++) if (items[i].Value != before[i]) Say(AccessibleEvents.ValueChange, i);
            Animate();
        }

        public bool Change(string id, int value, bool by)
        {
            int index = id == null ? 0 : items.FindIndex(i => i.Id == id);
            if (index < 0 || index >= items.Count) return false;
            if (!by && id == null) Put(Monitors.ToDictionary(i => i.Id, i => value));
            else if (!by) Apply(index, value);
            else if (id == null) NudgeAll(value);
            else Apply(index, items[index].Value + value);
            return true;
        }

        public static int Notches(ref int total, int delta)
        {
            if (Math.Sign(total) != Math.Sign(delta)) total = 0;
            total += delta;
            int whole = total / 120;
            total -= whole * 120;
            return whole;
        }

        void Nudge(int by)
        {
            if (items[focus].Kind == Kind.All) NudgeAll(by); else Apply(focus, items[focus].Value + by);
        }

        public void NudgeAll(int by) => Put(engine.Spread.Move(Levels, by));

        void Drag(PointF p, bool first)
        {
            var d = look;
            int v = d.ValueAt(d.Cell(active, Math.Max(1, items.Count)), p);
            Apply(active, v);
            if (!first) foreach (var i in items) i.Shown = i.Value;
            Draw();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            var p = Local(e.Location);
            int hit = Hit(p);
            StopTyping();
            if (hit < 0) return;
            cues = false;
            if (hit >= Painter.AutoSwitch) { Press(hit); return; }
            active = focus = hit;
            dragging = true;
            if (OnNumber(hit, p)) pressed = e.Location; else Drag(p, true);
        }

        // In some themes the number lies on the slider, so a press there is a click until the pointer moves.
        bool OnNumber(int part, PointF p)
        {
            var d = look;
            return part >= 0 && part < items.Count && d.Digits(d.Cell(part, items.Count)).Contains(p);
        }

        void Type(int part)
        {
            typing = items[part].Id;
            typed = "";
            Draw();
            Say(AccessibleEvents.NameChange, part);
        }

        void StopTyping()
        {
            if (typing == null) return;
            int part = items.FindIndex(i => i.Id == typing);
            typing = null;
            Draw();
            Say(AccessibleEvents.NameChange, part);
        }

        bool TypeKey(Keys key)
        {
            int digit = Digit(key), part = items.FindIndex(i => i.Id == typing);
            if (key == Keys.Escape) StopTyping();
            else if (key == Keys.Enter)
            {
                string level = typed;
                StopTyping();
                if (level.Length > 0) Apply(part, int.Parse(level));
            }
            else if (key == Keys.Back || digit >= 0)
            {
                string next = key != Keys.Back ? typed + digit : typed.Length > 0 ? typed.Substring(0, typed.Length - 1) : typed;
                if (next.Length > 0) next = int.Parse(next).ToString();
                if (next.Length > 0 && int.Parse(next) > 100) return true;
                typed = next;
                Draw();
                Say(AccessibleEvents.ValueChange, part);
            }
            else return false;
            return true;
        }

        void Press(int button)
        {
            if (button == Painter.Menu) SettingsWanted?.Invoke();
            else if (button == Painter.Why) HelpWanted?.Invoke();
            else if (button == Painter.Retry) Retry();
            else if (button == Painter.AutoSwitch)
            {
                Settings.Auto = !Settings.Auto;
                Say(AccessibleEvents.StateChange, button);
            }
        }

        List<int> Stops()
        {
            var stops = Enumerable.Range(0, items.Count).ToList();
            if (Notice != null) stops.AddRange(new[] { Painter.Why, Painter.Retry });
            stops.AddRange(new[] { Painter.AutoSwitch, Painter.Menu });
            return stops;
        }

        void Hop(int by)
        {
            var stops = Stops();
            Land((stops.IndexOf(focus) + by + stops.Count) % stops.Count);
        }

        void Land(int stop)
        {
            StopTyping();
            focus = Stops()[stop];
            cues = true;
            if (Visible) Draw();
            Say(AccessibleEvents.Focus, focus);
        }

        void Say(AccessibleEvents what, int part) => AccessibilityNotifyClients(what, Stops().IndexOf(part));

        protected override AccessibleObject CreateAccessibilityInstance() => new Voice(this);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = Local(e.Location);
            if (dragging && active >= 0 && active < items.Count)
            {
                if (pressed is Point from && Math.Abs(e.X - from.X) + Math.Abs(e.Y - from.Y) < 5 * scale) return;
                pressed = null;
                Drag(p, false);
                return;
            }
            int now = Hit(p);
            int button = now >= Painter.AutoSwitch ? now : -1;
            Cursor = OnNumber(now, p) ? Cursors.IBeam : now >= 0 ? Cursors.Hand : Cursors.Default;
            if (button != hot) { hot = button; Draw(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool click = dragging && pressed != null && active < items.Count;
            dragging = false;
            pressed = null;
            if (click) Type(active);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hot < 0) return;
            hot = -1;
            if (Visible) Draw();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (items.Count == 0) return;
            int hit = Hit(Local(e.Location));
            int step = Notches(ref wheel, e.Delta) * 5;
            if (step == 0) return;
            StopTyping();
            if (hit >= 0 && hit < items.Count && items[hit].Kind != Kind.All) Apply(hit, items[hit].Value + step);
            else NudgeAll(step);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            const int repeated = 0x40000000;
            bool held = ((long)msg.LParam & repeated) != 0;
            if (held && key == Keys.Enter) return true;
            if (typing != null && TypeKey(key)) return true;
            StopTyping();
            if (key == Keys.Escape) { Dismiss(); return true; }
            if (key == Keys.F5 && Notice != null) { Retry(); return true; }
            if (key == Keys.Tab) { Hop(1); return true; }
            if (key == (Keys.Shift | Keys.Tab)) { Hop(-1); return true; }
            bool done = focus >= Painter.AutoSwitch ? PressKey(key, held) : SlideKey(key);
            if (!done) return base.ProcessCmdKey(ref msg, key);
            if (!Visible || cues) return true;
            cues = true;
            Draw();
            return true;
        }

        bool PressKey(Keys key, bool held)
        {
            if (key != Keys.Enter && key != Keys.Space) return false;
            if (!held) Press(focus);
            return true;
        }

        bool SlideKey(Keys key)
        {
            int digit = Digit(key), arrow = (key & Keys.Shift) != 0 ? 1 : 5;
            var plain = key & ~Keys.Shift;
            if (plain == Keys.Right || plain == Keys.Up) Nudge(arrow);
            else if (plain == Keys.Left || plain == Keys.Down) Nudge(-arrow);
            else if (key == Keys.PageUp) Nudge(20);
            else if (key == Keys.PageDown) Nudge(-20);
            else if (key == Keys.Home) Apply(focus, 0);
            else if (key == Keys.End) Apply(focus, 100);
            else if (digit >= 0) Apply(focus, digit == 0 ? 100 : digit * 10);
            else if (key == Keys.Enter || key == Keys.F2) Type(focus);
            else return false;
            return true;
        }

        static int Digit(Keys key) => key >= Keys.D0 && key <= Keys.D9 ? key - Keys.D0 : key >= Keys.NumPad0 && key <= Keys.NumPad9 ? key - Keys.NumPad0 : -1;

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Dismiss();
        }

        public static float ScaleOf(Screen screen)
        {
            var at = new Point(screen.Bounds.X + screen.Bounds.Width / 2, screen.Bounds.Y + screen.Bounds.Height / 2);
            return GetDpiForMonitor(MonitorFromPoint(at, 2), 0, out uint x, out _) == 0 ? x / 96f : 1;
        }

        Rectangle Spot(int part)
        {
            var d = look;
            int n = Math.Max(1, items.Count);
            var r = part < Painter.AutoSwitch ? d.Cell(part, n) : Painter.Button(d, n, part, Notice != null);
            return new Rectangle(Left + (int)((r.X + Painter.Margin) * scale), Top + (int)((r.Y + Painter.Margin) * scale), (int)(r.Width * scale), (int)(r.Height * scale));
        }

        sealed class Voice : ControlAccessibleObject
        {
            readonly Flyout panel;
            readonly Dictionary<int, Part> parts = new Dictionary<int, Part>();

            public Voice(Flyout panel) : base(panel) => this.panel = panel;

            public override string Name => panel.items.Count > 0 ? panel.Text : panel.Text + ". " + Screens.Empty(panel.scanned, panel.missing, panel.hidden);
            public override AccessibleRole Role => AccessibleRole.Dialog;
            public override int GetChildCount() => panel.Stops().Count;

            public override AccessibleObject GetChild(int index)
            {
                var stops = panel.Stops();
                return index >= 0 && index < stops.Count ? Of(stops[index]) : null;
            }

            public override AccessibleObject GetFocused() => panel.Focused ? Of(panel.focus) : null;

            public override AccessibleObject HitTest(int x, int y)
            {
                int hit = panel.Hit(panel.Local(new Point(x - panel.Left, y - panel.Top)));
                return hit >= 0 ? (AccessibleObject)Of(hit) : Bounds.Contains(x, y) ? this : null;
            }

            Part Of(int part)
            {
                if (!parts.TryGetValue(part, out var found)) parts[part] = found = new Part(panel, this, part);
                return found;
            }
        }

        sealed class Part : AccessibleObject
        {
            readonly Flyout panel;
            readonly AccessibleObject parent;
            readonly int part;

            public Part(Flyout panel, AccessibleObject parent, int part)
            {
                this.panel = panel;
                this.parent = parent;
                this.part = part;
            }

            bool Here => panel.Stops().Contains(part);
            Item Slider => part < panel.items.Count ? panel.items[part] : null;
            bool Typing => Slider != null && Slider.Id == panel.typing;
            public override string Description => Slider == null ? null : "Press Enter to type a level";
            public override AccessibleObject Parent => parent;
            public override Rectangle Bounds => Here ? panel.Spot(part) : Rectangle.Empty;
            public override string KeyboardShortcut => part == Painter.Retry ? "F5" : null;
            public override AccessibleRole Role => part < Painter.AutoSwitch ? AccessibleRole.Slider : part == Painter.AutoSwitch ? AccessibleRole.CheckButton : AccessibleRole.PushButton;
            public override string DefaultAction => part < Painter.AutoSwitch ? null : part == Painter.AutoSwitch ? "Switch" : "Press";

            public override string Name
            {
                get
                {
                    if (part == Painter.AutoSwitch) return "Auto brightness";
                    if (part == Painter.Menu) return "Settings";
                    if (part == Painter.Retry) return "Retry";
                    if (part == Painter.Why) return panel.Notice?.Title + ": " + panel.Notice?.Text;
                    string name = Slider?.Kind == Kind.All ? "All screens" : Slider?.Name;
                    return Typing ? name + ", type a level and press Enter" : name;
                }
            }

            public override string Value
            {
                get => Slider == null ? null : Typing && panel.typed.Length > 0 ? panel.typed : Slider.Value + "%";
                set { if (int.TryParse((value ?? "").TrimEnd('%', ' '), out int level)) panel.Apply(part, level); }
            }

            public override AccessibleStates State
            {
                get
                {
                    if (!Here) return AccessibleStates.Invisible;
                    var state = AccessibleStates.Focusable;
                    if (panel.Focused && panel.focus == part) state |= AccessibleStates.Focused;
                    if (part == Painter.AutoSwitch && Settings.Auto) state |= AccessibleStates.Checked;
                    if (part == Painter.Retry && panel.looking) state |= AccessibleStates.Unavailable;
                    return state;
                }
            }

            public override void DoDefaultAction()
            {
                if (Here && part >= Painter.AutoSwitch) panel.Press(part);
            }

            public override void Select(AccessibleSelection flags)
            {
                if (Here && (flags & AccessibleSelection.TakeFocus) != 0) panel.Land(panel.Stops().IndexOf(part));
            }
        }

        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint what, uint number, out int value, uint how);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr h, int type, out uint x, out uint y);
    }

    sealed class Canvas : IDisposable
    {
        public readonly Bitmap Bitmap;
        readonly IntPtr dc;
        readonly IntPtr image, old;

        public Canvas(Size size)
        {
            var header = new Header { Size = 40, Width = size.Width, Height = -size.Height, Planes = 1, Bits = 32 };
            dc = CreateCompatibleDC(IntPtr.Zero);
            image = CreateDIBSection(dc, ref header, 0, out IntPtr bits, IntPtr.Zero, 0);
            if (image == IntPtr.Zero) { DeleteDC(dc); throw new OutOfMemoryException(); }
            old = SelectObject(dc, image);
            Bitmap = new Bitmap(size.Width, size.Height, size.Width * 4, PixelFormat.Format32bppPArgb, bits);
        }

        public void Show(IntPtr window, Point at, byte alpha)
        {
            var source = Point.Empty;
            var size = Bitmap.Size;
            var blend = new Blend { Alpha = alpha, Format = 1 };
            UpdateLayeredWindow(window, IntPtr.Zero, ref at, ref size, dc, ref source, 0, ref blend, 2);
        }

        public void Dispose()
        {
            Bitmap.Dispose();
            SelectObject(dc, old);
            DeleteObject(image);
            DeleteDC(dc);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Header { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, X, Y, Used, Important; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct Blend { public byte Op, Flags, Alpha, Format; }

        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref Point at, ref Size size, IntPtr src, ref Point from, int key, ref Blend blend, int flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Header header, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    }
}
