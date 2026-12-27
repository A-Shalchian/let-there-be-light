using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LetThereBeLight
{
    static class Designs
    {
        public static readonly Design[] All =
        {
            new Horizon(), new Fluent(true), new Fluent(false), new Capsule(), new Pillars(),
            new Dial(), new Eclipse(), new Terminal(), new Hearts(), new Blueprint(),
            new Neon(), new Filament(), new Swiss(), new Mixer(), new Candle(),
            new Gauge(), new Sketch(), new Tide(), new Blinds(), new Halftone()
        };

        public static int Find(string name) => Math.Max(0, Array.FindIndex(All, d => d.Name == name));
    }

    sealed class Horizon : Design
    {
        public Horizon()
        {
            Name = "Horizon"; Step = 90; Radius = 18; Face = "Segoe UI Semibold";
            Dim = D.C(0x9AA3C7);
        }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + 18, c.Y, c.Width - 36, c.Height);
        public override void Back(Graphics g, RectangleF r) => D.Grad(g, r, 90, D.C(0x161A33), D.C(0x0C0E1E));

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            float v = it.Level;
            var box = new RectangleF(c.X, c.Y, c.Width, c.Height - 10);
            var t = Track(c);
            D.Card(g, box, 12, q =>
            {
                D.Grad(q, box, 90,
                    D.Ramp(v, 0x070A20, 0x1B1B4F, 0x4A3B8F, 0x3F7FD6, 0x2F93F0),
                    D.Ramp(v, 0x141A45, 0x5A2F72, 0xF0785A, 0xFFC98A, 0xCDEBFF));
                for (int i = 0; i < 26; i++)
                {
                    float sx = box.X + (i * 97 % 307) / 307f * box.Width, sy = box.Y + (i * 53 % 50);
                    D.Disc(q, sx, sy, i % 4 == 0 ? 1.1f : 0.7f, D.A(Color.White, (0.8f - v * 2.2f) * (i % 3 == 0 ? 1 : 0.6f)));
                }
                float x = t.X + v * t.Width, y = box.Bottom - 20 - (float)Math.Sin(v * Math.PI / 2) * 38;
                D.Halo(q, x, y, 26 + v * 46, D.A(D.Ramp(v, 0xFF7A4A, 0xFFB060, 0xFFF3C4), 0.75f));
                D.Disc(q, x, y, 11, D.Ramp(v, 0xFF8B5E, 0xFFC36B, 0xFFFBE6));
                Hill(q, box, 24, 0.3f, D.Ramp(v, 0x10163A, 0x44305F, 0x4F7F7A, 0x5FA36E));
                Hill(q, box, 13, 2.4f, D.Ramp(v, 0x090D24, 0x241C41, 0x2F5753, 0x3B7A4B));
            });
            D.T(g, it.Name, D.F(Face, 13), Color.White, new RectangleF(box.X + 14, box.Y + 9, 190, 20));
            D.T(g, it.Percent, D.F(Face, 13), Color.White, new RectangleF(box.Right - 74, box.Y + 9, 60, 20), 1);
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

    sealed class Fluent : Design
    {
        readonly bool dark;
        readonly Color accent;

        public Fluent(bool dark)
        {
            this.dark = dark;
            Name = dark ? "Native dark" : "Native light";
            Face = "Segoe UI Variable Text"; Radius = 9; Step = 60;
            Ink = dark ? Color.White : D.C(0x1B1B1B);
            Dim = dark ? D.C(0xA8A8A8) : D.C(0x5E5E5E);
            Edge = dark ? Color.FromArgb(50, 255, 255, 255) : Color.FromArgb(40, 0, 0, 0);
            accent = dark ? D.C(0x60CDFF) : D.C(0x005FB8);
        }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + 42, c.Y + 36, c.Width - 92, 4);

        public override void Back(Graphics g, RectangleF r)
        {
            g.Clear(dark ? D.C(0x2A2A2C) : D.C(0xF3F3F5));
            using (var b = new SolidBrush(dark ? D.C(0x222224) : D.C(0xE9E9EC))) g.FillRectangle(b, r.X, r.Bottom - Foot - 1, r.Width, Foot + 2);
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            float x = t.X + t.Width * it.Level, y = t.Y + 2;
            D.Glyph(g, it.Kind, c.X + 13, y, 20, Ink);
            D.T(g, it.Name, D.F(Face, 12), Dim, new RectangleF(t.X, c.Y + 6, 200, 18));
            D.Fill(g, t, 2, dark ? D.C(0x9A9A9A) : D.C(0x8A8A8A));
            D.Fill(g, new RectangleF(t.X, t.Y, x - t.X, 4), 2, accent);
            D.Disc(g, x, y, 10, dark ? D.C(0x454545) : Color.White);
            using (var p = new Pen(Color.FromArgb(40, 0, 0, 0))) g.DrawEllipse(p, x - 10, y - 10, 20, 20);
            D.Disc(g, x, y, 6, accent);
            D.T(g, it.Number, D.F(Face, 14), Ink, new RectangleF(c.Right - 40, y - 12, 40, 24), 1);
        }
    }

    sealed class Capsule : Design
    {
        public Capsule() { Name = "Capsule"; Step = 60; Radius = 26; Face = "Segoe UI Semibold"; Dim = Color.FromArgb(190, 255, 255, 255); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X, c.Y, c.Width, c.Height - 10);

        public override void Back(Graphics g, RectangleF r)
        {
            D.Grad(g, r, 60, D.C(0x31487A), D.C(0x6B5B95), D.C(0xC77B8B));
            D.Halo(g, r.Right - 40, r.Y + 20, 190, Color.FromArgb(150, 255, 190, 140));
            D.Halo(g, r.X + 30, r.Bottom, 170, Color.FromArgb(150, 60, 170, 200));
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            float x = t.X + t.Width * it.Level;
            D.Card(g, t, t.Height / 2, q =>
            {
                using (var b = new SolidBrush(Color.FromArgb(70, 20, 20, 45))) q.FillRectangle(b, t);
                using (var b = new SolidBrush(Color.FromArgb(240, 255, 255, 255))) q.FillRectangle(b, t.X, t.Y, x - t.X, t.Height);
            });
            D.Clip(g, new RectangleF(t.X, t.Y, x - t.X, t.Height), () => Label(g, t, it, D.C(0x4A4668)));
            D.Clip(g, new RectangleF(x, t.Y, t.Right - x, t.Height), () => Label(g, t, it, Color.White));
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
        public Pillars() { Name = "Pillars"; Columns = true; Step = 96; Tall = 212; Axis = Axis.Up; Radius = 30; Face = "Segoe UI Semibold"; Dim = D.C(0x8E8E93); Edge = Color.FromArgb(46, 255, 255, 255); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + c.Width / 2 - 36, c.Y + 4, 72, 176);
        public override void Back(Graphics g, RectangleF r) => g.Clear(D.C(0x111113));

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            float y = t.Bottom - t.Height * it.Level;
            D.Card(g, t, 24, q =>
            {
                using (var b = new SolidBrush(D.C(0x2C2C30))) q.FillRectangle(b, t);
                using (var b = new SolidBrush(it.Kind == Kind.All ? D.C(0xFFD60A) : D.C(0xF5F5F7))) q.FillRectangle(b, t.X, y, t.Width, t.Bottom - y);
            });
            D.Clip(g, new RectangleF(t.X, y, t.Width, t.Bottom - y), () => Label(g, t, it, D.C(0x3A3A3C)));
            D.Clip(g, new RectangleF(t.X, t.Y, t.Width, y - t.Y), () => Label(g, t, it, D.C(0xE5E5EA)));
            D.T(g, it.Name, D.F(Face, 12), Dim, new RectangleF(c.X, t.Bottom + 8, c.Width, 20), 0);
        }

        void Label(Graphics g, RectangleF t, Item it, Color c)
        {
            D.Glyph(g, it.Kind, t.X + 36, t.Bottom - 28, 24, c);
            D.T(g, it.Number, D.F(Face, 17), c, new RectangleF(t.X, t.Y + 12, 72, 24), 0);
        }
    }

    sealed class Dial : Design
    {
        public Dial() { Name = "Dial"; Columns = true; Step = 118; Tall = 158; Axis = Axis.Dial; Radius = 16; Face = "Bahnschrift"; Dim = D.C(0x8B8F98); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + c.Width / 2 - 52, c.Y + 8, 104, 104);
        public override void Back(Graphics g, RectangleF r) => D.Grad(g, r, 90, D.C(0x2D3036), D.C(0x1B1D21));

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            float x = t.X + 52, y = t.Y + 52;
            const int ticks = 31;
            for (int i = 0; i < ticks; i++)
            {
                double a = (135 + 270.0 * i / (ticks - 1)) * Math.PI / 180;
                float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                bool lit = it.Level > 0.005f && i <= it.Level * (ticks - 1) + 0.01f;
                D.Line(g, lit ? D.C(0xFFA62B) : D.C(0x474B53), 2.2f, x + cos * 46, y + sin * 46, x + cos * 52, y + sin * 52, true);
            }
            D.Disc(g, x, y + 4, 38, Color.FromArgb(90, 0, 0, 0));
            var knob = new RectangleF(x - 37, y - 37, 74, 74);
            using (var b = new LinearGradientBrush(knob, D.C(0x5B606A), D.C(0x24272C), 90f)) g.FillEllipse(b, knob);
            var top = RectangleF.Inflate(knob, -4, -4);
            using (var b = new LinearGradientBrush(top, D.C(0x363A41), D.C(0x474C55), 90f)) g.FillEllipse(b, top);
            double at = (135 + 270 * it.Level) * Math.PI / 180;
            D.Line(g, D.C(0xFFB84D), 3.4f, x + (float)Math.Cos(at) * 21, y + (float)Math.Sin(at) * 21, x + (float)Math.Cos(at) * 29, y + (float)Math.Sin(at) * 29, true);
            D.T(g, it.Number, D.F(Face, 18), Color.White, new RectangleF(x - 25, y - 14, 50, 28), 0);
            D.T(g, it.Name, D.F(Face, 13), Dim, new RectangleF(c.X, t.Bottom + 12, c.Width, 20), 0);
        }
    }

    sealed class Eclipse : Design
    {
        public Eclipse() { Name = "Eclipse"; Columns = true; Step = 118; Tall = 168; Axis = Axis.Up; Radius = 4; Face = "Segoe UI Light"; Dim = D.C(0x8D8778); Edge = Color.FromArgb(38, 255, 240, 200); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X, c.Y + 8, c.Width, 116);
        public override void Back(Graphics g, RectangleF r) => g.Clear(D.C(0x050506));

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            float v = it.Level, x = c.X + c.Width / 2, y = c.Y + 66, r = 32;
            D.Halo(g, x, y, 42 + v * 24, D.A(D.C(0xFFD98A), 0.35f + v * 0.5f));
            D.Card(g, new RectangleF(x - r, y - r, r * 2, r * 2), r, q =>
            {
                float shift = v * (r * 2 + 1);
                q.Clear(D.Ramp(v, 0xFFB347, 0xFFE3A0, 0xFFF9E8));
                D.Disc(q, x - shift * 0.86f, y - shift * 0.5f, r - 0.8f, D.C(0x050506));
            });
            D.T(g, it.Number, D.F(Face, 21), D.C(0xF4EDDC), new RectangleF(c.X, c.Y + 116, c.Width, 26), 0);
            D.T(g, it.Name, D.F("Segoe UI", 12), Dim, new RectangleF(c.X, c.Y + 144, c.Width, 18), 0);
        }
    }

    sealed class Terminal : Design
    {
        const int Blocks = 20;
        public Terminal() { Name = "terminal"; Step = 52; Radius = 6; Face = "Cascadia Mono"; Ink = D.C(0x4DF58B); Dim = D.C(0x2C9C5A); Edge = Color.FromArgb(90, 77, 245, 139); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + 12, c.Y + 24, c.Width - 72, 18);

        public override void Back(Graphics g, RectangleF r)
        {
            g.Clear(D.C(0x07110B));
            for (float y = r.Y; y < r.Bottom; y += 3) D.Line(g, Color.FromArgb(38, 0, 0, 0), 1, r.X, y, r.Right, y);
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            var f = D.F(Face, 13);
            D.T(g, "$ light --" + it.Name.ToLowerInvariant().Replace(' ', '-'), f, Dim, new RectangleF(c.X, c.Y + 1, c.Width, 20));
            D.T(g, "[", f, Ink, new RectangleF(c.X, t.Y, 10, 18));
            D.T(g, "]", f, Ink, new RectangleF(t.Right + 1, t.Y, 10, 18));
            float w = t.Width / Blocks;
            int lit = (int)Math.Round(it.Level * Blocks);
            for (int i = 0; i < Blocks; i++)
            {
                if (i < lit) using (var b = new SolidBrush(Ink)) g.FillRectangle(b, t.X + i * w, t.Y + 3, w - 2, 12);
                else D.Disc(g, t.X + i * w + w / 2 - 1, t.Y + 9, 1.2f, Dim);
            }
            D.T(g, it.Percent, f, Ink, new RectangleF(c.Right - 48, t.Y, 48, 18), 1);
        }
    }

    sealed class Hearts : Design
    {
        static readonly string[] Shape = { "0110110", "1211111", "1111111", "0111110", "0011100", "0001000" };
        const int Count = 10;
        public Hearts() { Name = "HEARTS"; Step = 58; Radius = 0; Face = "Consolas"; Dim = D.C(0xA9A6E5); Edge = D.C(0xF8F8F8); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X, c.Y + 22, c.Width, 24);
        public override void Back(Graphics g, RectangleF r)
        {
            g.Clear(D.C(0x1A1A48));
            using (var p = new Pen(D.C(0xF8F8F8), 3)) { p.Alignment = PenAlignment.Inset; g.DrawRectangle(p, 5, 5, r.Width - 11, r.Height - 11); }
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var f = D.F(Face, 14, FontStyle.Bold);
            D.T(g, it.Name.ToUpperInvariant(), f, Color.White, new RectangleF(c.X + 2, c.Y + 1, 210, 18));
            D.T(g, it.Number, f, D.C(0xFFE14D), new RectangleF(c.Right - 62, c.Y + 1, 60, 18), 1);
            var t = Track(c);
            const float px = 3;
            float step = t.Width / Count;
            var keep = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            using (var red = new SolidBrush(D.C(0xF83850)))
            using (var shine = new SolidBrush(D.C(0xFFD0D0)))
            using (var off = new SolidBrush(D.C(0x3B3B78)))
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

    sealed class Blueprint : Design
    {
        public Blueprint() { Name = "Blueprint"; Step = 70; Radius = 2; Face = "Bahnschrift Light"; Dim = D.C(0xA9C8F0); Edge = Color.FromArgb(120, 255, 255, 255); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + 6, c.Y + 38, c.Width - 12, 18);

        public override void Back(Graphics g, RectangleF r)
        {
            g.Clear(D.C(0x174A8C));
            for (int i = 0; i * 10 < r.Width; i++) D.Line(g, Color.FromArgb(i % 5 == 0 ? 42 : 18, 255, 255, 255), 1, i * 10, 0, i * 10, r.Bottom);
            for (int i = 0; i * 10 < r.Height; i++) D.Line(g, Color.FromArgb(i % 5 == 0 ? 42 : 18, 255, 255, 255), 1, 0, i * 10, r.Right, i * 10);
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            var white = Color.FromArgb(235, 255, 255, 255);
            D.T(g, it.Name, D.F(Face, 14), white, new RectangleF(c.X + 6, c.Y + 2, 200, 20));
            D.Line(g, white, 1.2f, t.X, t.Y + 12, t.Right, t.Y + 12);
            for (int i = 0; i <= 50; i++)
            {
                float tx = t.X + t.Width * i / 50f, h = i % 25 == 0 ? 11 : i % 5 == 0 ? 8 : 4;
                D.Line(g, white, i % 5 == 0 ? 1.1f : 0.7f, tx, t.Y + 12, tx, t.Y + 12 + h);
            }
            float x = t.X + t.Width * it.Level;
            using (var p = new Pen(white, 1) { DashPattern = new[] { 4f, 3f } }) g.DrawLine(p, x, t.Y - 6, x, t.Y + 24);
            using (var b = new SolidBrush(D.C(0xFFE27A))) g.FillPolygon(b, new[] { new PointF(x, t.Y + 11), new PointF(x - 6, t.Y), new PointF(x + 6, t.Y) });
            var tag = new RectangleF(Math.Max(c.X + 90, Math.Min(c.Right - 54, x - 26)), c.Y + 3, 52, 19);
            D.T(g, it.Percent, D.F(Face, 14), D.C(0xFFE27A), tag, 0);
        }
    }

    sealed class Neon : Design
    {
        static readonly int[] Tubes = { 0xFF3DAE, 0x2DE2FF, 0xB6FF3D, 0xFF9A3D };
        public Neon() { Name = "Neon"; Step = 62; Radius = 16; Face = "Century Gothic"; Dim = D.C(0x9B86C2); Edge = Color.FromArgb(70, 200, 120, 255); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + 10, c.Y + 38, c.Width - 20, 6);

        public override void Back(Graphics g, RectangleF r)
        {
            D.Grad(g, r, 90, D.C(0x1C0F30), D.C(0x0E0819));
            for (int row = 0; row * 22 < r.Height; row++)
            {
                D.Line(g, Color.FromArgb(70, 0, 0, 0), 1.5f, 0, row * 22, r.Right, row * 22);
                for (int k = 0; k * 48 < r.Width + 48; k++) D.Line(g, Color.FromArgb(70, 0, 0, 0), 1.5f, k * 48 + row % 2 * 24, row * 22, k * 48 + row % 2 * 24, row * 22 + 22);
            }
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            var tube = D.C(Tubes[(int)it.Kind]);
            float x = t.X + t.Width * it.Level, y = t.Y + 3;
            D.Line(g, Color.FromArgb(60, 255, 255, 255), 6, t.X, y, t.Right, y, true);
            if (it.Level > 0.004f)
            {
                for (int i = 6; i >= 1; i--) D.Line(g, D.A(tube, 0.075f), 6 + i * 4.5f, t.X, y, x, y, true);
                D.Line(g, tube, 6, t.X, y, x, y, true);
                D.Line(g, D.Mix(tube, Color.White, 0.85f), 2.4f, t.X, y, x, y, true);
            }
            D.T(g, it.Name, D.F(Face, 14), D.Mix(tube, Color.White, 0.55f), new RectangleF(t.X - 2, c.Y + 4, 200, 20));
            D.T(g, it.Number, D.F(Face, 14), D.Mix(tube, Color.White, 0.55f), new RectangleF(c.Right - 72, c.Y + 4, 64, 20), 1);
        }
    }

    sealed class Filament : Design
    {
        public Filament() { Name = "Filament"; Columns = true; Step = 112; Tall = 186; Axis = Axis.Up; Radius = 14; Face = "Georgia"; Ink = D.C(0xF4DDB8); Dim = D.C(0xA98F6C); Edge = Color.FromArgb(40, 255, 210, 140); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X, c.Y + 18, c.Width, 112);
        public override void Back(Graphics g, RectangleF r) => D.Grad(g, r, 90, D.C(0x2A1D14), D.C(0x150E09));

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            float v = it.Level, x = c.X + c.Width / 2, y = c.Y + 78, r = 31;
            var glow = D.Ramp(v, 0xFF6A1F, 0xFFA63D, 0xFFDFA0);
            D.Line(g, D.C(0x0B0705), 2.4f, x, c.Y - 16, x, c.Y + 16);
            D.Halo(g, x, y, 34 + v * 46, D.A(glow, v * 0.85f));
            var cap = new RectangleF(x - 11, c.Y + 14, 22, 24);
            using (var b = new LinearGradientBrush(RectangleF.Inflate(cap, 1, 1), D.C(0x6E5637), D.C(0xD3B27A), 0f)) { b.SetSigmaBellShape(0.4f); D.Fill(g, cap, 4, b); }
            for (int i = 0; i < 3; i++) D.Line(g, Color.FromArgb(90, 0, 0, 0), 1, cap.X + 1, cap.Y + 7 + i * 5, cap.Right - 1, cap.Y + 9 + i * 5);
            using (var p = new GraphicsPath())
            {
                p.AddBezier(x - 9, cap.Bottom - 1, x - 10, y - 26, x - r, y - 22, x - r, y + 3);
                p.AddArc(x - r, y - r + 5, r * 2, r * 2, 180, -180);
                p.AddBezier(x + r, y + 3, x + r, y - 22, x + 10, y - 26, x + 9, cap.Bottom - 1);
                p.CloseFigure();
                using (var b = new SolidBrush(D.A(glow, 0.08f + v * 0.42f))) g.FillPath(b, p);
                using (var pen = new Pen(Color.FromArgb(130, 255, 232, 200), 1.3f)) g.DrawPath(pen, p);
            }
            D.Line(g, Color.FromArgb(150, 160, 130, 95), 1, x - 4, cap.Bottom, x - 13, y);
            D.Line(g, Color.FromArgb(150, 160, 130, 95), 1, x + 4, cap.Bottom, x + 13, y);
            var coil = new PointF[14];
            for (int i = 0; i < coil.Length; i++) coil[i] = new PointF(x - 13 + i * 2, y + (i % 2 == 0 ? 0 : 8));
            D.Halo(g, x, y + 4, 24, D.A(D.C(0xFFF0C8), v));
            using (var p = new Pen(D.Ramp(v, 0x6B4527, 0xFF9A3D, 0xFFF1CF), 1.8f) { LineJoin = LineJoin.Round }) g.DrawLines(p, coil);
            D.T(g, it.Number, D.F(Face, 19), Ink, new RectangleF(c.X, c.Y + 134, c.Width, 26), 0);
            D.T(g, it.Name, D.F(Face, 12.5f, FontStyle.Italic), Dim, new RectangleF(c.X, c.Y + 162, c.Width, 20), 0);
        }
    }

    sealed class Swiss : Design
    {
        public Swiss() { Name = "Poster"; Step = 88; Radius = 0; Face = "Segoe UI Black"; Ink = D.C(0x111111); Dim = D.C(0x6A6A6A); Edge = Color.FromArgb(60, 0, 0, 0); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + 122, c.Y + 14, c.Width - 122, 58);
        public override void Back(Graphics g, RectangleF r) => g.Clear(D.C(0xF2F2F0));

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            D.Line(g, Ink, 2, c.X, c.Y + 2, c.Right, c.Y + 2);
            D.T(g, it.Number, D.F(Face, 60), Ink, new RectangleF(c.X - 4, c.Y + 2, 130, 84), -1);
            D.T(g, it.Name, D.F("Segoe UI Semibold", 14), Ink, new RectangleF(t.X, c.Y + 12, t.Width, 20));
            float y = c.Y + 44;
            using (var b = new SolidBrush(D.C(0xD6D6D2))) g.FillRectangle(b, t.X, y, t.Width, 26);
            using (var b = new SolidBrush(D.C(0xE3211C))) g.FillRectangle(b, t.X, y, t.Width * it.Level, 26);
        }
    }

    sealed class Mixer : Design
    {
        public Mixer() { Name = "Mixer"; Columns = true; Step = 104; Tall = 214; Axis = Axis.Up; Radius = 8; Face = "Bahnschrift SemiCondensed"; Ink = D.C(0x23262A); Dim = D.C(0x5C626A); Edge = Color.FromArgb(90, 0, 0, 0); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + 8, c.Y + 18, c.Width - 16, 142);

        public override void Back(Graphics g, RectangleF r)
        {
            D.Grad(g, r, 90, D.C(0xD3D7DB), D.C(0xB2B8BE));
            for (float y = 0; y < r.Height; y += 2) D.Line(g, Color.FromArgb((int)(y * 7 % 11) + 4, 255, 255, 255), 1, 0, y, r.Right, y);
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            float x = c.X + c.Width / 2 - 12, y = t.Bottom - t.Height * it.Level;
            for (int i = 0; i <= 10; i++)
            {
                float ty = t.Bottom - t.Height * i / 10f;
                D.Line(g, D.C(0x6C737B), i % 5 == 0 ? 1.6f : 1, x - 20, ty, x + 20, ty);
            }
            D.Fill(g, new RectangleF(x - 3, t.Y - 6, 6, t.Height + 12), 3, D.C(0x1A1C1F));
            float mx = x + 34;
            D.Fill(g, new RectangleF(mx - 3, t.Y - 4, 14, t.Height + 8), 3, D.C(0x1A1C1F));
            const int leds = 18;
            for (int i = 0; i < leds; i++)
            {
                float lh = t.Height / leds;
                bool on = it.Level > 0.005f && i < it.Level * leds;
                var col = i > 14 ? D.C(0xFF4A3D) : i > 10 ? D.C(0xFFC93D) : D.C(0x47E06A);
                using (var b = new SolidBrush(on ? col : D.Mix(col, D.C(0x1A1C1F), 0.82f))) g.FillRectangle(b, mx, t.Bottom - (i + 1) * lh + 1, 8, lh - 2);
            }
            D.Fill(g, new RectangleF(x - 17, y - 9, 34, 24), 4, Color.FromArgb(60, 0, 0, 0));
            var cap = new RectangleF(x - 17, y - 12, 34, 24);
            using (var b = new LinearGradientBrush(RectangleF.Inflate(cap, 1, 1), D.C(0x5A6068), D.C(0x24272B), 90f)) D.Fill(g, cap, 4, b);
            D.Line(g, Color.White, 2, cap.X + 3, y, cap.Right - 3, y);
            var tape = new RectangleF(c.X + 6, c.Y + 178, c.Width - 12, 24);
            using (var b = new SolidBrush(D.C(0xF4F0DF))) g.FillRectangle(b, tape);
            D.T(g, it.Name + "  " + it.Number, D.F(Face, 13), Ink, tape, 0);
        }
    }

    sealed class Candle : Design
    {
        public Candle() { Name = "Candlelight"; Columns = true; Step = 104; Tall = 206; Axis = Axis.Up; Radius = 20; Face = "Palatino Linotype"; Ink = D.C(0xFFE9CF); Dim = D.C(0xB08A9A); Edge = Color.FromArgb(36, 255, 200, 200); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X, c.Y + 52, c.Width, 96);
        public override void Back(Graphics g, RectangleF r) => D.Grad(g, r, 90, D.C(0x2B1226), D.C(0x3D1A2B));

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            float v = it.Level, x = c.X + c.Width / 2, foot = c.Y + 160, top = foot - 16 - v * 86;
            if (v > 0.005f) D.Halo(g, x, top - 18, 30 + v * 50, D.A(D.C(0xFFB056), 0.3f + v * 0.5f));
            D.Disc(g, x, foot, 0.1f, Dim);
            using (var b = new SolidBrush(D.C(0x8E5B3F))) g.FillEllipse(b, x - 30, foot - 7, 60, 14);
            using (var b = new SolidBrush(D.C(0xC08457))) g.FillEllipse(b, x - 30, foot - 9, 60, 13);
            var wax = new RectangleF(x - 13, top, 26, foot - top);
            using (var b = new LinearGradientBrush(new RectangleF(wax.X, wax.Y - 1, wax.Width, wax.Height + 2), D.Mix(D.C(0xE8CDB4), D.C(0xFFD9A0), v), D.C(0xCFA98E), 90f)) D.Fill(g, wax, 5, b);
            D.Fill(g, new RectangleF(x + 5, top + 2, 6, Math.Min(22, wax.Height - 3)), 3, D.C(0xFFF0DC));
            using (var b = new SolidBrush(D.C(0xFFF3E2))) g.FillEllipse(b, x - 13, top - 3, 26, 8);
            D.Line(g, D.C(0x3A1E1A), 1.8f, x, top + 1, x + 1, top - 7, true);
            if (v > 0.005f)
            {
                Flame(g, x + 0.5f, top - 4, 7 + v * 3, 20 + v * 10, D.C(0xFF9A33));
                Flame(g, x + 0.5f, top - 4, 4 + v * 2, 12 + v * 6, D.C(0xFFF1BE));
            }
            else Smoke(g, x + 1, top - 10);
            D.T(g, it.Name, D.F(Face, 13), Dim, new RectangleF(c.X, c.Y + 174, c.Width / 2 + 14, 22), 1);
            D.T(g, it.Number, D.F(Face, 15, FontStyle.Bold), Ink, new RectangleF(x + 19, c.Y + 173, 40, 22));
        }

        static void Flame(Graphics g, float x, float y, float w, float h, Color c)
        {
            using (var p = new GraphicsPath())
            {
                p.AddBezier(x, y, x - w * 1.5f, y - h * 0.15f, x - w * 0.6f, y - h * 0.55f, x, y - h);
                p.AddBezier(x, y - h, x + w * 0.6f, y - h * 0.55f, x + w * 1.5f, y - h * 0.15f, x, y);
                using (var b = new SolidBrush(c)) g.FillPath(b, p);
            }
        }

        static void Smoke(Graphics g, float x, float y)
        {
            using (var p = new Pen(Color.FromArgb(90, 230, 210, 220), 1.6f)) g.DrawBezier(p, x, y, x - 8, y - 10, x + 9, y - 18, x, y - 30);
        }
    }

    sealed class Gauge : Design
    {
        public Gauge() { Name = "Needle"; Columns = true; Step = 136; Tall = 122; Axis = Axis.Across; Radius = 10; Face = "Century Schoolbook"; Ink = D.C(0xE9D9BD); Dim = D.C(0xB59C7A); Edge = Color.FromArgb(80, 0, 0, 0); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + 20, c.Y, c.Width - 40, c.Height);

        public override void Back(Graphics g, RectangleF r)
        {
            D.Grad(g, r, 90, D.C(0x5A3A25), D.C(0x3B2416));
            for (int i = 0; i < 30; i++)
            {
                float y = i * 11 + i * i % 7;
                using (var p = new Pen(Color.FromArgb(22 + i * 5 % 20, 20, 8, 0), 1 + i % 3)) g.DrawBezier(p, 0, y, r.Width * 0.3f, y + 7, r.Width * 0.6f, y - 8, r.Width, y + 3);
            }
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            float v = it.Level;
            var face = new RectangleF(c.X + 5, c.Y + 2, c.Width - 10, 106);
            D.Fill(g, RectangleF.Inflate(face, 3, 3), 9, D.C(0x1D1712));
            D.Card(g, face, 6, q =>
            {
                D.Grad(q, face, 90, D.C(0xFFF3D2), D.C(0xEFD49B));
                D.Halo(q, face.X + face.Width / 2, face.Bottom, 90, Color.FromArgb((int)(v * 200), 255, 214, 120));
                float x = face.X + face.Width / 2, y = face.Bottom + 6;
                const float r = 80;
                using (var p = new Pen(D.C(0x3B2A18), 1.6f)) q.DrawArc(p, x - r, y - r, r * 2, r * 2, 225, 65);
                using (var p = new Pen(D.C(0xC8321E), 4)) q.DrawArc(p, x - r, y - r, r * 2, r * 2, 290, 25);
                for (int i = 0; i <= 10; i++)
                {
                    double a = (225 + i * 9) * Math.PI / 180;
                    float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a), len = i % 5 == 0 ? 9 : 5;
                    D.Line(q, D.C(i > 7 ? 0xC8321E : 0x3B2A18), 1.4f, x + cos * r, y + sin * r, x + cos * (r + len), y + sin * (r + len));
                }
                double n = (225 + v * 90) * Math.PI / 180;
                D.Line(q, Color.FromArgb(50, 0, 0, 0), 2.2f, x + 2, y + 2, x + 2 + (float)Math.Cos(n) * 86, y + 3 + (float)Math.Sin(n) * 86);
                D.Line(q, D.C(0x1B120A), 1.7f, x, y, x + (float)Math.Cos(n) * 86, y + (float)Math.Sin(n) * 86);
                D.Disc(q, x, y, 15, D.C(0x1B120A));
                D.T(q, it.Name, D.F(Face, 11), D.C(0x4A3520), new RectangleF(face.X + 8, face.Y + 4, face.Width - 34, 16));
                D.T(q, it.Number, D.F(Face, 11), D.C(0x7A6040), new RectangleF(face.X, face.Y + 4, face.Width - 7, 16), 1);
            });
        }
    }

    sealed class Sketch : Design
    {
        public Sketch() { Name = "Doodle"; Step = 66; Radius = 5; Face = "Ink Free"; Ink = D.C(0x2A2F45); Dim = D.C(0x6A7192); Edge = Color.FromArgb(50, 0, 0, 0); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + 44, c.Y + 30, c.Width - 56, 22);

        public override void Back(Graphics g, RectangleF r)
        {
            g.Clear(D.C(0xFDFDFB));
            for (float y = 28; y < r.Height; y += 22) D.Line(g, D.C(0xC9DDF2), 1, 0, y, r.Right, y);
            D.Line(g, D.C(0xF2A0A8), 1.3f, 48, 0, 48, r.Bottom);
        }

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            float x = t.X + t.Width * it.Level;
            D.Glyph(g, it.Kind, c.X + 13, t.Y + 10, 24, Ink);
            D.T(g, it.Name, D.F(Face, 17, FontStyle.Bold), Ink, new RectangleF(t.X, c.Y + 2, 180, 24));
            D.T(g, it.Percent, D.F(Face, 17, FontStyle.Bold), Ink, new RectangleF(c.Right - 72, c.Y + 2, 60, 24), 1);
            for (float s = t.X + 3; s < x - 1; s += 5)
                D.Line(g, D.C(0xFFC53A), 2.6f, s, t.Bottom - 3 - Wob(s), Math.Min(s + 8, x), t.Y + 4 + Wob(s * 3), true);
            Rough(g, t.X, t.Y, t.Right, t.Y); Rough(g, t.Right, t.Y, t.Right, t.Bottom);
            Rough(g, t.Right, t.Bottom, t.X, t.Bottom); Rough(g, t.X, t.Bottom, t.X, t.Y);
            using (var p = new Pen(Ink, 2.2f)) { g.DrawEllipse(p, x - 7, t.Y - 4, 14, 30); }
            using (var p = new Pen(Ink, 1.2f)) { g.DrawEllipse(p, x - 6, t.Y - 5, 13, 31); }
        }

        static float Wob(float s) => (float)Math.Sin(s * 1.7) * 1.4f;

        void Rough(Graphics g, float x1, float y1, float x2, float y2)
        {
            var pts = new PointF[7];
            for (int i = 0; i < 7; i++)
            {
                float k = i / 6f;
                pts[i] = new PointF(x1 + (x2 - x1) * k + Wob(i * 2 + y1), y1 + (y2 - y1) * k + Wob(i * 3 + x1));
            }
            using (var p = new Pen(Ink, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawCurve(p, pts);
        }
    }

    sealed class Tide : Design
    {
        public Tide() { Name = "Tide"; Columns = true; Step = 114; Tall = 150; Axis = Axis.Up; Radius = 24; Face = "Segoe UI Semibold"; Ink = D.C(0x0E3A4F); Dim = D.C(0x4F7F92); Edge = Color.FromArgb(60, 255, 255, 255); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + c.Width / 2 - 47, c.Y + 6, 94, 94);
        public override void Back(Graphics g, RectangleF r) => D.Grad(g, r, 90, D.C(0xD9F1F5), D.C(0xB6DEE8));

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            float y = t.Bottom - t.Height * it.Level;
            D.Disc(g, t.X + 47, t.Y + 49, 49, Color.FromArgb(40, 10, 70, 90));
            D.Card(g, t, 47, q =>
            {
                q.Clear(D.C(0xF4FCFD));
                Wave(q, t, y - 2, 1.6f, D.C(0x8FD3E3));
                Wave(q, t, y + 2, 0, D.C(0x1E9CBF));
            });
            D.Stroke(g, t, 47, Color.White, 3);
            D.T(g, it.Number, D.F(Face, 24), it.Level > 0.52f ? Color.White : Ink, t, 0);
            D.T(g, it.Name, D.F(Face, 13), Ink, new RectangleF(c.X, t.Bottom + 12, c.Width, 20), 0);
        }

        static void Wave(Graphics g, RectangleF t, float y, float phase, Color c)
        {
            var pts = new PointF[14];
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(t.X - 8 + i * 9, y + (float)Math.Sin(i * 0.8 + phase) * 4);
            using (var p = new GraphicsPath())
            {
                p.AddCurve(pts);
                p.AddLine(t.Right + 12, t.Bottom + 8, t.X - 8, t.Bottom + 8);
                using (var b = new SolidBrush(c)) g.FillPath(b, p);
            }
        }
    }

    sealed class Blinds : Design
    {
        public Blinds() { Name = "Blinds"; Columns = true; Step = 112; Tall = 184; Axis = Axis.Up; Radius = 12; Face = "Segoe UI"; Ink = D.C(0x3D3A34); Dim = D.C(0x7E776A); Edge = Color.FromArgb(50, 0, 0, 0); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X + c.Width / 2 - 45, c.Y + 6, 90, 136);
        public override void Back(Graphics g, RectangleF r) => D.Grad(g, r, 90, D.C(0xD8D2C4), D.C(0xC3BBAA));

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            float v = it.Level;
            D.Fill(g, new RectangleF(t.X - 6, t.Y - 4, t.Width + 12, t.Height + 12), 3, Color.FromArgb(50, 60, 50, 30));
            D.Fill(g, new RectangleF(t.X - 6, t.Y - 6, t.Width + 12, t.Height + 12), 3, D.C(0xFBF8F0));
            var keep = g.Save();
            g.SetClip(t);
            D.Grad(g, t, 90, D.C(0x4FB0F5), D.C(0xBFE6FB), D.C(0xFFF2C9));
            D.Halo(g, t.X + 62, t.Y + 40, 52, Color.FromArgb(230, 255, 246, 200));
            D.Disc(g, t.X + 62, t.Y + 40, 13, D.C(0xFFFDF0));
            using (var b = new SolidBrush(D.C(0x5E9E6B))) g.FillEllipse(b, t.X - 30, t.Bottom - 26, 100, 70);
            using (var b = new SolidBrush(D.C(0x7DB97A))) g.FillEllipse(b, t.X + 30, t.Bottom - 18, 100, 60);
            const int slats = 12;
            float h = t.Height / slats, solid = h * (1 - v * 0.88f);
            for (int i = 0; i < slats; i++)
            {
                var s = new RectangleF(t.X, t.Y + i * h + (h - solid) / 2, t.Width, solid);
                using (var b = new LinearGradientBrush(new RectangleF(s.X, s.Y - 1, s.Width, s.Height + 2), D.Mix(D.C(0xB9A98C), D.C(0xF3E8D0), v), D.Mix(D.C(0x8C7D62), D.C(0xD9C8A6), v), 90f)) g.FillRectangle(b, s);
            }
            D.Line(g, D.C(0x8C7D62), 1, t.X + 18, t.Y, t.X + 18, t.Bottom);
            D.Line(g, D.C(0x8C7D62), 1, t.Right - 18, t.Y, t.Right - 18, t.Bottom);
            g.Restore(keep);
            D.T(g, it.Name + "  " + it.Number, D.F("Segoe UI Semibold", 13), Ink, new RectangleF(c.X, t.Bottom + 14, c.Width, 22), 0);
        }
    }

    sealed class Halftone : Design
    {
        public Halftone() { Name = "Halftone"; Step = 78; Radius = 0; Face = "Bahnschrift"; Ink = D.C(0x17151F); Dim = D.C(0x5A4A10); Edge = D.C(0x17151F); }

        public override RectangleF Track(RectangleF c) => new RectangleF(c.X, c.Y + 26, c.Width, 42);
        public override void Back(Graphics g, RectangleF r) => g.Clear(D.C(0xFFD21F));

        public override void Paint(Graphics g, RectangleF c, Item it)
        {
            var t = Track(c);
            const int cols = 37, rows = 5;
            float sx = t.Width / cols, sy = t.Height / rows;
            for (int i = 0; i < cols; i++)
                for (int j = 0; j < rows; j++)
                {
                    float k = (i + 0.5f) / cols;
                    bool on = it.Level > 0.005f && k <= it.Level;
                    float r = on ? 1.3f + k * 3.1f : 0.8f;
                    float shift = j % 2 * sx * 0.5f - sx * 0.25f;
                    D.Disc(g, t.X + (i + 0.5f) * sx + shift, t.Y + (j + 0.5f) * sy, r, on ? Ink : D.A(Ink, 0.4f));
                }
            D.T(g, it.Name, D.F(Face, 15, FontStyle.Bold), Ink, new RectangleF(c.X, c.Y + 2, 210, 20));
            D.T(g, it.Number, D.F(Face, 15, FontStyle.Bold), Ink, new RectangleF(c.Right - 60, c.Y + 2, 60, 20), 1);
        }
    }
}
