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
        int design, wheel;
        Rectangle bar;
        int hot = -1, active = -1, selected;
        float scale = 1, reveal;
        bool dragging, scanned, looking, hidden;
        List<Display> missing = new List<Display>();
        Rectangle home;
        Canvas canvas;

        public event Action SettingsWanted, HelpWanted;
        public Notice Notice { get; private set; }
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
            design = Designs.Find(Settings.Theme);
            Designs.Dress(Settings.Light);
            if (Visible) { Place(); Draw(); }
        }

        public void Sync(bool found = false)
        {
            if (found) { scanned = true; looking = false; }
            var shown = items.ToDictionary(i => i.Id, i => i.Shown);
            var all = Screens.InUse(engine);
            var displays = all.Where(d => d.Ok).ToList();
            var size = SizeNow;
            if (dragging && displays.Count == items.Count(i => i.Kind != Kind.All)) return;
            dragging = false;
            missing = all.Where(d => !d.Ok).ToList();
            hidden = all.Count == 0 && engine.Snapshot().Count > 0;
            Notice = Screens.Missing(missing, looking);
            items.Clear();
            if (displays.Count > 1) items.Add(new Item { Id = "*", Name = "All", Kind = Kind.All, Value = (int)Math.Round(displays.Average(d => d.Value)) });
            foreach (var d in displays) items.Add(new Item { Id = d.Id, Name = Screens.NameOf(d), Kind = d.Internal ? Kind.Laptop : Kind.Monitor, Value = d.Value });
            foreach (var i in items) i.Shown = shown.TryGetValue(i.Id, out float was) ? was : i.Value;
            selected = Math.Max(0, Math.Min(selected, items.Count - 1));
            if (!Visible) return;
            if (size != SizeNow) Place();
            Draw();
            frames.Start();
        }

        public void Popup(Rectangle anchor)
        {
            Aim(anchor);
            hot = active = -1;
            reveal = 0;
            Place();
            Draw();
            Show();
            Activate();
            SetForegroundWindow(Handle);
            frames.Start();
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
            HiddenAt = DateTime.UtcNow;
            Hide();
            Settings.Flush();
            Painter.Forget();
            canvas?.Dispose();
            canvas = null;
            GC.Collect();
        }

        Size SizeNow => Painter.SizeOf(Designs.All[design], items.Count, scale, Notice != null);

        void Retry()
        {
            if (looking) return;
            looking = true;
            Notice = Screens.Missing(missing, true);
            engine.Search();
            Draw();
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
            Painter.Render(canvas.Bitmap, Designs.All[design], items, scale, hot, Settings.Auto, Screens.Empty(scanned, missing, hidden), Notice);
            float ease = 1 - (1 - reveal) * (1 - reveal);
            canvas.Show(Handle, new Point(Left, Top + (int)((1 - ease) * 14 * scale)), (byte)(ease * 255));
        }

        PointF Local(Point p) => new PointF(p.X / scale - Painter.Margin, p.Y / scale - Painter.Margin);

        int Hit(PointF p)
        {
            var d = Designs.All[design];
            int n = Math.Max(1, items.Count);
            for (int b = Painter.AutoSwitch; b <= Painter.Why; b++) if (Painter.Button(d, n, b, Notice != null).Contains(p)) return b;
            for (int i = 0; i < items.Count; i++) if (d.Cell(i, n).Contains(p)) return i;
            return -1;
        }

        public void Apply(int index, int value)
        {
            if (index < 0 || index >= items.Count) return;
            value = Math.Max(0, Math.Min(100, value));
            items[index].Value = value;
            if (items[index].Kind == Kind.All)
                foreach (var i in items) i.Value = value;
            foreach (var i in items)
            {
                if (i.Kind == Kind.All || (index != 0 && i != items[index] && items[0].Kind == Kind.All)) continue;
                engine.Set(i.Id, i.Value);
                auto.Learn(i.Id, i.Value);
            }
            var screens = items.Where(i => i.Kind != Kind.All).ToList();
            if (items[0].Kind == Kind.All && index != 0) items[0].Value = (int)Math.Round(screens.Average(i => i.Value));
            if (Visible) frames.Start();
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
            if (items[selected].Kind == Kind.All) NudgeAll(by); else Apply(selected, items[selected].Value + by);
        }

        public void NudgeAll(int by)
        {
            foreach (var i in items.Where(i => i.Kind != Kind.All).ToList()) Apply(items.IndexOf(i), i.Value + by);
        }

        void Drag(PointF p, bool first)
        {
            var d = Designs.All[design];
            int v = d.ValueAt(d.Cell(active, Math.Max(1, items.Count)), p);
            Apply(active, v);
            if (!first) foreach (var i in items) i.Shown = i.Value;
            Draw();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            var p = Local(e.Location);
            int hit = Hit(p);
            if (hit == Painter.Menu) SettingsWanted?.Invoke();
            else if (hit == Painter.Why) HelpWanted?.Invoke();
            else if (hit == Painter.Retry) Retry();
            else if (hit == Painter.AutoSwitch) Settings.Auto = !Settings.Auto;
            else if (hit >= 0) { active = selected = hit; dragging = true; Drag(p, true); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = Local(e.Location);
            if (dragging && active >= 0 && active < items.Count) { Drag(p, false); return; }
            int now = Hit(p);
            int button = now >= Painter.AutoSwitch ? now : -1;
            Cursor = now >= 0 ? Cursors.Hand : Cursors.Default;
            if (button != hot) { hot = button; Draw(); }
        }

        protected override void OnMouseUp(MouseEventArgs e) => dragging = false;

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
            if (hit >= 0 && hit < items.Count && items[hit].Kind != Kind.All) Apply(hit, items[hit].Value + step);
            else NudgeAll(step);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Escape) { Dismiss(); return true; }
            if (key == Keys.F5 && Notice != null) { Retry(); return true; }
            if (items.Count == 0) return base.ProcessCmdKey(ref msg, key);
            if (key == Keys.Tab) { selected = (selected + 1) % items.Count; return true; }
            if (key == Keys.Right || key == Keys.Up) { Nudge(5); return true; }
            if (key == Keys.Left || key == Keys.Down) { Nudge(-5); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }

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
