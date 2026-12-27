using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace LetThereBeLight
{
    static class Running
    {
        public const string QuitEvent = @"Local\LetThereBeLight.Quit";

        static Process[] Others(string name)
        {
            var me = Process.GetCurrentProcess();
            return Process.GetProcessesByName(name).Where(p => p.SessionId == me.SessionId && p.Id != me.Id).ToArray();
        }

        public static bool Stop(string name = "LetThereBeLight", string quitEvent = QuitEvent)
        {
            if (Others(name).Length == 0) return true;
            try
            {
                if (EventWaitHandle.TryOpenExisting(quitEvent, out var quit))
                    using (quit)
                    {
                        quit.Set();
                        for (int i = 0; i < 30 && Others(name).Length > 0; i++) Thread.Sleep(100);
                    }
            }
            catch (UnauthorizedAccessException) { }
            foreach (var p in Others(name))
                try { p.Kill(); p.WaitForExit(3000); }
                catch (Win32Exception) { }
                catch (InvalidOperationException) { }
            return Others(name).Length == 0;
        }
    }

    static class Files
    {
        public static void Write(string path, Stream source)
        {
            for (int tries = 0; ; tries++)
                try
                {
                    source.Position = 0;
                    using (var target = File.Create(path)) source.CopyTo(target);
                    return;
                }
                catch (Exception e) when (tries < 20 && (e is IOException || e is UnauthorizedAccessException)) { Thread.Sleep(100); }
        }

        public static void Delete(string path)
        {
            try { if (Directory.Exists(path)) Directory.Delete(path); else File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static void DeleteLater(string exe)
        {
            string wait = "for /l %i in (1,1,15) do if exist \"" + exe + "\" (ping -n 2 127.0.0.1 >nul & del /q \"" + exe + "\")";
            Process.Start(new ProcessStartInfo("cmd.exe", "/c (" + wait + ") & rmdir \"" + Path.GetDirectoryName(exe) + "\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }
    }

    static class AppIcon
    {
        public static void Use(Form form)
        {
            var handles = new IntPtr[2];
            form.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            form.Shown += (s, e) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    int size = (int)Math.Round((i == 0 ? 16 : 32) * GetDpiForWindow(form.Handle) / 96f);
                    handles[i] = LoadImage(GetModuleHandle(null), (IntPtr)32512, 1, size, size, 0);
                    if (handles[i] != IntPtr.Zero) SendMessage(form.Handle, 0x80, (IntPtr)i, handles[i]);
                }
            };
            form.Disposed += (s, e) => { foreach (var h in handles) if (h != IntPtr.Zero) DestroyIcon(h); };
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadImage(IntPtr module, IntPtr name, int type, int w, int h, int flags);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    }

    static class Shortcut
    {
        public static bool Create(string path, string target, string folder)
        {
            try
            {
                var link = (IShellLink)new ShellLink();
                link.SetPath(target);
                link.SetWorkingDirectory(folder);
                ((IPersistFile)link).Save(path, true);
                return true;
            }
            catch (COMException) { return false; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLink
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, IntPtr data, int flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int size);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int size);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int size);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int show);
            void SetShowCmd(int show);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, int reserved);
            void Resolve(IntPtr window, int flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0000010b-0000-0000-C000-000000000046")]
        interface IPersistFile
        {
            void GetClassID(out Guid id);
            [PreserveSig] int IsDirty();
            void Load([MarshalAs(UnmanagedType.LPWStr)] string file, int mode);
            void Save([MarshalAs(UnmanagedType.LPWStr)] string file, [MarshalAs(UnmanagedType.Bool)] bool remember);
            void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string file);
            void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string file);
        }
    }
}
