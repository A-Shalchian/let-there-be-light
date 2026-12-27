using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace LetThereBeLight
{
    static class Dev
    {
        static int Main(string[] args)
        {
            switch (args[0])
            {
                case "icon": Ico(args[1], Logos.All[Logos.Find(args[2])]); return 0;
                case "shots": Shots(args[1]); return 0;
                case "logos": LogoSheet(args[1], args[2]); return 0;
                case "tray": TraySheet(args[1]); return 0;
                case "colors": ColorSheet(args[1]); return 0;
                case "demo": Demo(int.Parse(args[1]), int.Parse(args[2])); return 0;
                case "selftest": return SelfTest();
                case "autotest": return AutoTest();
            }
            return 2;
        }

        static List<Item> Sample(float all, float laptop, float monitor) => new List<Item>
        {
            new Item { Name = "All", Kind = Kind.All, Shown = all },
            new Item { Name = "Monitor", Kind = Kind.Monitor, Shown = monitor },
            new Item { Name = "Laptop", Kind = Kind.Laptop, Shown = laptop }
        };

        static void Shots(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (bool light in new[] { false, true })
            {
                Designs.Dress(light);
                foreach (var d in Designs.All)
                    using (var bmp = Painter.Render(d, Sample(58, 82, 34), 2, -1, false, ""))
                        bmp.Save(Path.Combine(folder, d.Name.ToLowerInvariant() + (light ? "-light" : "-dark") + ".png"), ImageFormat.Png);
            }
        }

        static void LogoSheet(string path, string tray)
        {
            const int w = 440, h = 250, cols = 4;
            int rows = (Logos.All.Length + cols - 1) / cols;
            using (var real = new Bitmap(tray))
            using (var sheet = new Bitmap(w * cols, h * rows))
            using (var g = Graphics.FromImage(sheet))
            {
                D.Quality(g);
                g.Clear(D.C(0xE9EBF1));
                for (int i = 0; i < Logos.All.Length; i++)
                {
                    var logo = Logos.All[i];
                    float x = i % cols * w, y = i / cols * h;
                    D.Fill(g, new RectangleF(x + 8, y + 8, w - 16, h - 16), 14, Color.White);
                    D.T(g, (i + 1) + "  " + logo.Name, D.F("Segoe UI Semibold", 18), D.C(0x1A1D33), new RectangleF(x + 24, y + 18, 300, 26));
                    logo.Tile(g, new RectangleF(x + 24, y + 56, 104, 104));
                    using (var small = new Bitmap(20, 20))
                    {
                        using (var q = Graphics.FromImage(small)) { D.Quality(q); logo.Paint(q, 20, Color.White); }
                        using (var crop = new Bitmap(136, 96))
                        {
                            using (var q = Graphics.FromImage(crop))
                            {
                                q.DrawImage(real, new Rectangle(0, 0, 136, 96), 45, 32, 136, 96, GraphicsUnit.Pixel);
                                using (var b = new SolidBrush(real.GetPixel(87, 74))) q.FillRectangle(b, 8, 8, 28, 28);
                                q.DrawImageUnscaled(small, 12, 12);
                            }
                            g.InterpolationMode = InterpolationMode.NearestNeighbor;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            g.DrawImage(crop, new RectangleF(x + 150, y + 56, 136 * 1.95f, 96 * 1.6f), new RectangleF(0, 0, 136, 78.8f), GraphicsUnit.Pixel);
                            D.Quality(g);
                        }
                    }
                    using (var state = new Bitmap(20, 20))
                    {
                        using (var q = Graphics.FromImage(state)) { D.Quality(q); logo.Paint(q, 20, D.C(0x1B1B1B)); }
                        D.Fill(g, new RectangleF(x + 24, y + 176, 104, 36), 8, D.C(0xEEF0F5));
                        g.DrawImageUnscaled(state, (int)x + 36, (int)y + 184);
                        D.T(g, "light bar", D.F("Segoe UI", 12), D.C(0x5A6080), new RectangleF(x + 64, y + 176, 60, 36));
                    }
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        static void TraySheet(string path)
        {
            using (var sheet = new Bitmap(1300, 640))
            using (var g = Graphics.FromImage(sheet))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                var logo = Logos.All[Logos.Find("Dimmer")];
                for (int row = 0; row < 2; row++)
                {
                    g.FillRectangle(new SolidBrush(D.C(row == 0 ? 0x202024 : 0xEEEEF2)), 0, row * 320, 1300, 320);
                    int x = 20;
                    foreach (int s in new[] { 16, 20, 24, 32 })
                        using (var glyph = logo.Glyph(s, row == 0 ? Color.White : D.C(0x1B1B1B)))
                        {
                            int zoom = 256 / s;
                            g.DrawImage(glyph, x, row * 320 + 32, s * zoom, s * zoom);
                            g.DrawImage(glyph, x + s * zoom + 8, row * 320 + 32, s, s);
                            x += s * zoom + 60;
                        }
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        static void ColorSheet(string path)
        {
            const int cols = 5, cw = 340, ch = 330;
            using (var sheet = new Bitmap(cols * cw, Logos.Tints.Length / cols * ch))
            using (var g = Graphics.FromImage(sheet))
            {
                D.Quality(g);
                g.Clear(D.C(0xE9E9EF));
                for (int i = 0; i < Logos.Tints.Length; i++)
                {
                    float x = i % cols * cw, y = i / cols * ch;
                    var logo = new Logo("", null, Logos.Tints[i]);
                    D.T(g, (i + 1) + "  " + Logos.Tints[i].Name, D.F("Segoe UI Semibold", 20), D.C(0x1A1D33), new RectangleF(x + 24, y + 12, 300, 28));
                    using (var big = logo.Tile(192)) g.DrawImageUnscaled(big, (int)x + 24, (int)y + 48);
                    D.Fill(g, new RectangleF(x + 16, y + 252, cw - 32, 64), 12, D.C(0x202024));
                    int at = (int)x + 32;
                    foreach (int s in new[] { 48, 32, 24, 20, 16 })
                        using (var tile = logo.Tile(s)) { g.DrawImageUnscaled(tile, at, (int)y + 284 - s / 2); at += s + 18; }
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        static void Ico(string path, Logo logo)
        {
            int[] sizes = { 16, 20, 24, 32, 48, 64, 256 };
            var images = sizes.Select(s =>
            {
                using (var bmp = logo.Tile(s))
                using (var stream = new MemoryStream())
                {
                    bmp.Save(stream, ImageFormat.Png);
                    return stream.ToArray();
                }
            }).ToList();
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] % 256)); w.Write((byte)(sizes[i] % 256)); w.Write((short)0);
                    w.Write((short)1); w.Write((short)32); w.Write(images[i].Length); w.Write(offset);
                    offset += images[i].Length;
                }
                foreach (var image in images) w.Write(image);
            }
        }

        static float Ease(float t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);

        static void Demo(int first, int count)
        {
            const int w = 1280, h = 800, fps = 30;
            const float scale = 1.45f, left = 706, top = 118;
            var design = Designs.All[0];
            design.Dress(false);
            var track = design.Track(design.Cell(0, 3));
            Func<int, float, PointF> knob = (row, v) => new PointF(
                left + (Painter.Margin + track.X + track.Width * v / 100) * scale,
                top + (Painter.Margin + design.Cell(row, 3).Y + 46) * scale);
            var steps = new[]
            {
                new { At = 0.9f, For = 1.7f, Row = 1, From = 60f, To = 14f },
                new { At = 3.4f, For = 1.5f, Row = 2, From = 60f, To = 90f },
                new { At = 5.8f, For = 1.7f, Row = 0, From = 52f, To = 100f },
                new { At = 8.4f, For = 2.0f, Row = 0, From = 100f, To = 60f }
            };
            using (var output = Console.OpenStandardOutput())
            using (var frame = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            using (var g = Graphics.FromImage(frame))
            {
                D.Quality(g);
                var bytes = new byte[w * h * 4];
                for (int f = first; f < first + count; f++)
                {
                    float t = f / (float)fps, monitor = 60, laptop = 60, all = 60;
                    var hand = knob(1, 60);
                    bool down = false;
                    for (int i = 0; i < steps.Length; i++)
                    {
                        var s = steps[i];
                        float k = Ease((t - s.At) / s.For), v = s.From + (s.To - s.From) * k;
                        if (t < s.At) { hand = Between(hand, knob(s.Row, s.From), Ease((t - s.At + 0.7f) / 0.6f)); break; }
                        if (s.Row == 1) monitor = v; else if (s.Row == 2) laptop = v; else monitor = laptop = v;
                        all = s.Row == 0 ? v : (monitor + laptop) / 2;
                        hand = knob(s.Row, v);
                        down = t < s.At + s.For;
                    }
                    hand = Between(hand, knob(1, 60), Ease((t - 10.9f) / 0.8f));

                    D.Grad(g, new RectangleF(0, 0, w, h), 90, D.C(0x1A1D38), D.C(0x0E1022));
                    Device(g, new RectangleF(64, 84, 580, 338), monitor / 100, false);
                    Device(g, new RectangleF(160, 512, 388, 226), laptop / 100, true);
                    using (var panel = Painter.Render(design, Sample(all, laptop, monitor), scale, -1, false, "")) g.DrawImageUnscaled(panel, (int)left, (int)top);
                    Pointer(g, hand, down);

                    var data = frame.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                    Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                    frame.UnlockBits(data);
                    output.Write(bytes, 0, bytes.Length);
                }
            }
        }

        static PointF Between(PointF a, PointF b, float k) => new PointF(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k);

        static void Device(Graphics g, RectangleF r, float v, bool laptop)
        {
            D.Halo(g, r.X + r.Width / 2, r.Y + r.Height / 2, r.Width * 0.72f, D.A(D.Ramp(v, 0x6A5BD0, 0xFFB987, 0xBFE4FF), v * 0.3f));
            if (laptop) D.Fill(g, new RectangleF(r.X - 46, r.Bottom + 8, r.Width + 92, 15), 7, D.C(0x3B3F5E));
            else
            {
                D.Fill(g, new RectangleF(r.X + r.Width / 2 - 30, r.Bottom, 60, 44), 0, D.C(0x2A2E4A));
                D.Fill(g, new RectangleF(r.X + r.Width / 2 - 86, r.Bottom + 40, 172, 9), 4, D.C(0x3B3F5E));
            }
            D.Fill(g, RectangleF.Inflate(r, 11, 11), 15, D.C(0x05060D));
            D.Stroke(g, RectangleF.Inflate(r, 11, 11), 15, D.C(0x3B3F5E), 1.5f);
            D.Card(g, r, 5, q =>
            {
                Horizon.Scene(q, r, 0.9f, r.X + r.Width * 0.7f);
                using (var b = new SolidBrush(Color.FromArgb((int)((1 - v) * 205), 0, 0, 8))) q.FillRectangle(b, r);
            });
        }

        static void Pointer(Graphics g, PointF p, bool down)
        {
            if (down) D.Disc(g, p.X, p.Y, 24, Color.FromArgb(70, 255, 255, 255));
            var shape = new[] { new PointF(0, 0), new PointF(0, 25), new PointF(6, 19.5f), new PointF(10, 29), new PointF(14.5f, 27), new PointF(10.5f, 18), new PointF(18.5f, 17.5f) }.Select(a => new PointF(a.X + p.X, a.Y + p.Y)).ToArray();
            using (var b = new SolidBrush(Color.White)) g.FillPolygon(b, shape);
            using (var pen = new Pen(D.C(0x10122A), 1.8f) { LineJoin = LineJoin.Round }) g.DrawPolygon(pen, shape);
        }

        static int AutoTest()
        {
            int bad = 0;
            Action<string, double, double> check = (what, got, want) =>
            {
                bool ok = Math.Abs(got - want) < 0.011;
                if (!ok) bad++;
                Console.WriteLine((ok ? "PASS " : "FAIL ") + what + " got " + got.ToString("0.##") + " want " + want.ToString("0.##"));
            };
            const int day = 420, night = 1140;
            check("noon", Auto.Daylight(720, day, night), 1);
            check("3 am", Auto.Daylight(180, day, night), 0);
            check("half way up", Auto.Daylight(450, day, night), 0.5);
            check("half way down", Auto.Daylight(1170, day, night), 0.5);
            check("just before day", Auto.Daylight(419.9, day, night), 0);
            check("night shift noon", Auto.Daylight(720, 1200, 480), 0);
            check("night shift 11 pm", Auto.Daylight(1380, 1200, 480), 1);
            check("over midnight fade", Auto.Daylight(15, 600, 1425), 0.5);
            check("same times means always day", Auto.Daylight(1000, 420, 420), 1);
            foreach (float light in new[] { 0f, 0.3f, 0.5f, 0.8f, 1f })
            {
                int d = 80, n = 40;
                int want = Auto.Blend(d, n, light) + 5;
                Auto.Teach(ref d, ref n, want, light);
                check("learns at daylight " + light, Auto.Blend(d, n, light), want);
            }
            var queue = new WriteQueue();
            int first = 0, second = 0;
            for (int i = 0; i < 100; i++)
            {
                queue.Put("a", i);
                queue.Put("b", i);
                queue.Take(out string id, out int value);
                if (id == "a") first++; else second++;
            }
            check("both screens get writes during a drag", first, second);
            queue.Put("a", 77);
            queue.Take(out string x, out int newest);
            check("only the newest value is sent", x == "a" ? newest : 77, 77);
            return bad;
        }

        static int SelfTest()
        {
            bool good = true;
            using (var engine = new Engine())
            using (var done = new AutoResetEvent(false))
            {
                engine.Changed += () => done.Set();
                engine.Start();
                var watch = Stopwatch.StartNew();
                done.WaitOne(10000);
                Console.WriteLine("scan " + watch.ElapsedMilliseconds + "ms");
                foreach (var d in engine.Snapshot())
                {
                    if (!d.Ok) { Console.WriteLine(d.Name + " no control"); continue; }
                    int target = d.Value >= 90 ? d.Value - 10 : d.Value + 10;
                    for (int i = 1; i <= 10; i++) engine.Set(d.Id, d.Value + (target - d.Value) * i / 10);
                    int read = Reread(engine, done, d.Id);
                    engine.Set(d.Id, d.Value);
                    int back = Reread(engine, done, d.Id);
                    bool ok = read == target && back == d.Value;
                    good &= ok;
                    Console.WriteLine((ok ? "PASS " : "FAIL ") + d.Name + " was " + d.Value + " asked " + target + " read " + read + " restored " + back);
                }
            }
            return good ? 0 : 1;
        }

        static int Reread(Engine engine, AutoResetEvent done, string id)
        {
            Thread.Sleep(1200);
            done.Reset();
            engine.Refresh();
            done.WaitOne(10000);
            return engine.Snapshot().First(d => d.Id == id).Value;
        }
    }
}
