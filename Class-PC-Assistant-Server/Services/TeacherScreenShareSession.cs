using ClassroomControl.Wpf.Models;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Forms = System.Windows.Forms;

namespace ClassroomControl.Wpf.Services
{
    public enum ScreenShareSourceKind
    {
        Monitor,
        Window
    }

    public sealed class ScreenShareSource
    {
        private ScreenShareSource(ScreenShareSourceKind kind, Forms.Screen screen, IntPtr windowHandle, string title)
        {
            Kind = kind;
            Screen = screen;
            WindowHandle = windowHandle;
            Title = title ?? string.Empty;
        }

        public ScreenShareSourceKind Kind { get; }
        public Forms.Screen Screen { get; }
        public IntPtr WindowHandle { get; }
        public string Title { get; }

        public static ScreenShareSource FromMonitor(Forms.Screen screen)
        {
            return new ScreenShareSource(ScreenShareSourceKind.Monitor, screen, IntPtr.Zero, screen.DeviceName);
        }

        public static ScreenShareSource FromWindow(WindowShareTarget window)
        {
            return new ScreenShareSource(ScreenShareSourceKind.Window, null, window.Handle, window.Title);
        }
    }

    public sealed class WindowShareTarget
    {
        public WindowShareTarget(IntPtr handle, string title, Rectangle bounds)
        {
            Handle = handle;
            Title = title;
            Bounds = bounds;
        }

        public IntPtr Handle { get; }
        public string Title { get; }
        public Rectangle Bounds { get; }

        public string DisplayName => $"{Title} ({Bounds.Width}x{Bounds.Height})";
    }

    public static class WindowShareEnumerator
    {
        public static IReadOnlyList<WindowShareTarget> GetShareableWindows()
        {
            var windows = new List<WindowShareTarget>();
            var currentProcessId = System.Diagnostics.Process.GetCurrentProcess().Id;

            NativeMethods.EnumWindows((handle, _) =>
            {
                if (!NativeMethods.IsWindowVisible(handle))
                {
                    return true;
                }

                NativeMethods.GetWindowThreadProcessId(handle, out var processId);
                if (processId == currentProcessId)
                {
                    return true;
                }

                var titleBuilder = new StringBuilder(512);
                NativeMethods.GetWindowText(handle, titleBuilder, titleBuilder.Capacity);
                var title = titleBuilder.ToString().Trim();
                if (string.IsNullOrWhiteSpace(title))
                {
                    return true;
                }

                if (!NativeMethods.GetWindowRect(handle, out var rect))
                {
                    return true;
                }

                var bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
                if (bounds.Width < 80 || bounds.Height < 60)
                {
                    return true;
                }

                windows.Add(new WindowShareTarget(handle, title, bounds));
                return true;
            }, IntPtr.Zero);

            return windows.OrderBy(window => window.Title).ToList();
        }

        private static class NativeMethods
        {
            public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

            [DllImport("user32.dll")]
            public static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);

            [DllImport("user32.dll")]
            public static extern bool IsWindowVisible(IntPtr hWnd);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

            [DllImport("user32.dll")]
            public static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

            [DllImport("user32.dll")]
            public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int processId);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }
    }

    public sealed class TeacherScreenShareSession : IDisposable
    {
        private const int ScreenShareFrameIntervalMilliseconds = 33;
        private readonly TeacherProtocolClient _protocolClient;
        private readonly List<TcpClient> _clients = new List<TcpClient>();
#if NET8_0_OR_GREATER
        private WindowsGraphicsCaptureService.WindowCaptureSession _windowCaptureSession;
#endif

        public TeacherScreenShareSession(TeacherProtocolClient protocolClient)
        {
            _protocolClient = protocolClient;
        }

        public async Task StartAsync(IEnumerable<StudentRecord> students, Forms.Screen screen, CancellationToken cancellationToken)
        {
            await StartAsync(students, ScreenShareSource.FromMonitor(screen), cancellationToken).ConfigureAwait(false);
        }

        public async Task StartAsync(IEnumerable<StudentRecord> students, ScreenShareSource source, CancellationToken cancellationToken)
        {
            foreach (var student in students)
            {
                _clients.Add(await _protocolClient.ConnectScreenShareAsync(student, cancellationToken).ConfigureAwait(false));
            }

            while (!cancellationToken.IsCancellationRequested)
            {
                var jpeg = await CaptureSourceAsync(source, cancellationToken).ConfigureAwait(false);
                if (jpeg.Length == 0)
                {
                    await Task.Delay(ScreenShareFrameIntervalMilliseconds, cancellationToken).ConfigureAwait(false);
                    continue;
                }
                var size = BitConverter.GetBytes(jpeg.Length);

                foreach (var client in _clients.ToList())
                {
                    try
                    {
                        var stream = client.GetStream();
                        await stream.WriteAsync(size, 0, size.Length, cancellationToken).ConfigureAwait(false);
                        await stream.WriteAsync(jpeg, 0, jpeg.Length, cancellationToken).ConfigureAwait(false);
                        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch
                    {
                        client.Dispose();
                        _clients.Remove(client);
                    }
                }

                await Task.Delay(ScreenShareFrameIntervalMilliseconds, cancellationToken).ConfigureAwait(false);
            }
        }

        private async Task<byte[]> CaptureSourceAsync(ScreenShareSource source, CancellationToken cancellationToken)
        {
            if (source.Kind == ScreenShareSourceKind.Window)
            {
#if NET8_0_OR_GREATER
                if (WindowsGraphicsCaptureService.IsSupported)
                {
                    try
                    {
                        if (_windowCaptureSession == null || _windowCaptureSession.WindowHandle != source.WindowHandle)
                        {
                            _windowCaptureSession?.Dispose();
                            _windowCaptureSession = new WindowsGraphicsCaptureService.WindowCaptureSession(source.WindowHandle);
                        }

                        return await _windowCaptureSession.CaptureJpegAsync(78L, cancellationToken).ConfigureAwait(false);
                    }
                    catch
                    {
                        // Fall back to the legacy capture path when WGC cannot capture this window.
                    }
                }
#endif
                return CaptureWindow(source.WindowHandle);
            }

            return CaptureScreen(source.Screen);
        }

        private static byte[] CaptureScreen(Forms.Screen screen)
        {
            using (var bitmap = new Bitmap(screen.Bounds.Width, screen.Bounds.Height, PixelFormat.Format24bppRgb))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var stream = new MemoryStream())
            {
                graphics.CopyFromScreen(screen.Bounds.Left, screen.Bounds.Top, 0, 0, bitmap.Size);
                var encoder = ImageCodecInfo.GetImageEncoders().First(codec => codec.MimeType == "image/jpeg");
                var parameters = new EncoderParameters(1);
                parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 78L);
                bitmap.Save(stream, encoder, parameters);
                return stream.ToArray();
            }
        }

        private static byte[] CaptureWindow(IntPtr windowHandle)
        {
            if (!NativeMethods.GetWindowRect(windowHandle, out var rect))
            {
                return Array.Empty<byte>();
            }

            var bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return Array.Empty<byte>();
            }

            using (var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                var hdc = graphics.GetHdc();
                try
                {
                    if (!NativeMethods.PrintWindow(windowHandle, hdc, 0))
                    {
                        graphics.ReleaseHdc(hdc);
                        hdc = IntPtr.Zero;
                        graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bitmap.Size);
                    }
                }
                finally
                {
                    if (hdc != IntPtr.Zero)
                    {
                        graphics.ReleaseHdc(hdc);
                    }
                }

                return EncodeJpeg(bitmap);
            }
        }

        private static byte[] EncodeJpeg(Bitmap bitmap)
        {
            using (var stream = new MemoryStream())
            {
                var encoder = ImageCodecInfo.GetImageEncoders().First(codec => codec.MimeType == "image/jpeg");
                var parameters = new EncoderParameters(1);
                parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 78L);
                bitmap.Save(stream, encoder, parameters);
                return stream.ToArray();
            }
        }

        public void Dispose()
        {
#if NET8_0_OR_GREATER
            try { _windowCaptureSession?.Dispose(); } catch { }
            _windowCaptureSession = null;
#endif
            foreach (var client in _clients)
            {
                try { client.Dispose(); } catch { }
            }

            _clients.Clear();
        }

        private static class NativeMethods
        {
            public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

            [DllImport("user32.dll")]
            public static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);

            [DllImport("user32.dll")]
            public static extern bool IsWindowVisible(IntPtr hWnd);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

            [DllImport("user32.dll")]
            public static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

            [DllImport("user32.dll")]
            public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int processId);

            [DllImport("user32.dll")]
            public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint flags);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }
    }
}
