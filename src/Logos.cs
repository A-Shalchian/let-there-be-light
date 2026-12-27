using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LetThereBeLight
{
    sealed class Logo
    {
        public readonly string Name;
        public readonly Action<Graphics, float, Color> Paint;
        readonly int[] tile;

        public Logo(string name, Action<Graphics, float, Color> paint, params int[] tile)
        {
            Name = name;
            Paint = paint;
            this.tile = tile;
        }

        public void Tile(Graphics g, RectangleF r)
        {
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
            new Logo("Dimmer", Dimmer, dawn)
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

        static void Dimmer(Graphics g, float s, Color c)
        {
            D.Disc(g, s / 2, s / 2, s * 0.19f, c);
            for (int i = 0; i < 8; i++)
            {
                double a = (i * 45 - 90) * Math.PI / 180;
                float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a), to = s * (0.33f + i * 0.02f);
                D.Line(g, D.A(c, 0.35f + i * 0.093f), s * 0.095f, s / 2 + cos * s * 0.32f, s / 2 + sin * s * 0.32f, s / 2 + cos * to, s / 2 + sin * to, true);
            }
        }
    }
}
