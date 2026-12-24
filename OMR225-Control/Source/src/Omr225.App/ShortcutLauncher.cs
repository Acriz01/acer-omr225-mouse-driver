using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Omr225.App
{
    /// <summary>Routes explicit, session-only Windows hotkeys to locally selected programs.</summary>
    internal sealed class ShortcutLauncher : IDisposable
    {
        private const int HotkeyMessage = 0x0312;
        private const int FirstHotkeyId = 0x4D00;
        private const int ButtonCount = 9;
        private const uint FirstVirtualKey = 0x70; // F1
        private const uint Modifiers = 0x0001 | 0x0002 | 0x0004; // Alt, Ctrl, Shift
        private const uint NoRepeat = 0x4000;

        private readonly Window owner;
        private readonly Action<string> status;
        private readonly Dictionary<int, string> programs = new Dictionary<int, string>();
        private HwndSource source;
        private bool disposed;

        public ShortcutLauncher(Window owner, Action<string> status)
        {
            if (owner == null) throw new ArgumentNullException("owner");
            if (status == null) throw new ArgumentNullException("status");
            this.owner = owner;
            this.status = status;
            owner.Closed += OwnerClosed;
        }

        public void Bind(int buttonIndex, string exePath)
        {
            if (disposed) throw new ObjectDisposedException("ShortcutLauncher");
            ValidateButtonIndex(buttonIndex);
            string program = ValidateProgramPath(exePath);

            // The firmware emits a keyboard chord. Windows owns the hotkey registration,
            // so the launcher needs no keyboard hook and receives only its reserved chords.
            if (source == null)
            {
                source = HwndSource.FromHwnd(new WindowInteropHelper(owner).Handle);
                if (source == null)
                    throw new InvalidOperationException(UiLanguage.T("The app window is not ready to register a shortcut."));
                source.AddHook(OnWindowMessage);
            }

            if (!programs.ContainsKey(buttonIndex) &&
                !RegisterHotKey(source.Handle, FirstHotkeyId + buttonIndex, Modifiers | NoRepeat,
                    FirstVirtualKey + (uint)buttonIndex))
            {
                int error = Marshal.GetLastWin32Error();
                throw new Win32Exception(error, UiLanguage.T("Could not reserve Ctrl+Alt+Shift+F") + (buttonIndex + 1) +
                    ". " + new Win32Exception(error).Message);
            }

            programs[buttonIndex] = program;
        }

        /// <summary>The program bound in this session, or null.</summary>
        public string ProgramFor(int buttonIndex)
        {
            string program;
            return programs.TryGetValue(buttonIndex, out program) ? program : null;
        }

        public void Unbind(int buttonIndex)
        {
            ValidateButtonIndex(buttonIndex);
            if (programs.Remove(buttonIndex) && source != null && !source.IsDisposed)
                UnregisterHotKey(source.Handle, FirstHotkeyId + buttonIndex);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            owner.Closed -= OwnerClosed;
            if (source != null && !source.IsDisposed)
            {
                foreach (int buttonIndex in programs.Keys)
                    UnregisterHotKey(source.Handle, FirstHotkeyId + buttonIndex);
                source.RemoveHook(OnWindowMessage);
            }
            programs.Clear();
            source = null;
        }

        private void OwnerClosed(object sender, EventArgs e)
        {
            Dispose();
        }

        private IntPtr OnWindowMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam,
            ref bool handled)
        {
            if (message != HotkeyMessage) return IntPtr.Zero;
            long index = wParam.ToInt64() - FirstHotkeyId;
            if (index < 0 || index >= ButtonCount) return IntPtr.Zero;

            uint chord = unchecked((uint)lParam.ToInt64());
            if ((chord & 0xFFFF & ~NoRepeat) != Modifiers || (chord >> 16) != FirstVirtualKey + (uint)index)
                return IntPtr.Zero;

            string program;
            if (!programs.TryGetValue((int)index, out program)) return IntPtr.Zero;
            handled = true;

            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = program,
                    WorkingDirectory = Path.GetDirectoryName(program),
                    UseShellExecute = false,
                };
                using (Process.Start(startInfo)) { }
            }
            catch (Win32Exception error)
            {
                status(UiLanguage.T("Could not start ") + Path.GetFileName(program) + ". " + error.Message);
            }
            catch (InvalidOperationException error)
            {
                status(UiLanguage.T("Could not start ") + Path.GetFileName(program) + ". " + error.Message);
            }

            return IntPtr.Zero;
        }

        private static void ValidateButtonIndex(int buttonIndex)
        {
            if (buttonIndex < 0 || buttonIndex >= ButtonCount)
                throw new ArgumentOutOfRangeException("buttonIndex");
        }

        private static string ValidateProgramPath(string exePath)
        {
            // Require a drive-qualified path so CreateProcess never searches PATH or runs a script.
            if (string.IsNullOrWhiteSpace(exePath) || exePath.Length < 4 || exePath[1] != ':' ||
                (exePath[2] != Path.DirectorySeparatorChar && exePath[2] != Path.AltDirectorySeparatorChar))
                throw new ArgumentException(UiLanguage.T("Choose a local .exe file."));

            string fullPath = Path.GetFullPath(exePath);
            if (!string.Equals(Path.GetExtension(fullPath), ".exe", StringComparison.OrdinalIgnoreCase) ||
                new DriveInfo(Path.GetPathRoot(fullPath)).DriveType == DriveType.Network || !File.Exists(fullPath))
                throw new ArgumentException(UiLanguage.T("Choose an existing local .exe file."));

            return fullPath;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint virtualKey);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterHotKey(IntPtr window, int id);
    }
}
