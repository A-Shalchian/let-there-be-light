using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LetThereBeLight
{
    static class Designs
    {
        public static readonly Design[] All = { new Horizon(), new Plain(), new Capsule(), new Pillars(), new Eclipse(), new Hearts() };

        static readonly Design contrast = new Contrast();

        public static Design Now => Settings.Contrast ? contrast : All[Find(Settings.Theme)];

        public static int Find(string name) => Math.Max(0, Array.FindIndex(All, d => d.Name == name));

        public static void Dress(bool light)
        {
            foreach (var d in All) d.Dress(light);
            contrast.Dress(light);
        }
    }

    // Windows high contrast mode: only the colors that the user picked there, and plain outlines.
    sealed class Contrast : Design
    {
        public Contrast() { Name = "Contrast"; Face = "Segoe UI Semibold"; Radius = 9; Step = 62; Flat = true; Dress(false); }

        public override Color Paper => SystemColors.Window;

        public override void Dress(bool light)
        {
            Light = SystemColors.Window.GetBrightness() > 0.5f;
            Ink = Dim = Edge = SystemColors.WindowText;
        }

        public override RectangleF Digits(RectangleF c) => new RectangleF(c.Right - 47, c.Y + 27, 46, 24);
        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + 42, c.Y + 32, c.Width - 94, 14);
        public override void Back(Graphics g, RectangleF r) => g.Clear(SystemColors.Window);

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            float y = t.Y + t.Height / 2;
            D.Glyph(g, it.Kind, c.X + 13, y, 22, Ink);
            D.T(g, it.Name, D.F(Face, 13), Ink, new RectangleF(t.X, c.Y + 8, 210, 20));
            D.Fill(g, new RectangleF(t.X, t.Y, t.Width * it.Level, t.Height), 0, SystemColors.Highlight);
            D.Stroke(g, t, 0, Ink, 1.6f);
            D.Fill(g, new RectangleF(t.X + t.Width * it.Level - 3, t.Y - 5, 6, t.Height + 10), 0, Ink);
            D.T(g, it.Number, D.F(Face, 15), Ink, new RectangleF(c.Right - 44, y - 12, 40, 24), 1);
        }
    }

    sealed class Horizon : Design
    {
        public Horizon() { Name = "Horizon"; Step = 90; Radius = 18; RingRadius = 15; Face = "Segoe UI Semibold"; Dress(false); }

        public override void Dress(bool light)
        {
            Light = light;
            Ink = light ? D.C(0x1B2140) : Color.White;
            Dim = light ? D.C(0x56618A) : D.C(0x9AA3C7);
            Edge = light ? Color.FromArgb(40, 20, 30, 80) : Color.FromArgb(40, 255, 255, 255);
        }

        public override RectangleF Digits(RectangleF c) => new RectangleF(c.Right - 58, c.Y + 7, 50, 24);
        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + 20, c.Y, c.Width - 86, c.Height);
        public override RectangleF Ring(RectangleF c) => new RectangleF(c.X - 4, c.Y - 4, c.Width + 8, c.Height - 2);
        public override void Back(Graphics g, RectangleF r) => D.Grad(g, r, 90, Light ? D.C(0xF5F7FD) : D.C(0x161A33), Light ? D.C(0xDFE5F4) : D.C(0x0C0E1E));

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var box = new RectangleF(c.X, c.Y, c.Width, c.Height - 10);
            var t = Track(c);
            D.Card(g, box, 12, q => Scene(q, box, it.Level, t.X + it.Level * t.Width));
            D.T(g, it.Name, D.F(Face, 13), Color.White, new RectangleF(box.X + 14, box.Y + 9, 170, 20));
            D.T(g, it.Percent, D.F(Face, 13), Color.White, new RectangleF(box.Right - 74, box.Y + 9, 60, 20), 1);
        }

        public static void Scene(Graphics q, RectangleF box, float v, float x)
        {
            float k = box.Height / 80;
            D.Grad(q, box, 90,
                D.Ramp(v, 0x070A20, 0x1B1B4F, 0x4A3B8F, 0x3F7FD6, 0x2F93F0),
                D.Ramp(v, 0x141A45, 0x5A2F72, 0xF0785A, 0xFFC98A, 0xCDEBFF));
            for (int i = 0; i < 26; i++)
            {
                float sx = box.X + (i * 97 % 307) / 307f * box.Width, sy = box.Y + (i * 53 % 50) * k;
                D.Disc(q, sx, sy, (i % 4 == 0 ? 1.1f : 0.7f) * k, D.A(Color.White, (0.8f - v * 2.2f) * (i % 3 == 0 ? 1 : 0.6f)));
            }
            float y = box.Bottom - (20 + (float)Math.Sin(v * Math.PI / 2) * 38) * k;
            D.Halo(q, x, y, (26 + v * 46) * k, D.A(D.Ramp(v, 0xFF7A4A, 0xFFB060, 0xFFF3C4), 0.75f));
            D.Disc(q, x, y, 11 * k, D.Ramp(v, 0xFF8B5E, 0xFFC36B, 0xFFFBE6));
            Hill(q, box, 24 * k, 0.3f, D.Ramp(v, 0x10163A, 0x44305F, 0x4F7F7A, 0x5FA36E));
            Hill(q, box, 13 * k, 2.4f, D.Ramp(v, 0x090D24, 0x241C41, 0x2F5753, 0x3B7A4B));
        }

        static void Hill(Graphics g, RectangleF r, float height, float phase, Color c)
        {
            using (var p = new GraphicsPath())
            {
                var pts = new PointF[12];
                for (int i = 0; i < pts.Length; i++)
                    pts[i] = new PointF(r.X - 10 + i * (r.Width + 20) / (pts.Length - 1), r.Bottom - height - (float)Math.Sin(i * 0.85 + phase) * height * 0.42f);
                p.AddCurve(pts);
                p.AddLine(r.Right + 10, r.Bottom + 5, r.X - 10, r.Bottom + 5);
                using (var b = new SolidBrush(c)) g.FillPath(b, p);
            }
        }
    }

    sealed class Plain : Design
    {
        Color accent;

        public Plain() { Name = "Native"; Face = "Segoe UI Variable Text"; Radius = 9; Step = 60; Dress(false); }

        public override void Dress(bool light)
        {
            Light = light;
            Ink = light ? D.C(0x1B1B1B) : Color.White;
            Dim = light ? D.C(0x5E5E5E) : D.C(0xA8A8A8);
            Edge = light ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(50, 255, 255, 255);
            accent = light ? D.C(0x005FB8) : D.C(0x60CDFF);
        }

        public override RectangleF Digits(RectangleF c) => new RectangleF(c.Right - 47, c.Y + 26, 46, 24);
        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + 42, c.Y + 36, c.Width - 92, 4);

        public override void Back(Graphics g, RectangleF r)
        {
            g.Clear(Light ? D.C(0xF3F3F5) : D.C(0x2A2A2C));
            using (var b = new SolidBrush(Light ? D.C(0xE9E9EC) : D.C(0x222224))) g.FillRectangle(b, r.X, r.Bottom - Foot - 1, r.Width, Foot + 2);
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            float x = t.X + t.Width * it.Level, y = t.Y + 2;
            D.Glyph(g, it.Kind, c.X + 13, y, 20, Ink);
            D.T(g, it.Name, D.F(Face, 12), Dim, new RectangleF(t.X, c.Y + 6, 200, 18));
            D.Fill(g, t, 2, Light ? D.C(0x8A8A8A) : D.C(0x9A9A9A));
            D.Fill(g, new RectangleF(t.X, t.Y, x - t.X, 4), 2, accent);
            D.Disc(g, x, y, 10, Light ? Color.White : D.C(0x454545));
            using (var p = new Pen(Color.FromArgb(40, 0, 0, 0))) g.DrawEllipse(p, x - 10, y - 10, 20, 20);
            D.Disc(g, x, y, 6, accent);
            D.T(g, it.Number, D.F(Face, 14), Ink, new RectangleF(c.Right - 40, y - 12, 40, 24), 1);
        }
    }

    sealed class Capsule : Design
    {
        public Capsule() { Name = "Capsule"; Step = 60; Radius = 26; RingRadius = 30; Face = "Segoe UI Semibold"; Dress(false); }

        public override void Dress(bool light)
        {
            Light = light;
            Ink = light ? D.C(0x2F2C4A) : Color.White;
            Dim = light ? D.C(0x56527A) : Color.FromArgb(200, 255, 255, 255);
            Edge = light ? Color.FromArgb(120, 255, 255, 255) : Color.FromArgb(40, 255, 255, 255);
        }

        public override RectangleF Digits(RectangleF c) => new RectangleF(c.Right - 60, c.Y + (c.Height - 10) / 2 - 13, 50, 26);
        public override RectangleF Track(RectangleF c) => new RectangleF(c.X, c.Y, c.Width, c.Height - 10);
        public override RectangleF Ring(RectangleF c) => new RectangleF(c.X - 5, c.Y - 5, c.Width + 10, c.Height);

        public override void Back(Graphics g, RectangleF r)
        {
            if (Light) D.Grad(g, r, 60, D.C(0xC4DCFB), D.C(0xE3D3F3), D.C(0xFFD6C6));
            else D.Grad(g, r, 60, D.C(0x31487A), D.C(0x6B5B95), D.C(0xC77B8B));
            D.Halo(g, r.Right - 40, r.Y + 20, 190, Color.FromArgb(150, 255, Light ? 226 : 190, Light ? 180 : 140));
            D.Halo(g, r.X + 30, r.Bottom, 170, Light ? Color.FromArgb(150, 170, 232, 240) : Color.FromArgb(150, 60, 170, 200));
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            float x = t.X + t.Width * it.Level;
            D.Card(g, t, t.Height / 2, q =>
            {
                using (var b = new SolidBrush(Light ? Color.FromArgb(120, 255, 255, 255) : Color.FromArgb(70, 20, 20, 45))) q.FillRectangle(b, t);
                using (var b = new SolidBrush(Light ? D.C(0x3B3760) : Color.FromArgb(240, 255, 255, 255))) q.FillRectangle(b, t.X, t.Y, x - t.X, t.Height);
            });
            D.Clip(g, new RectangleF(t.X, t.Y, x - t.X, t.Height), () => Label(g, t, it, Light ? Color.White : D.C(0x4A4668)));
            D.Clip(g, new RectangleF(x, t.Y, t.Right - x, t.Height), () => Label(g, t, it, Ink));
        }

        void Label(Graphics g, RectangleF t, Item it, Color c)
        {
            D.Glyph(g, it.Kind, t.X + 27, t.Y + t.Height / 2, 21, c);
            D.T(g, it.Name, D.F(Face, 13.5f), c, new RectangleF(t.X + 50, t.Y, 160, t.Height));
            D.T(g, it.Number, D.F(Face, 13.5f), c, new RectangleF(t.Right - 60, t.Y, 42, t.Height), 1);
        }
    }

    sealed class Pillars : Design
    {
        public Pillars() { Name = "Pillars"; Columns = true; Step = 96; Tall = 212; Axis = Axis.Up; Radius = 30; Face = "Segoe UI Semibold"; Dress(false); }

        public override void Dress(bool light)
        {
            Light = light;
            Ink = light ? D.C(0x1C1C1E) : Color.White;
            Dim = light ? D.C(0x636368) : D.C(0x8E8E93);
            Edge = light ? Color.FromArgb(36, 0, 0, 0) : Color.FromArgb(46, 255, 255, 255);
        }

        public override RectangleF Digits(RectangleF c) => new RectangleF(c.X + c.Width / 2 - 25, c.Y + 15, 50, 26);
        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + c.Width / 2 - 36, c.Y + 4, 72, 176);
        public override void Back(Graphics g, RectangleF r) => g.Clear(Light ? D.C(0xEFEFF2) : D.C(0x111113));

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            float y = t.Bottom - t.Height * it.Level;
            D.Card(g, t, 24, q =>
            {
                using (var b = new SolidBrush(Light ? D.C(0xD3D3D9) : D.C(0x2C2C30))) q.FillRectangle(b, t);
                using (var b = new SolidBrush(it.Kind == Kind.All ? D.C(0xFFD60A) : Light ? Color.White : D.C(0xF5F5F7))) q.FillRectangle(b, t.X, y, t.Width, t.Bottom - y);
            });
            D.Clip(g, new RectangleF(t.X, y, t.Width, t.Bottom - y), () => Label(g, t, it, D.C(0x3A3A3C)));
            D.Clip(g, new RectangleF(t.X, t.Y, t.Width, y - t.Y), () => Label(g, t, it, Light ? D.C(0x3A3A3C) : D.C(0xE5E5EA)));
            D.T(g, it.Name, D.F(Face, 12), Dim, new RectangleF(c.X, t.Bottom + 8, c.Width, 20), 0);
        }

        void Label(Graphics g, RectangleF t, Item it, Color c)
        {
            D.Glyph(g, it.Kind, t.X + 36, t.Bottom - 28, 24, c);
            D.T(g, it.Number, D.F(Face, 17), c, new RectangleF(t.X, t.Y + 12, 72, 24), 0);
        }
    }

    sealed class Eclipse : Design
    {
        public Eclipse() { Name = "Eclipse"; Columns = true; Step = 118; Tall = 168; Axis = Axis.Up; Radius = 12; Face = "Segoe UI Light"; Dress(false); }

        public override void Dress(bool light)
        {
            Light = light;
            Ink = light ? D.C(0x22344A) : D.C(0xF4EDDC);
            Dim = light ? D.C(0x4F647C) : D.C(0x9A937F);
            Edge = light ? Color.FromArgb(40, 20, 50, 90) : Color.FromArgb(38, 255, 240, 200);
        }

        public override RectangleF Digits(RectangleF c) => new RectangleF(c.X + c.Width / 2 - 25, c.Y + 117, 50, 26);
        public override RectangleF Track(RectangleF c) => new RectangleF(c.X, c.Y + 8, c.Width, 116);

        public override void Back(Graphics g, RectangleF r)
        {
            if (Light) D.Grad(g, r, 90, D.C(0xD6E9FA), D.C(0xF1F7FD));
            else g.Clear(D.C(0x050506));
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            float v = it.Level, x = c.X + c.Width / 2, y = c.Y + 66, r = 32;
            D.Halo(g, x, y, 42 + v * 24, D.A(Light ? D.C(0xFFC24D) : D.C(0xFFD98A), 0.35f + v * 0.5f));
            D.Card(g, new RectangleF(x - r, y - r, r * 2, r * 2), r, q =>
            {
                float shift = v * (r * 2 + 1);
                q.Clear(Light ? D.Ramp(v, 0xF08A24, 0xFFAE2B, 0xFFC63D) : D.Ramp(v, 0xFFB347, 0xFFE3A0, 0xFFF9E8));
                D.Disc(q, x - shift * 0.86f, y - shift * 0.5f, r - 0.8f, Light ? D.C(0x7890A8) : D.C(0x050506));
            });
            D.T(g, it.Number, D.F(Face, 21), Ink, new RectangleF(c.X, c.Y + 116, c.Width, 26), 0);
            D.T(g, it.Name, D.F("Segoe UI", 12), Dim, new RectangleF(c.X, c.Y + 144, c.Width, 18), 0);
        }
    }

    sealed class Hearts : Design
    {
        static readonly string[] Shape = { "0110110", "1211111", "1111111", "0111110", "0011100", "0001000" };
        const int Count = 10;

        public Hearts() { Name = "Hearts"; Step = 58; Radius = 0; RingRadius = 0; Face = "Consolas"; Dress(false); }

        public override void Dress(bool light)
        {
            Light = light;
            Ink = light ? D.C(0x1A1A48) : Color.White;
            Dim = light ? D.C(0x484A8A) : D.C(0xA9A6E5);
            Edge = light ? D.C(0x1A1A48) : D.C(0xF8F8F8);
        }

        public override RectangleF Digits(RectangleF c) => new RectangleF(c.Right - 51, c.Y - 1, 48, 21);
        public override RectangleF Track(RectangleF c) => new RectangleF(c.X, c.Y + 22, c.Width, 24);
        public override RectangleF Ring(RectangleF c) => new RectangleF(c.X - 3, c.Y - 4, c.Width + 6, c.Height - 3);

        public override void Back(Graphics g, RectangleF r)
        {
            g.Clear(Light ? D.C(0xDCE4FF) : D.C(0x1A1A48));
            using (var p = new Pen(Edge, 3) { Alignment = PenAlignment.Inset }) g.DrawRectangle(p, 5, 5, r.Width - 11, r.Height - 11);
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var f = D.F(Face, 14, FontStyle.Bold);
            D.T(g, it.Name.ToUpperInvariant(), f, Ink, new RectangleF(c.X + 2, c.Y + 1, 210, 18));
            D.T(g, it.Number, f, Light ? D.C(0xB0184A) : D.C(0xFFE14D), new RectangleF(c.Right - 62, c.Y + 1, 60, 18), 1);
            var t = Track(c);
            const float px = 3;
            float step = t.Width / Count;
            var keep = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            using (var red = new SolidBrush(D.C(0xF83850)))
            using (var shine = new SolidBrush(D.C(0xFFD0D0)))
            using (var off = new SolidBrush(Light ? D.C(0xAEBAEA) : D.C(0x3B3B78)))
                for (int i = 0; i < Count; i++)
                {
                    float full = it.Level * Count - i;
                    float left = t.X + i * step + (step - 7 * px) / 2;
                    for (int y = 0; y < 6; y++)
                        for (int x = 0; x < 7; x++)
                        {
                            char k = Shape[y][x];
                            if (k == '0') continue;
                            bool on = full >= 0.95f || (x < 3 && full >= 0.45f);
                            g.FillRectangle(!on ? off : k == '2' ? shine : red, left + x * px, t.Y + 3 + y * px, px, px);
                        }
                }
            g.SmoothingMode = keep;
        }
    }
}
