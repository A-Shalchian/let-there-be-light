using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace LetThereBeLight
{
    enum Kind { All, Laptop, Monitor }

    sealed class Item
    {
        public string Id;
        public string Name;
        public Kind Kind;
        public int Value;
        public float Shown;
        public string Typed;
        public float Level => Math.Max(0, Math.Min(1, Shown / 100f));
        public string Percent => (int)Math.Round(Shown) + "%";
        public string Number => ((int)Math.Round(Shown)).ToString();
    }

    sealed class Notice
    {
        public string Title, Text;
        public bool Busy;
    }

    enum Axis { Across, Up }

    abstract class Design
    {
        public const float Pad = 16, Foot = 42, Note = 54;
        public string Name;
        public bool Light, Flat;
        public virtual Color Paper => Light ? Color.White : D.C(0x1B1B1F);
        public Color Ink = Color.White;
        public Color Dim = Color.FromArgb(150, 255, 255, 255);
        public Color Edge = Color.FromArgb(40, 255, 255, 255);
        public string Face = "Segoe UI";
        public float Radius = 14, RingRadius = 12;
        public bool Columns;
        public float Step = 62;
        public float Wide = 340;
        public float Tall = 190;
        public Axis Axis = Axis.Across;

        public SizeF Measure(int n)
        {
            n = Math.Max(1, n);
            return Columns
                ? new SizeF(Math.Max(300, n * Step + Pad * 2), Tall + Pad + Foot)
                : new SizeF(Wide, n * Step + Pad + Foot);
        }

        public RectangleF Cell(int i, int n)
        {
            var s = Measure(n);
            if (!Columns) return new RectangleF(Pad, Pad + i * Step, s.Width - Pad * 2, Step);
            float w = (s.Width - Pad * 2) / n;
            return new RectangleF(Pad + i * w, Pad, w, Tall);
        }

        public virtual RectangleF Track(RectangleF c) => c;
        public abstract RectangleF Digits(RectangleF c);
        public virtual RectangleF Ring(RectangleF c) => RectangleF.Inflate(c, 6, -3);

        public int ValueAt(RectangleF cell, PointF p)
        {
            var t = Track(cell);
            float v = Axis == Axis.Across ? (p.X - t.X) / t.Width : 1 - (p.Y - t.Y) / t.Height;
            return (int)Math.Round(Math.Max(0, Math.Min(1, v)) * 100);
        }

        public abstract void Dress(bool light);
        public abstract void Back(Graphics g, RectangleF r);
        public abstract void Paint(Graphics g, RectangleF c, Item it);
    }

    static class D
    {
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        public static Font F(string face, float px, FontStyle style = FontStyle.Regular)
        {
            string key = face + px + style;
            if (!fonts.TryGetValue(key, out Font f)) fonts[key] = f = new Font(face, px, style, GraphicsUnit.Pixel);
            return f;
        }

        public static Color C(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
        public static Color A(Color c, float alpha) => Color.FromArgb((int)(Math.Max(0, Math.Min(1, alpha)) * 255), c);

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static Color Ramp(float t, params int[] stops)
        {
            float x = Math.Max(0, Math.Min(1, t)) * (stops.Length - 1);
            int i = Math.Min((int)x, stops.Length - 2);
            return Mix(C(stops[i]), C(stops[i + 1]), x - i);
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.1f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, RectangleF r, float radius, Brush b)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var p = Round(r, radius)) g.FillPath(b, p);
        }

        public static void Fill(Graphics g, RectangleF r, float radius, Color c)
        {
            using (var b = new SolidBrush(c)) Fill(g, r, radius, b);
        }

        public static void Stroke(Graphics g, RectangleF r, float radius, Color c, float w = 1)
        {
            using (var p = Round(r, radius)) using (var pen = new Pen(c, w)) g.DrawPath(pen, p);
        }

        public static void Disc(Graphics g, float x, float y, float r, Color c)
        {
            using (var b = new SolidBrush(c)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
        }

        public static void Line(Graphics g, Color c, float w, float x1, float y1, float x2, float y2, bool round = false)
        {
            using (var p = new Pen(c, w))
            {
                if (round) p.StartCap = p.EndCap = LineCap.Round;
                g.DrawLine(p, x1, y1, x2, y2);
            }
        }

        public static void Grad(Graphics g, RectangleF r, float angle, params Color[] stops)
        {
            var big = RectangleF.Inflate(r, 1, 1);
            using (var b = new LinearGradientBrush(big, stops[0], stops[stops.Length - 1], angle))
            {
                b.InterpolationColors = Even(stops);
                g.FillRectangle(b, r);
            }
        }

        static ColorBlend Even(Color[] stops)
        {
            var blend = new ColorBlend(stops.Length) { Colors = stops };
            var pos = new float[stops.Length];
            for (int i = 0; i < pos.Length; i++) pos[i] = i / (float)(pos.Length - 1);
            blend.Positions = pos;
            return blend;
        }

        public static void Halo(Graphics g, float x, float y, float r, Color c)
        {
            if (r < 1 || c.A == 0) return;
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(x - r, y - r, r * 2, r * 2);
                using (var b = new PathGradientBrush(p) { CenterPoint = new PointF(x, y) })
                {
                    b.InterpolationColors = new ColorBlend(4)
                    {
                        Colors = new[] { Color.FromArgb(0, c), Color.FromArgb(c.A / 6, c), Color.FromArgb(c.A / 2, c), c },
                        Positions = new[] { 0f, 0.4f, 0.75f, 1f }
                    };
                    g.FillPath(b, p);
                }
            }
        }

        public static void Card(Graphics g, RectangleF r, float radius, Action<Graphics> paint)
        {
            float s = g.Transform.Elements[0];
            int w = Math.Max(1, (int)Math.Ceiling(r.Width * s)), h = Math.Max(1, (int)Math.Ceiling(r.Height * s));
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                using (var inner = Graphics.FromImage(bmp))
                {
                    Quality(inner);
                    inner.ScaleTransform(s, s);
                    inner.TranslateTransform(-r.X, -r.Y);
                    paint(inner);
                }
                using (var b = new TextureBrush(bmp, WrapMode.Clamp))
                {
                    b.TranslateTransform(r.X, r.Y);
                    b.ScaleTransform(1 / s, 1 / s);
                    Fill(g, r, radius, b);
                }
            }
        }

        public static void Clip(Graphics g, RectangleF r, Action paint)
        {
            var keep = g.Save();
            g.SetClip(r, CombineMode.Intersect);
            paint();
            g.Restore(keep);
        }

        public static void Quality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
        }

        public static void T(Graphics g, string s, Font f, Color c, RectangleF r, int h = -1, int v = 0)
        {
            using (var b = new SolidBrush(c))
            using (var fmt = new StringFormat(StringFormat.GenericTypographic))
            {
                fmt.Alignment = h < 0 ? StringAlignment.Near : h == 0 ? StringAlignment.Center : StringAlignment.Far;
                fmt.LineAlignment = v < 0 ? StringAlignment.Near : v == 0 ? StringAlignment.Center : StringAlignment.Far;
                fmt.Trimming = StringTrimming.EllipsisCharacter;
                fmt.FormatFlags |= StringFormatFlags.NoWrap;
                g.DrawString(s, f, b, r, fmt);
            }
        }

        public static void Sun(Graphics g, float x, float y, float r, Color c, float reach = 1, float weight = 0)
        {
            Disc(g, x, y, r * 0.48f, c);
            float w = weight > 0 ? weight : Math.Max(1.2f, r * 0.17f);
            float len = 0.18f + 0.22f * reach;
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                Line(g, c, w, x + cos * r * 0.72f, y + sin * r * 0.72f, x + cos * r * (0.72f + len), y + sin * r * (0.72f + len), true);
            }
        }

        public static void Glyph(Graphics g, Kind k, float x, float y, float s, Color c)
        {
            float w = Math.Max(1.2f, s * 0.09f);
            if (k == Kind.All)
            {
                Sun(g, x, y, s * 0.52f, c);
            }
            else if (k == Kind.Laptop)
            {
                Stroke(g, new RectangleF(x - s * 0.34f, y - s * 0.34f, s * 0.68f, s * 0.46f), s * 0.07f, c, w);
                Line(g, c, w * 1.2f, x - s * 0.48f, y + s * 0.29f, x + s * 0.48f, y + s * 0.29f, true);
            }
            else
            {
                Stroke(g, new RectangleF(x - s * 0.44f, y - s * 0.4f, s * 0.88f, s * 0.56f), s * 0.08f, c, w);
                Line(g, c, w, x, y + s * 0.16f, x, y + s * 0.38f);
                Line(g, c, w, x - s * 0.2f, y + s * 0.38f, x + s * 0.2f, y + s * 0.38f, true);
            }
        }
    }

    static class Painter
    {
        public const float Margin = 26;
        public const int AutoSwitch = 100, Menu = 101, Retry = 102, Why = 103;
        static Bitmap shadow;
        static string shadowKey;

        public static RectangleF Strip(Design d, int n)
        {
            var s = d.Measure(n);
            return new RectangleF(Design.Pad, s.Height - Design.Foot, s.Width - Design.Pad * 2, Design.Note - 6);
        }

        public static RectangleF Button(Design d, int n, int which, bool note = false)
        {
            var s = d.Measure(n);
            if (which >= Retry)
            {
                if (!note) return RectangleF.Empty;
                var strip = Strip(d, n);
                const float room = 78;
                return which == Why ? new RectangleF(strip.X, strip.Y, strip.Width - room, strip.Height) : new RectangleF(strip.Right - room + 6, strip.Y + 9, room - 16, 30);
            }
            float y = s.Height - Design.Foot + 6 + (note ? Design.Note : 0);
            if (which == AutoSwitch) return new RectangleF(Design.Pad - 8, y, 82, 28);
            return new RectangleF(s.Width - Design.Pad - 22, y, 28, 28);
        }

        public static Size SizeOf(Design d, int n, float scale, bool note = false)
        {
            var size = d.Measure(n);
            if (note) size.Height += Design.Note;
            int m = (int)(Margin * scale) * 2;
            return new Size((int)Math.Ceiling(size.Width * scale) + m, (int)Math.Ceiling(size.Height * scale) + m);
        }

        public static Bitmap Render(Design d, IList<Item> items, float scale, int hot, bool auto, string empty, Notice note = null, int focus = -1)
        {
            var size = SizeOf(d, items.Count, scale, note != null);
            var result = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            Render(result, d, items, scale, hot, auto, empty, note, focus);
            return result;
        }

        public static void Render(Bitmap result, Design d, IList<Item> items, float scale, int hot, bool auto, string empty, Notice note = null, int focus = -1)
        {
            int n = Math.Max(1, items.Count);
            var size = d.Measure(n);
            float bottom = size.Height - Design.Foot;
            if (note != null) size.Height += Design.Note;
            int m = (int)(Margin * scale), w = result.Width - m * 2, h = result.Height - m * 2;
            using (var content = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(content))
                {
                    D.Quality(g);
                    g.ScaleTransform(scale, scale);
                    d.Back(g, new RectangleF(0, 0, size.Width + 1, size.Height + 1));
                    if (items.Count == 0) D.T(g, empty, D.F(d.Face, 13), d.Dim, new RectangleF(Design.Pad, Design.Pad, size.Width - Design.Pad * 2, bottom - Design.Pad), 0);
                    for (int i = 0; i < items.Count; i++) d.Paint(g, d.Cell(i, n), items[i]);
                    if (note != null) Warn(g, d, n, hot, note);
                    Footer(g, d, n, hot, auto, note != null);
                    if (focus >= 0) Focus(g, d, n, focus, note != null);
                    for (int i = 0; i < items.Count; i++) if (items[i].Typed != null) Typing(g, d, d.Digits(d.Cell(i, n)), items[i]);
                }
                using (var g = Graphics.FromImage(result))
                {
                    var box = new RectangleF(m, m, w, h);
                    int corner = Math.Min(h / 2, (int)Math.Ceiling(d.Radius * scale) + 1);
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.DrawImage(Shadow(w, h, m, d.Radius * scale), new Rectangle(Point.Empty, result.Size), 0, 0, result.Width, result.Height, GraphicsUnit.Pixel);
                    g.DrawImage(content, new Rectangle(m, m + corner, w, h - corner * 2), 0, corner, w, h - corner * 2, GraphicsUnit.Pixel);
                    g.CompositingMode = CompositingMode.SourceOver;
                    D.Quality(g);
                    using (var b = new TextureBrush(content, WrapMode.Clamp))
                    {
                        b.TranslateTransform(m, m);
                        D.Clip(g, new RectangleF(m, m, w, corner), () => D.Fill(g, box, d.Radius * scale, b));
                        D.Clip(g, new RectangleF(m, m + h - corner, w, corner), () => D.Fill(g, box, d.Radius * scale, b));
                    }
                    D.Stroke(g, RectangleF.Inflate(box, -0.5f, -0.5f), d.Radius * scale, d.Edge, 1);
                }
            }
        }

        static void Typing(Graphics g, Design d, RectangleF r, Item it)
        {
            float round = Math.Min(6, d.Radius), y = r.Y + r.Height / 2;
            D.Fill(g, r, round, d.Paper);
            D.Stroke(g, r, round, d.Ink, 1.6f);
            var font = D.F("Segoe UI Semibold", 14);
            bool fresh = it.Typed.Length == 0;
            string text = fresh ? it.Value.ToString() : it.Typed;
            float wide = g.MeasureString(text, font, 200, StringFormat.GenericTypographic).Width, x = r.X + r.Width / 2;
            if (fresh) D.Fill(g, new RectangleF(x - wide / 2 - 2, y - 9, wide + 4, 18), Math.Min(2, d.Radius), d.Flat ? SystemColors.Highlight : D.A(d.Ink, 0.3f));
            D.T(g, text, font, d.Flat && fresh ? SystemColors.HighlightText : d.Ink, r, 0);
            if (!fresh) D.Line(g, d.Ink, 1.2f, x + wide / 2 + 2, y - 8, x + wide / 2 + 2, y + 8);
        }

        static void Focus(Graphics g, Design d, int n, int at, bool note)
        {
            var r = at < AutoSwitch ? d.Ring(d.Cell(at, n)) : at == Retry ? RectangleF.Inflate(Button(d, n, at, note), 3, 3) : Button(d, n, at, note);
            D.Stroke(g, r, at < AutoSwitch ? d.RingRadius : Math.Min(12, d.Radius), d.Ink, 2);
        }

        static void Warn(Graphics g, Design d, int n, int hot, Notice note)
        {
            var strip = Strip(d, n);
            var retry = Button(d, n, Retry, true);
            float round = Math.Min(10, d.Radius);
            if (d.Flat) D.Stroke(g, strip, round, d.Ink, hot == Why ? 2.4f : 1.2f);
            else D.Fill(g, strip, round, D.A(d.Ink, hot == Why ? 0.16f : 0.09f));
            float room = retry.X - strip.X - 20;
            D.T(g, note.Title, D.F(d.Face, 13), d.Ink, new RectangleF(strip.X + 12, strip.Y + 6, room, 18));
            D.T(g, note.Text, D.F(d.Face, 12), hot == Why ? d.Ink : d.Dim, new RectangleF(strip.X + 12, strip.Y + 24, room, 18));
            var ink = !note.Busy ? d.Ink : d.Flat ? SystemColors.GrayText : D.A(d.Ink, 0.4f);
            if (d.Flat) D.Stroke(g, retry, Math.Min(8, d.Radius), ink, hot == Retry && !note.Busy ? 2.4f : 1.2f);
            else
            {
                if (hot == Retry && !note.Busy) D.Fill(g, retry, Math.Min(8, d.Radius), D.A(d.Ink, 0.16f));
                D.Stroke(g, retry, Math.Min(8, d.Radius), D.A(ink, 0.45f), 1.2f);
            }
            D.T(g, "Retry", D.F(d.Face, 12), ink, retry, 0);
        }

        static void Footer(Graphics g, Design d, int n, int hot, bool auto, bool note)
        {
            for (int b = AutoSwitch; b <= Menu; b++)
                if (hot != b) continue;
                else if (d.Flat) D.Stroke(g, Button(d, n, b, note), Math.Min(6, d.Radius), d.Ink, 1.2f);
                else D.Fill(g, Button(d, n, b, note), Math.Min(6, d.Radius), D.A(d.Ink, 0.13f));
            var m = Button(d, n, Menu, note);
            for (int i = -1; i <= 1; i++) D.Disc(g, m.X + 14 + i * 5, m.Y + 14, 1.5f, hot == Menu ? d.Ink : d.Dim);
            var r = Button(d, n, AutoSwitch, note);
            var pill = new RectangleF(r.X + 8, r.Y + 7, 26, 14);
            var c = auto || hot == AutoSwitch ? d.Ink : d.Dim;
            if (auto) D.Fill(g, pill, 7, d.Flat ? SystemColors.Highlight : D.A(d.Ink, 0.3f));
            D.Stroke(g, pill, 7, c, 1.3f);
            D.Disc(g, auto ? pill.Right - 7 : pill.X + 7, pill.Y + 7, 3.6f, auto && d.Flat ? SystemColors.HighlightText : c);
            D.T(g, "Auto", D.F(d.Face, 12), c, new RectangleF(pill.Right + 7, r.Y, 40, 28));
        }

        static Bitmap Shadow(int w, int h, int m, float radius)
        {
            string key = w + "." + h + "." + m + "." + radius;
            if (key == shadowKey) return shadow;
            shadow?.Dispose();
            shadowKey = key;
            shadow = new Bitmap(w + m * 2, h + m * 2, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(shadow))
            {
                D.Quality(g);
                const int layers = 14;
                for (int i = 0; i < layers; i++)
                {
                    float grow = m * 0.8f * (1 - i / (float)layers);
                    var r = new RectangleF(m - grow, m - grow + m * 0.16f, w + grow * 2, h + grow * 2);
                    D.Fill(g, r, radius + grow, Color.FromArgb(3 + i / 2, 0, 0, 0));
                }
            }
            return shadow;
        }

        public static void Forget()
        {
            shadow?.Dispose();
            shadow = null;
            shadowKey = null;
        }
    }
}
