using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LetThereBeLight
{
    sealed class Logo
    {
        public readonly string Name;
        public readonly Action<Graphics, float, Color> Paint;
        readonly int[] tile;
        readonly Tint tint;

        public Logo(string name, Action<Graphics, float, Color> paint, Tint tint) : this(name, paint) => this.tint = tint;

        public Logo(string name, Action<Graphics, float, Color> paint, params int[] tile)
        {
            Name = name;
            Paint = paint;
            this.tile = tile;
        }

        public Bitmap Glyph(int size, Color c) => Sharp(size, g => Paint(g, size, c));
        public Bitmap Tile(int size) => Sharp(size, g => Tile(g, new RectangleF(0, 0, size, size)));

        static Bitmap Sharp(int size, Action<Graphics> paint)
        {
            int k = size <= 64 ? 8 : 4, wide = size * k;
            using (var big = new Bitmap(wide, wide, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(big))
                {
                    D.Quality(g);
                    g.ScaleTransform(k, k);
                    paint(g);
                }
                var from = Pixels(big, null);
                var to = new int[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int a = 0, r = 0, gr = 0, b = 0;
                        for (int j = 0; j < k; j++)
                            for (int i = 0; i < k; i++)
                            {
                                int p = from[(y * k + j) * wide + x * k + i];
                                a += (p >> 24) & 255; r += (p >> 16) & 255; gr += (p >> 8) & 255; b += p & 255;
                            }
                        int n = k * k, half = n / 2;
                        if (a < half) continue;
                        int Plain(int v) => Math.Min(255, (v * 255 + a / 2) / a);
                        to[y * size + x] = ((a + half) / n) << 24 | Plain(r) << 16 | Plain(gr) << 8 | Plain(b);
                    }
                var small = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                Pixels(small, to);
                return small;
            }
        }

        static int[] Pixels(Bitmap bmp, int[] write)
        {
            var data = bmp.LockBits(new Rectangle(Point.Empty, bmp.Size), write == null ? ImageLockMode.ReadOnly : ImageLockMode.WriteOnly, bmp.PixelFormat);
            var all = write ?? new int[bmp.Width * bmp.Height];
            if (write == null) Marshal.Copy(data.Scan0, all, 0, all.Length); else Marshal.Copy(all, 0, data.Scan0, all.Length);
            bmp.UnlockBits(data);
            return all;
        }

        public void Tile(Graphics g, RectangleF r)
        {
            if (tint != null) { Logos.DimmerTile(g, r, tint); return; }
            D.Card(g, r, r.Width * 0.23f, q =>
            {
                D.Grad(q, r, 90, Array.ConvertAll(tile, D.C));
                float s = r.Width * 0.66f;
                q.TranslateTransform(r.X + (r.Width - s) / 2, r.Y + (r.Height - s) / 2);
                Paint(q, s, Color.White);
            });
        }
    }

    static class Logos
    {
        static readonly int[] dawn = { 0x2B2F77, 0xE8645A, 0xFFC163 };
        static readonly int[] night = { 0x0D1233, 0x3A3F9E };
        static readonly int[] amber = { 0xFF9A3D, 0xF0564A };
        static readonly int[] day = { 0x2F93F0, 0x7CC8FF };
        static readonly int[] ink = { 0x2C2C32, 0x0F0F12 };

        public static readonly Tint[] Tints =
        {
            new Tint { Name = "Midnight gold", Back = new[] { 0x222A63, 0x0D1130 }, Dim = 0x4B529A, Mid = 0xE8785A, Bright = 0xFFD66B, SunTop = 0xFFE89A, SunLow = 0xFFA62B, Glow = 0.4f },
            new Tint { Name = "Black gold", Back = new[] { 0x2A2A2F, 0x0E0E11 }, Dim = 0x55524C, Mid = 0xC2702A, Bright = 0xFFC94D, SunTop = 0xFFE07A, SunLow = 0xFF9E1F, Glow = 0.3f },
            new Tint { Name = "Violet dusk", Back = new[] { 0x5B2BD9, 0x2A1180 }, Dim = 0x7A54E6, Mid = 0xFF7FA0, Bright = 0xFFD9A0, SunTop = 0xFFE9B8, SunLow = 0xFF8F6B, Glow = 0.4f },
            new Tint { Name = "Hot sunset", Back = new[] { 0xFF4F79, 0xFF9A3C }, Dim = 0xFFA58A, Mid = 0xFFD9C2, Bright = 0xFFFFFF, SunTop = 0xFFFFFF, SunLow = 0xFFF0C8 },
            new Tint { Name = "Sunflower", Back = new[] { 0xFFD84A, 0xFFAA1C }, Dim = 0xE09A1E, Mid = 0xA8562E, Bright = 0x2A2350, SunTop = 0x2F2860, SunLow = 0x1C1740 },
            new Tint { Name = "Clear sky", Back = new[] { 0x37A8FF, 0x1559F0 }, Dim = 0x5FA6FB, Mid = 0xA9E3FF, Bright = 0xFFF3B8, SunTop = 0xFFF6B0, SunLow = 0xFFCB3D, Glow = 0.25f },
            new Tint { Name = "Paper", Back = new[] { 0xFFFFFF, 0xF1ECE2 }, Dim = 0xD5CEC2, Mid = 0xFFC27A, Bright = 0xFF8A1F, SunTop = 0xFFB52E, SunLow = 0xFF6B2C },
            new Tint { Name = "Deep teal", Back = new[] { 0x0F6E78, 0x06303F }, Dim = 0x2E8790, Mid = 0x7FD0A0, Bright = 0xFFE08A, SunTop = 0xFFEFA8, SunLow = 0xFFB63E, Glow = 0.3f },
            new Tint { Name = "Horizon", Back = new[] { 0x342C86, 0xB2417F, 0xFF8A57 }, Dim = 0xA5588F, Mid = 0xFF9E8A, Bright = 0xFFF1C9, SunTop = 0xFFF6D2, SunLow = 0xFFD070, Glow = 0.3f },
            new Tint { Name = "Ember", Back = new[] { 0x3A1420, 0x16070D }, Dim = 0x7A3038, Mid = 0xE8553A, Bright = 0xFFB35C, SunTop = 0xFFC46A, SunLow = 0xFF4F3A, Glow = 0.4f }
        };

        public static readonly Logo[] All =
        {
            new Logo("Sun", Sun, dawn),
            new Logo("Sunrise", Sunrise, dawn),
            new Logo("Half and half", Half, ink),
            new Logo("Crescent", Crescent, night),
            new Logo("Bulb", Bulb, amber),
            new Logo("Screen", ScreenSun, day),
            new Logo("Slider", Slider, ink),
            new Logo("Dial", Dial, amber),
            new Logo("Spark", Spark, night),
            new Logo("Flame", Flame, amber),
            new Logo("Glow", Glow, night),
            new Logo("Horizon", Hills, dawn),
            new Logo("Day and night", DayNight, day),
            new Logo("Beam", Beam, ink),
            new Logo("Lamp", Lamp, amber),
            new Logo("Dimmer", Dimmer, Tints[2])
        };

        public static int Find(string name) => Math.Max(0, Array.FindIndex(All, l => l.Name == name));

        static void Rays(Graphics g, float x, float y, float from, float to, float w, Color c, int count, double start = 0, double sweep = 360)
        {
            for (int i = 0; i < count; i++)
            {
                double a = (start + sweep * i / (sweep >= 360 ? count : count - 1)) * Math.PI / 180;
                float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                D.Line(g, c, w, x + cos * from, y + sin * from, x + cos * to, y + sin * to, true);
            }
        }

        static void Shape(Graphics g, Color c, Action<GraphicsPath> build)
        {
            using (var p = new GraphicsPath())
            using (var b = new SolidBrush(c))
            {
                build(p);
                g.FillPath(b, p);
            }
        }

        static void Sun(Graphics g, float s, Color c)
        {
            D.Disc(g, s / 2, s / 2, s * 0.21f, c);
            Rays(g, s / 2, s / 2, s * 0.35f, s * 0.44f, s * 0.095f, c, 8);
        }

        static void Sunrise(Graphics g, float s, Color c)
        {
            Shape(g, c, p => p.AddPie(s * 0.25f, s * 0.36f, s * 0.5f, s * 0.5f, 180, 180));
            Rays(g, s / 2, s * 0.61f, s * 0.36f, s * 0.46f, s * 0.095f, c, 5, 180, 180);
            D.Line(g, c, s * 0.095f, s * 0.12f, s * 0.76f, s * 0.88f, s * 0.76f, true);
        }

        static void Half(Graphics g, float s, Color c)
        {
            using (var p = new Pen(c, s * 0.1f)) g.DrawEllipse(p, s * 0.13f, s * 0.13f, s * 0.74f, s * 0.74f);
            Shape(g, c, p => p.AddPie(s * 0.13f, s * 0.13f, s * 0.74f, s * 0.74f, -90, 180));
        }

        static void Crescent(Graphics g, float s, Color c)
        {
            Shape(g, c, p =>
            {
                p.AddArc(s * 0.06f, s * 0.14f, s * 0.8f, s * 0.8f, 13, 250);
                p.AddArc(s * 0.33f, s * 0.03f, s * 0.66f, s * 0.66f, 221.1f, -166.2f);
                p.CloseFigure();
            });
        }

        static void Bulb(Graphics g, float s, Color c)
        {
            Shape(g, c, p =>
            {
                p.AddArc(s * 0.2f, s * 0.06f, s * 0.6f, s * 0.6f, 140, 260);
                p.AddLine(s * 0.65f, s * 0.7f, s * 0.35f, s * 0.7f);
                p.CloseFigure();
            });
            D.Line(g, c, s * 0.09f, s * 0.38f, s * 0.81f, s * 0.62f, s * 0.81f, true);
            D.Line(g, c, s * 0.09f, s * 0.45f, s * 0.94f, s * 0.55f, s * 0.94f, true);
        }

        static void ScreenSun(Graphics g, float s, Color c)
        {
            D.Stroke(g, new RectangleF(s * 0.07f, s * 0.12f, s * 0.86f, s * 0.6f), s * 0.09f, c, s * 0.09f);
            D.Disc(g, s * 0.5f, s * 0.42f, s * 0.13f, c);
            D.Line(g, c, s * 0.09f, s * 0.3f, s * 0.9f, s * 0.7f, s * 0.9f, true);
        }

        static void Slider(Graphics g, float s, Color c)
        {
            D.Line(g, c, s * 0.16f, s * 0.1f, s * 0.5f, s * 0.5f, s * 0.5f, true);
            D.Line(g, D.A(c, 0.45f), s * 0.16f, s * 0.7f, s * 0.5f, s * 0.9f, s * 0.5f, true);
            D.Disc(g, s * 0.56f, s * 0.5f, s * 0.24f, c);
        }

        static void Dial(Graphics g, float s, Color c)
        {
            using (var p = new Pen(c, s * 0.11f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(p, s * 0.12f, s * 0.14f, s * 0.76f, s * 0.76f, 135, 270);
            D.Line(g, c, s * 0.11f, s * 0.5f, s * 0.52f, s * 0.66f, s * 0.34f, true);
        }

        static void Spark(Graphics g, float s, Color c) => Shape(g, c, p =>
        {
            float m = s / 2, r = s * 0.47f, k = s * 0.09f;
            p.AddBezier(m, m - r, m + k, m - k, m + k, m - k, m + r, m);
            p.AddBezier(m + r, m, m + k, m + k, m + k, m + k, m, m + r);
            p.AddBezier(m, m + r, m - k, m + k, m - k, m + k, m - r, m);
            p.AddBezier(m - r, m, m - k, m - k, m - k, m - k, m, m - r);
        });

        static void Flame(Graphics g, float s, Color c) => Shape(g, c, p =>
        {
            p.FillMode = FillMode.Alternate;
            p.AddBezier(s * 0.52f, s * 0.04f, s * 0.6f, s * 0.3f, s * 0.86f, s * 0.42f, s * 0.82f, s * 0.68f);
            p.AddBezier(s * 0.82f, s * 0.68f, s * 0.78f, s * 1.04f, s * 0.22f, s * 1.04f, s * 0.18f, s * 0.66f);
            p.AddBezier(s * 0.18f, s * 0.66f, s * 0.17f, s * 0.44f, s * 0.44f, s * 0.36f, s * 0.52f, s * 0.04f);
            p.CloseFigure();
            p.AddBezier(s * 0.5f, s * 0.5f, s * 0.7f, s * 0.7f, s * 0.64f, s * 0.86f, s * 0.5f, s * 0.86f);
            p.AddBezier(s * 0.5f, s * 0.86f, s * 0.36f, s * 0.86f, s * 0.3f, s * 0.7f, s * 0.5f, s * 0.5f);
        });

        static void Glow(Graphics g, float s, Color c)
        {
            D.Disc(g, s / 2, s / 2, s * 0.17f, c);
            using (var p = new Pen(D.A(c, 0.75f), s * 0.085f)) g.DrawEllipse(p, s * 0.21f, s * 0.21f, s * 0.58f, s * 0.58f);
            using (var p = new Pen(D.A(c, 0.38f), s * 0.07f)) g.DrawEllipse(p, s * 0.05f, s * 0.05f, s * 0.9f, s * 0.9f);
        }

        static void Hills(Graphics g, float s, Color c)
        {
            D.Disc(g, s * 0.5f, s * 0.36f, s * 0.25f, c);
            for (int i = 0; i < 2; i++)
            {
                float y = s * (0.72f + i * 0.17f), rise = s * 0.07f;
                using (var p = new Pen(c, s * 0.085f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawBezier(p, s * 0.08f, y, s * 0.34f, y - rise * 2, s * 0.62f, y + rise * 2, s * 0.92f, y);
            }
        }

        static void DayNight(Graphics g, float s, Color c)
        {
            Shape(g, c, p => p.AddPie(s * 0.27f, s * 0.27f, s * 0.46f, s * 0.46f, 90, 180));
            using (var p = new Pen(c, s * 0.08f)) g.DrawArc(p, s * 0.29f, s * 0.29f, s * 0.42f, s * 0.42f, -90, 180);
            Rays(g, s / 2, s / 2, s * 0.37f, s * 0.45f, s * 0.09f, c, 5, 90, 180);
        }

        static void Beam(Graphics g, float s, Color c)
        {
            D.Disc(g, s * 0.24f, s * 0.24f, s * 0.17f, c);
            Rays(g, s * 0.24f, s * 0.24f, s * 0.34f, s * 0.72f, s * 0.11f, c, 3, 2, 86);
        }

        static void Lamp(Graphics g, float s, Color c)
        {
            Shape(g, c, p => p.AddPolygon(new[] { new PointF(s * 0.34f, s * 0.08f), new PointF(s * 0.66f, s * 0.08f), new PointF(s * 0.88f, s * 0.48f), new PointF(s * 0.12f, s * 0.48f) }));
            D.Line(g, c, s * 0.09f, s * 0.5f, s * 0.48f, s * 0.5f, s * 0.86f);
            D.Line(g, c, s * 0.1f, s * 0.3f, s * 0.89f, s * 0.7f, s * 0.89f, true);
        }

        static void Dimmer(Graphics g, float s, Color c) =>
            DimmerShape(g, s, t => D.A(c, 0.42f + 0.58f * t), (x, y, r) => D.Disc(g, x, y, r, c));

        public static void DimmerTile(Graphics g, RectangleF r, Tint t)
        {
            D.Card(g, r, r.Width * 0.23f, q =>
            {
                D.Grad(q, r, 90, Array.ConvertAll(t.Back, D.C));
                int wide = (int)Math.Round(r.Width), size = (int)Math.Round(wide * (wide <= 32 ? 0.78f : 0.7f));
                if ((wide - size) % 2 != 0) size--;
                float at = (wide - size) / 2f;
                if (t.Glow > 0 && wide > 32) D.Halo(q, r.X + r.Width / 2, r.Y + r.Height / 2, r.Width * 0.46f, D.A(D.C(t.SunLow), t.Glow));
                q.TranslateTransform(r.X + at, r.Y + at);
                DimmerShape(q, size, k => D.Ramp(k, t.Dim, t.Mid, t.Bright), (x, y, d) =>
                {
                    using (var b = new LinearGradientBrush(new RectangleF(x - d, y - d - 0.5f, d * 2, d * 2 + 1), D.C(t.SunTop), D.C(t.SunLow), 90f))
                        q.FillEllipse(b, x - d, y - d, d * 2, d * 2);
                });
            });
        }

        // Up to 40 px every edge sits on a whole pixel, otherwise the thin rays turn grey.
        static void DimmerShape(Graphics g, float s, Func<float, Color> ray, Action<float, float, float> sun)
        {
            bool snap = s <= 40;
            float Fit(float v) => snap ? (float)Math.Round(v) : v;
            float w = Math.Max(snap ? 2 : 0, Fit(s * (snap ? 0.11f : 0.095f))), across = Fit(s * 0.38f), m = s / 2;
            if (snap)
            {
                s = Fit(s);
                m = (s - (s + w) % 2) / 2;
                if ((across + w) % 2 != 0) across += across < s * 0.38f ? 1 : -1;
            }
            float inner = across / 2 + Math.Max(snap ? 1 : 0, Fit(s * 0.11f)), full = snap ? m : s * 0.49f;
            sun(m, m, across / 2);
            for (int i = 0; i < 8; i++)
            {
                double a = (i * 45 - 90) * Math.PI / 180;
                float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                float from = inner + w / 2, to = Math.Max(from + 0.01f, full - Fit((1 - i / 7f) * s * 0.13f) - w / 2);
                D.Line(g, ray(i / 7f), w, m + Fit(cos * from), m + Fit(sin * from), m + Fit(cos * to) + cos * 0.01f, m + Fit(sin * to) + sin * 0.01f, true);
            }
        }
    }

    sealed class Tint
    {
        public string Name;
        public int[] Back;
        public int Dim, Mid, Bright, SunTop, SunLow;
        public float Glow;
    }
}
