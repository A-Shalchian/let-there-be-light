using System;
using System.Runtime.InteropServices;

namespace LetThereBeLight
{
    // Modern Standby PCs often send no sleep or resume message, only that the screens went off and on. Older PCs send both.
    sealed class Wake : IDisposable
    {
        public const int Off = 0, On = 1, Dimmed = 2;
        readonly PowerNotice notice;
        int? screens;
        bool asleep, resumed, resumeDue;

        public event Action Slept, Woke;

        public Wake(Action<Action> ui) => notice = new PowerNotice(PowerNotice.Screens, state => ui(() => Show(state)));

        internal bool Heard => screens != null;

        internal void Show(int state)
        {
            screens = state;
            if (state == Off) Suspend();
            if (state != On || !asleep) return;
            resumeDue = !resumed;
            Rise();
        }

        public void Suspend()
        {
            resumeDue = false;
            if (asleep) return;
            asleep = true;
            resumed = false;
            Slept?.Invoke();
        }

        // Monitors do not answer while the screens are off, so the wake counts from the moment they go on.
        public void Resume()
        {
            if (screens == Off) resumed = true;
            else if (resumeDue) resumeDue = false;
            else Rise();
        }

        void Rise()
        {
            asleep = false;
            Woke?.Invoke();
        }

        public void Dispose() => notice.Dispose();
    }

    sealed class PowerNotice : IDisposable
    {
        public static readonly Guid Screens = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
        readonly Action<int> heard;
        readonly PowerProc proc;
        IntPtr notice;

        // Windows calls back on its own thread, and once right away with the current state.
        public PowerNotice(Guid what, Action<int> heard)
        {
            this.heard = heard;
            proc = OnPower;
            var to = new PowerCallback { Proc = proc };
            const int callback = 2;
            if (PowerSettingRegisterNotification(ref what, callback, ref to, out notice) != 0) notice = IntPtr.Zero;
        }

        public bool Works => notice != IntPtr.Zero;

        int OnPower(IntPtr context, int kind, IntPtr setting)
        {
            const int changed = 0x8013, header = 20;
            if (kind == changed && setting != IntPtr.Zero) heard(Marshal.ReadInt32(setting, header));
            return 0;
        }

        public void Dispose()
        {
            if (Works) PowerSettingUnregisterNotification(notice);
            notice = IntPtr.Zero;
        }

        delegate int PowerProc(IntPtr context, int kind, IntPtr setting);

        [StructLayout(LayoutKind.Sequential)]
        struct PowerCallback { public PowerProc Proc; public IntPtr Context; }

        [DllImport("powrprof.dll")] static extern int PowerSettingRegisterNotification(ref Guid setting, int flags, ref PowerCallback to, out IntPtr notice);
        [DllImport("powrprof.dll")] static extern int PowerSettingUnregisterNotification(IntPtr notice);
    }
}
