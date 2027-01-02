using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LetThereBeLight
{
    struct Hotkey
    {
        public const int Alt = 1, Ctrl = 2, Shift = 4, Win = 8;
        public readonly int Mods;
        public readonly Keys Key;

        public Hotkey(int mods, Keys key) { Mods = mods; Key = key; }

        public bool Good => Mods < 16 && (Mods & (Alt | Ctrl | Win)) != 0 && (int)Key > 7 && (int)Key < 229 && !IsModifier(Key);

        public string Save() => Mods + "," + (int)Key;

        public static Hotkey Load(string text, Hotkey fallback)
        {
            var parts = text.Split(',');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int mods) || !int.TryParse(parts[1], out int key)) return fallback;
            var read = new Hotkey(mods, (Keys)key);
            return mods > 0 && read.Good ? read : fallback;
        }

        public static Hotkey Pressed(Keys data)
        {
            int mods = ((data & Keys.Alt) != 0 ? Alt : 0) | ((data & Keys.Control) != 0 ? Ctrl : 0) | ((data & Keys.Shift) != 0 ? Shift : 0);
            if (GetKeyState((int)Keys.LWin) < 0 || GetKeyState((int)Keys.RWin) < 0) mods |= Win;
            return new Hotkey(mods, data & Keys.KeyCode);
        }

        public static bool IsModifier(Keys k) =>
            k == Keys.ShiftKey || k == Keys.ControlKey || k == Keys.Menu || k == Keys.LWin || k == Keys.RWin || (k >= Keys.LShiftKey && k <= Keys.RMenu);

        public override string ToString() =>
            ((Mods & Ctrl) != 0 ? "Ctrl + " : "") + ((Mods & Alt) != 0 ? "Alt + " : "") + ((Mods & Shift) != 0 ? "Shift + " : "") + ((Mods & Win) != 0 ? "Win + " : "") + Name(Key);

        static string Name(Keys k)
        {
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)k - 48).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Num " + (k - Keys.NumPad0);
            switch (k)
            {
                case Keys.PageUp: return "Page Up";
                case Keys.PageDown: return "Page Down";
                case Keys.Back: return "Backspace";
                case Keys.Enter: return "Enter";
                case Keys.CapsLock: return "Caps Lock";
                case Keys.Add: return "Num +";
                case Keys.Subtract: return "Num -";
                case Keys.Multiply: return "Num *";
                case Keys.Divide: return "Num /";
                case Keys.Decimal: return "Num .";
            }
            uint typed = MapVirtualKey((uint)k, 2) & 0x7FFF;
            return typed > 32 ? char.ToUpperInvariant((char)typed).ToString() : k.ToString();
        }

        [DllImport("user32.dll")] static extern short GetKeyState(int key);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
    }

    sealed class Hotkeys : NativeWindow, IDisposable
    {
        public const int Step = 5, Panel = 2;
        public static readonly string[] Names = { "Brighter", "Dimmer", "Sliders" };
        public static readonly Hotkey[] Suggested = { new Hotkey(Hotkey.Ctrl | Hotkey.Alt, Keys.PageUp), new Hotkey(Hotkey.Ctrl | Hotkey.Alt, Keys.PageDown), default(Hotkey) };
        readonly Hotkey[] held = new Hotkey[3];
        readonly string[] trouble = { "", "", "" };
        readonly int[] last = new int[3];
        bool paused;

        public event Action<int> Pressed;
        public event Action Toggled, Changed;

        public Hotkeys()
        {
            const int messagesOnly = -3;
            CreateHandle(new CreateParams { Parent = (IntPtr)messagesOnly });
        }

        public string Trouble(int which) => trouble[which];

        public void Apply()
        {
            for (int i = 0; i < held.Length; i++)
                if (held[i].Good && (paused || !Settings.Shortcuts || !held[i].Equals(Settings.Shortcut(i)))) Release(i);
            for (int i = 0; i < held.Length && !paused; i++)
            {
                if (held[i].Good) continue;
                trouble[i] = Settings.Shortcuts && Settings.Shortcut(i).Good ? Take(i, Settings.Shortcut(i)) : "";
            }
            Changed?.Invoke();
        }

        // The field needs to see the keys, and Windows sends registered keys here instead.
        public void Pause(bool on)
        {
            if (paused == on) return;
            paused = on;
            Apply();
        }

        public bool Offer(int which, Hotkey keys)
        {
            trouble[which] = !keys.Good ? "Add Ctrl, Alt or Win" : Take(which, keys);
            Release(which);
            if (trouble[which].Length > 0) { Changed?.Invoke(); return false; }
            Settings.SetShortcut(which, keys);
            return true;
        }

        public void Clear(int which)
        {
            trouble[which] = "";
            Release(which);
            Settings.SetShortcut(which, default(Hotkey));
        }

        string Take(int which, Hotkey keys)
        {
            const int noRepeat = 0x4000;
            for (int i = 0; i < held.Length; i++)
                if (i != which && keys.Equals(Settings.Shortcut(i))) return "Already used for " + Names[i].ToLowerInvariant();
            if (RegisterHotKey(Handle, which + 1, (uint)(which == Panel ? keys.Mods | noRepeat : keys.Mods), (uint)keys.Key)) { held[which] = keys; return ""; }
            return (Marshal.GetLastWin32Error() == 1409 ? "Another app uses " : "Windows does not allow ") + keys;
        }

        void Release(int which)
        {
            if (held[which].Good) UnregisterHotKey(Handle, which + 1);
            held[which] = default(Hotkey);
        }

        protected override void WndProc(ref Message m)
        {
            const int hotkey = 0x312;
            if (m.Msg != hotkey) { base.WndProc(ref m); return; }
            int which = (int)m.WParam - 1;
            if (which < 0 || which >= held.Length) return;
            int now = Environment.TickCount;
            if (now - last[which] >= 0 && now - last[which] < 50) return;
            last[which] = now;
            if (which == Panel) Toggled?.Invoke(); else Pressed?.Invoke(which == 0 ? 1 : -1);
        }

        public void Dispose()
        {
            for (int i = 0; i < held.Length; i++) Release(i);
            DestroyHandle();
        }

        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr window, int id, uint mods, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);
    }
}
