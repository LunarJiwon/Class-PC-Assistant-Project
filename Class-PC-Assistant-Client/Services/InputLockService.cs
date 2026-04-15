using ClassroomControl.Student.Wpf.Views;
using System;
using System.Diagnostics;
using System.Windows;

namespace ClassroomControl.Student.Wpf.Services
{
    public sealed class InputLockService : IDisposable
    {
        private readonly NativeMethods.HookProc _keyboardProc;
        private readonly NativeMethods.HookProc _mouseProc;
        private IntPtr _keyboardHook = IntPtr.Zero;
        private IntPtr _mouseHook = IntPtr.Zero;
        private InputLockOverlayWindow _overlayWindow;

        public InputLockService()
        {
            _keyboardProc = KeyboardHookCallback;
            _mouseProc = MouseHookCallback;
        }

        public bool IsLocked { get; private set; }

        public void SetLocked(bool locked)
        {
            try
            {
                IsLocked = locked;
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (locked)
                    {
                        EnsureHooks();
                        if (_overlayWindow == null)
                        {
                            _overlayWindow = new InputLockOverlayWindow();
                        }

                        _overlayWindow.Show();
                    }
                    else
                    {
                        _overlayWindow?.Hide();
                        ReleaseHooks();
                    }
                });
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to change input lock state.", ex);
            }
        }

        private void EnsureHooks()
        {
            if (_keyboardHook != IntPtr.Zero)
            {
                return;
            }

            try
            {
                using (var process = Process.GetCurrentProcess())
                using (var module = process.MainModule)
                {
                    var handle = NativeMethods.GetModuleHandle(module.ModuleName);
                    _keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyboardProc, handle, 0);
                    _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, handle, 0);
                }
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to install input hooks.", ex);
            }
        }

        private void ReleaseHooks()
        {
            try
            {
                if (_keyboardHook != IntPtr.Zero)
                {
                    NativeMethods.UnhookWindowsHookEx(_keyboardHook);
                    _keyboardHook = IntPtr.Zero;
                }

                if (_mouseHook != IntPtr.Zero)
                {
                    NativeMethods.UnhookWindowsHookEx(_mouseHook);
                    _mouseHook = IntPtr.Zero;
                }
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to release input hooks.", ex);
            }
        }

        private IntPtr KeyboardHookCallback(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && IsLocked)
            {
                return new IntPtr(1);
            }

            return NativeMethods.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        private IntPtr MouseHookCallback(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && IsLocked)
            {
                return new IntPtr(1);
            }

            return NativeMethods.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        public void Dispose()
        {
            try
            {
                ReleaseHooks();
                Application.Current?.Dispatcher.Invoke(() => _overlayWindow?.Close());
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to dispose input lock service.", ex);
            }
        }
    }
}
