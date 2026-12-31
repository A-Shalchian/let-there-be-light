using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LetThereBeLight
{
    sealed class LevelBar : NativeWindow, IDisposable
    {
        const int Wide = 248, High = 52, ExclusiveFullScreen = 3;
        readonly Timer timer = new Timer { Interval = 1200 };
        Canvas canvas;

        internal Func<bool> GameOpen = () => SHQueryUserNotificationState(out int state) == 0 && state == ExclusiveFullScreen;

        public LevelBar() => timer.Tick += (s, e) => Hide();

        public void Show(int? level, Point near)
        {
            if (GameOpen()) return;
            var screen = Screen.FromPoint(near);
            float scale = Flyout.ScaleOf(screen);
            var size = SizeAt(scale);
            if (canvas == null || canvas.Bitmap.Size != size)
            {
                canvas?.Dispose();
                canvas = new Canvas(size);
            }
            Paint(canvas.Bitmap, level, scale);
            const int layered = 0x80000, clickThrough = 0x20, toolWindow = 0x80, topmost = 8, noActivate = 0x8000000;
            if (Handle == IntPtr.Zero)
                CreateHandle(new CreateParams { Style = unchecked((int)0x80000000), ExStyle = layered | clickThrough | toolWindow | topmost | noActivate });
            var area = screen.WorkingArea;
            canvas.Show(Handle, new Point(area.X + (area.Width - size.Width) / 2, area.Bottom - size.Height - (int)(28 * scale)), 255);
            const uint keepSizeAndPlace = 3, dontActivate = 0x10, show = 0x40;
            SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, keepSizeAndPlace | dontActivate | show);
            timer.Stop();
            timer.Start();
        }

        public static Size SizeAt(float scale) => new Size((int)(Wide * scale), (int)(High * scale));

        public static void Paint(Bitmap to, int? level, float scale)
        {
            Skin.Wear();
            using (var g = Graphics.FromImage(to))
            {
                g.Clear(Color.Transparent);
                D.Quality(g);
                g.ScaleTransform(scale, scale);
                var box = new RectangleF(1, 1, Wide - 2, High - 2);
                D.Fill(g, box, 14, Skin.Back);
                D.Stroke(g, box, 14, Skin.Line, 1.2f);
                D.Glyph(g, Kind.All, 28, High / 2f, 22, Skin.Text);
                if (level == null)
                {
                    D.T(g, "No screen to change", D.F("Segoe UI", 14), Skin.Text, new RectangleF(50, 0, Wide - 60, High));
                    return;
                }
                var track = new RectangleF(52, High / 2f - 3, 136, 6);
                if (Skin.Contrast) D.Stroke(g, RectangleF.Inflate(track, 1, 1), 3, Skin.Line, 1.2f); else D.Fill(g, track, 3, Skin.Line);
                D.Fill(g, new RectangleF(track.X, track.Y, track.Width * level.Value / 100, 6), 3, Skin.Accent);
                D.T(g, level + "%", D.F("Segoe UI Semibold", 14), Skin.Text, new RectangleF(190, 0, 44, High), 1);
            }
        }

        void Hide()
        {
            timer.Stop();
            DestroyHandle();
            canvas?.Dispose();
            canvas = null;
        }

        public void Dispose()
        {
            Hide();
            timer.Dispose();
        }

        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    }
}
