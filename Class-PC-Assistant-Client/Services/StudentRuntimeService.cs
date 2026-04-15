using ClassroomControl.Student.Wpf.Models;
using ClassroomControl.Student.Wpf.Views;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Forms = System.Windows.Forms;

namespace ClassroomControl.Student.Wpf.Services
{
    public sealed class StudentRuntimeService : IDisposable
    {
        private readonly StudentAgentState _state;
        private readonly bool _uiEnabled;
        private readonly InputLockService _inputLockService = new InputLockService();
        private readonly ScreenCaptureService _screenCaptureService = new ScreenCaptureService();
        private readonly ProcessRestrictionService _processRestrictionService = new ProcessRestrictionService();
        private readonly CancellationTokenSource _shutdownTokenSource = new CancellationTokenSource();
        private TcpListener _commandListener;
        private TcpListener _remoteListener;
        private TcpListener _screenShareListener;
        private RemoteBannerWindow _remoteBannerWindow;
        private ScreenViewerWindow _screenViewerWindow;

        public StudentRuntimeService(StudentAgentState state, bool uiEnabled = true)
        {
            _state = state;
            _uiEnabled = uiEnabled;
        }

        public void Start()
        {
            try
            {
                _commandListener = new TcpListener(IPAddress.Any, StudentConfiguration.CommandPort);
                _commandListener.Start();
                RunInBackground(CommandLoopAsync, "Command loop");
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to start command listener.", ex);
                throw;
            }
        }

        private async Task CommandLoopAsync()
        {
            while (!_shutdownTokenSource.IsCancellationRequested)
            {
                TcpClient client = null;
                try
                {
                    client = await _commandListener.AcceptTcpClientAsync().ConfigureAwait(false);
                    RunInBackground(() => HandleCommandClientAsync(client), "Command client handler");
                }
                catch (Exception ex)
                {
                    client?.Dispose();
                    if (_shutdownTokenSource.IsCancellationRequested)
                    {
                        break;
                    }

                    StudentLogger.LogError("Command listener loop failed.", ex);
                }
            }
        }

        private async Task HandleCommandClientAsync(TcpClient client)
        {
            using (client)
            using (var stream = client.GetStream())
            {
                var buffer = new byte[512];
                string command = string.Empty;
                try
                {
                    command = await ReadLineWithTimeoutAsync(stream, 300, _shutdownTokenSource.Token).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    command = string.Empty;
                }
                catch (Exception ex)
                {
                    StudentLogger.LogError("Failed to read command client payload.", ex);
                }

                try
                {
                    var remoteEndPoint = client.Client.RemoteEndPoint as IPEndPoint;
                    var teacherIpAddress = remoteEndPoint == null ? string.Empty : remoteEndPoint.Address.ToString();
                    var response = string.IsNullOrWhiteSpace(command)
                        ? Environment.MachineName
                        : await HandleTeacherCommandAsync(command, stream, teacherIpAddress).ConfigureAwait(false);
                    var payload = Encoding.UTF8.GetBytes(response);
                    await stream.WriteAsync(payload, 0, payload.Length, _shutdownTokenSource.Token).ConfigureAwait(false);
                    await stream.FlushAsync(_shutdownTokenSource.Token).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    StudentLogger.LogError("Failed to write command client response.", ex);
                }
            }
        }

        private async Task<string> HandleTeacherCommandAsync(string command, NetworkStream stream, string teacherIpAddress)
        {
            try
            {
                _state.LastCommand = command;
                _state.LastUpdatedAt = DateTime.Now;

                if (command.StartsWith("ADD_BLOCKED_PROCESS:", StringComparison.OrdinalIgnoreCase))
                {
                    _processRestrictionService.Add(DecodeBase64(command.Substring("ADD_BLOCKED_PROCESS:".Length)));
                    return "OK:ADD_BLOCKED_PROCESS";
                }

                if (command.StartsWith("REMOVE_BLOCKED_PROCESS:", StringComparison.OrdinalIgnoreCase))
                {
                    _processRestrictionService.Remove(DecodeBase64(command.Substring("REMOVE_BLOCKED_PROCESS:".Length)));
                    return "OK:REMOVE_BLOCKED_PROCESS";
                }

                if (command.StartsWith("OPEN_URL:", StringComparison.OrdinalIgnoreCase))
                {
                    var url = DecodeBase64(command.Substring("OPEN_URL:".Length));
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    return "OK:OPEN_URL";
                }

                if (command.StartsWith("RECEIVE_FILE:", StringComparison.OrdinalIgnoreCase))
                {
                    await ReceiveFileAsync(command, stream).ConfigureAwait(false);
                    return "OK:RECEIVE_FILE";
                }

                switch (command)
                {
                    case "PING":
                        return "PONG:" + Environment.MachineName;
                    case "GET_BLOCKED_PROCESSES":
                        return "OK:BLOCKED:" + string.Join("|", _processRestrictionService.GetBlockedProcesses().Select(EncodeBase64));
                    case "REQUEST_FILE_SUBMIT":
                        if (!_uiEnabled)
                        {
                            return "ERR:UNSUPPORTED_IN_SERVICE";
                        }
                        await SafeInvokeOnUiAsync(() => new FileSubmitWindow(teacherIpAddress).Show()).ConfigureAwait(false);
                        return "OK:FILE_SUBMIT_WINDOW";
                    case "LOCK_INPUT":
                        if (!_uiEnabled)
                        {
                            return "ERR:UNSUPPORTED_IN_SERVICE";
                        }
                        _inputLockService.SetLocked(true);
                        _state.InputLocked = true;
                        return "OK:LOCK_INPUT";
                    case "UNLOCK_INPUT":
                        if (!_uiEnabled)
                        {
                            return "ERR:UNSUPPORTED_IN_SERVICE";
                        }
                        _inputLockService.SetLocked(false);
                        _state.InputLocked = false;
                        return "OK:UNLOCK_INPUT";
                    case "START_REMOTE_CONTROL":
                        if (!_uiEnabled)
                        {
                            return "ERR:UNSUPPORTED_IN_SERVICE";
                        }
                        StartRemoteListener();
                        return "OK:REMOTE_READY";
                    case "STOP_REMOTE_CONTROL":
                        StopRemoteListener();
                        return "OK:REMOTE_STOPPED";
                    case "START_SCREEN_SHARE":
                        if (!_uiEnabled)
                        {
                            return "ERR:UNSUPPORTED_IN_SERVICE";
                        }
                        StartScreenShareListener();
                        return "OK:SCREEN_SHARE_READY";
                    case "STOP_SCREEN_SHARE":
                        StopScreenShareListener();
                        return "OK:SCREEN_SHARE_STOPPED";
                    case "SHUTDOWN_PC":
                        Process.Start("shutdown", "/s /t 0 /f");
                        return "OK:SHUTDOWN_PC";
                    case "RESTART_PC":
                        Process.Start("shutdown", "/r /t 0 /f");
                        return "OK:RESTART_PC";
                    default:
                        return "ERR:UNKNOWN_COMMAND";
                }
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Teacher command handling failed: " + command, ex);
                return "ERR:COMMAND_FAILED";
            }
        }

        private void StartRemoteListener()
        {
            if (_remoteListener != null)
            {
                return;
            }

            try
            {
                _remoteListener = new TcpListener(IPAddress.Any, StudentConfiguration.RemoteControlPort);
                _remoteListener.Start();
                _state.RemoteReady = true;
                RunInBackground(RemoteLoopAsync, "Remote control loop");
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to start remote control listener.", ex);
                throw;
            }
        }

        private async Task RemoteLoopAsync()
        {
            while (_remoteListener != null && !_shutdownTokenSource.IsCancellationRequested)
            {
                TcpClient client = null;
                CancellationTokenSource sessionCancellationTokenSource = null;
                try
                {
                    client = await _remoteListener.AcceptTcpClientAsync().ConfigureAwait(false);
                    client.NoDelay = true;
                    sessionCancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(_shutdownTokenSource.Token);
                    _state.RemoteConnected = true;
                    await SafeInvokeOnUiAsync(() =>
                    {
                        if (_remoteBannerWindow == null)
                        {
                            _remoteBannerWindow = new RemoteBannerWindow();
                        }

                        _remoteBannerWindow.Show();
                    }).ConfigureAwait(false);

                    var frameTask = Task.Run(() => RunGuardedAsync(() => RemoteFrameLoopAsync(client, sessionCancellationTokenSource.Token), "Remote frame loop"));
                    await RemoteCommandLoopAsync(client, sessionCancellationTokenSource.Token).ConfigureAwait(false);
                    sessionCancellationTokenSource.Cancel();
                    await frameTask.ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    if (!_shutdownTokenSource.IsCancellationRequested)
                    {
                        StudentLogger.LogError("Remote control session failed.", ex);
                    }
                }
                finally
                {
                    sessionCancellationTokenSource?.Dispose();
                    client?.Dispose();
                    _state.RemoteConnected = false;
                    await SafeInvokeOnUiAsync(() => _remoteBannerWindow?.Hide()).ConfigureAwait(false);
                }
            }
        }

        private async Task RemoteFrameLoopAsync(TcpClient client, CancellationToken token)
        {
            using (var stream = client.GetStream())
            {
                while (!token.IsCancellationRequested)
                {
                    var frame = _screenCaptureService.CaptureDesktopFrame();
                    if (frame == null || frame.JpegBytes == null || frame.JpegBytes.Length == 0)
                    {
                        await Task.Delay(250, token).ConfigureAwait(false);
                        continue;
                    }

                    var payloadSize = BitConverter.GetBytes(frame.JpegBytes.Length);
                    var frameLeft = BitConverter.GetBytes(frame.Bounds.Left);
                    var frameTop = BitConverter.GetBytes(frame.Bounds.Top);
                    var frameWidth = BitConverter.GetBytes(frame.Bounds.Width);
                    var frameHeight = BitConverter.GetBytes(frame.Bounds.Height);
                    await stream.WriteAsync(payloadSize, 0, payloadSize.Length, token).ConfigureAwait(false);
                    await stream.WriteAsync(frameLeft, 0, frameLeft.Length, token).ConfigureAwait(false);
                    await stream.WriteAsync(frameTop, 0, frameTop.Length, token).ConfigureAwait(false);
                    await stream.WriteAsync(frameWidth, 0, frameWidth.Length, token).ConfigureAwait(false);
                    await stream.WriteAsync(frameHeight, 0, frameHeight.Length, token).ConfigureAwait(false);
                    await stream.WriteAsync(frame.JpegBytes, 0, frame.JpegBytes.Length, token).ConfigureAwait(false);
                    await stream.FlushAsync(token).ConfigureAwait(false);
                    await Task.Delay(StudentConfiguration.RemoteFrameIntervalMilliseconds, token).ConfigureAwait(false);
                }
            }
        }

        private async Task RemoteCommandLoopAsync(TcpClient client, CancellationToken token)
        {
            using (var stream = client.GetStream())
            {
                var buffer = new byte[1024];
                var pending = string.Empty;
                while (!token.IsCancellationRequested)
                {
                    var read = await stream.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false);
                    if (read <= 0)
                    {
                        break;
                    }

                    pending += Encoding.ASCII.GetString(buffer, 0, read);
                    string line;
                    while ((line = ReadLine(ref pending)) != null)
                    {
                        try
                        {
                            ExecuteRemoteCommand(line);
                        }
                        catch (Exception ex)
                        {
                            StudentLogger.LogError("Failed to execute remote command: " + line, ex);
                        }
                    }
                }
            }
        }

        private void ExecuteRemoteCommand(string line)
        {
            var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return;
            }

            var virtualScreen = Forms.SystemInformation.VirtualScreen;

            switch (parts[0])
            {
                case "MOVE":
                    if (parts.Length >= 3 && int.TryParse(parts[1], out var x) && int.TryParse(parts[2], out var y))
                    {
                        NativeMethods.SetCursorPos(virtualScreen.Left + x, virtualScreen.Top + y);
                    }

                    break;
                case "MOVE_NORM":
                    if (parts.Length >= 3 &&
                        double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var normalizedX) &&
                        double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var normalizedY))
                    {
                        normalizedX = Math.Max(0.0, Math.Min(1.0, normalizedX));
                        normalizedY = Math.Max(0.0, Math.Min(1.0, normalizedY));
                        var absoluteX = virtualScreen.Left + (int)Math.Round(normalizedX * (virtualScreen.Width - 1));
                        var absoluteY = virtualScreen.Top + (int)Math.Round(normalizedY * (virtualScreen.Height - 1));
                        NativeMethods.SetCursorPos(absoluteX, absoluteY);
                    }

                    break;
                case "MOVE_META":
                    if (parts.Length >= 7 &&
                        double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var metaNormalizedX) &&
                        double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var metaNormalizedY) &&
                        int.TryParse(parts[3], out var frameLeftValue) &&
                        int.TryParse(parts[4], out var frameTopValue) &&
                        int.TryParse(parts[5], out var frameWidthValue) &&
                        int.TryParse(parts[6], out var frameHeightValue))
                    {
                        metaNormalizedX = Math.Max(0.0, Math.Min(1.0, metaNormalizedX));
                        metaNormalizedY = Math.Max(0.0, Math.Min(1.0, metaNormalizedY));
                        var absoluteX = frameLeftValue + (int)Math.Round(metaNormalizedX * (Math.Max(1, frameWidthValue) - 1));
                        var absoluteY = frameTopValue + (int)Math.Round(metaNormalizedY * (Math.Max(1, frameHeightValue) - 1));
                        NativeMethods.SetCursorPos(absoluteX, absoluteY);
                    }

                    break;
                case "MOUSE_DOWN":
                case "MOUSE_UP":
                    SendMouseButton(parts[0], parts.ElementAtOrDefault(1));
                    break;
                case "WHEEL":
                    if (parts.Length >= 2 && int.TryParse(parts[1], out var delta))
                    {
                        var input = new NativeMethods.INPUT
                        {
                            type = NativeMethods.INPUT_MOUSE,
                            U = new NativeMethods.InputUnion
                            {
                                mi = new NativeMethods.MOUSEINPUT
                                {
                                    mouseData = (uint)delta,
                                    dwFlags = NativeMethods.MOUSEEVENTF_WHEEL
                                }
                            }
                        };
                        NativeMethods.SendInput(1, new[] { input }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.INPUT)));
                    }

                    break;
                case "KEY_DOWN":
                case "KEY_UP":
                    if (parts.Length >= 2 && ushort.TryParse(parts[1], out var key))
                    {
                        var input = new NativeMethods.INPUT
                        {
                            type = NativeMethods.INPUT_KEYBOARD,
                            U = new NativeMethods.InputUnion
                            {
                                ki = new NativeMethods.KEYBDINPUT
                                {
                                    wVk = key,
                                    dwFlags = parts[0] == "KEY_UP" ? NativeMethods.KEYEVENTF_KEYUP : 0
                                }
                            }
                        };
                        NativeMethods.SendInput(1, new[] { input }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.INPUT)));
                    }

                    break;
            }
        }

        private static void SendMouseButton(string action, string button)
        {
            var isRight = string.Equals(button, "RIGHT", StringComparison.OrdinalIgnoreCase);
            var flag = isRight
                ? (action == "MOUSE_DOWN" ? NativeMethods.MOUSEEVENTF_RIGHTDOWN : NativeMethods.MOUSEEVENTF_RIGHTUP)
                : (action == "MOUSE_DOWN" ? NativeMethods.MOUSEEVENTF_LEFTDOWN : NativeMethods.MOUSEEVENTF_LEFTUP);

            var input = new NativeMethods.INPUT
            {
                type = NativeMethods.INPUT_MOUSE,
                U = new NativeMethods.InputUnion { mi = new NativeMethods.MOUSEINPUT { dwFlags = flag } }
            };
            NativeMethods.SendInput(1, new[] { input }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.INPUT)));
        }

        private void StartScreenShareListener()
        {
            if (_screenShareListener != null)
            {
                return;
            }

            try
            {
                _screenShareListener = new TcpListener(IPAddress.Any, StudentConfiguration.ScreenSharePort);
                _screenShareListener.Start();
                _state.ScreenShareReady = true;
                RunInBackground(ScreenShareLoopAsync, "Screen share loop");
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to start screen share listener.", ex);
                throw;
            }
        }

        private async Task ScreenShareLoopAsync()
        {
            while (_screenShareListener != null && !_shutdownTokenSource.IsCancellationRequested)
            {
                TcpClient client = null;
                try
                {
                    client = await _screenShareListener.AcceptTcpClientAsync().ConfigureAwait(false);
                    _state.ScreenShareConnected = true;
                    await SafeInvokeOnUiAsync(() =>
                    {
                        if (_screenViewerWindow == null)
                        {
                            _screenViewerWindow = new ScreenViewerWindow();
                        }

                        _screenViewerWindow.Show();
                    }).ConfigureAwait(false);

                    using (var stream = client.GetStream())
                    {
                        while (!_shutdownTokenSource.IsCancellationRequested)
                        {
                            var sizeBytes = await ReceiveExactAsync(stream, 4, _shutdownTokenSource.Token).ConfigureAwait(false);
                            var size = BitConverter.ToInt32(sizeBytes, 0);
                            if (size <= 0 || size > 50 * 1024 * 1024)
                            {
                                break;
                            }

                            var payload = await ReceiveExactAsync(stream, size, _shutdownTokenSource.Token).ConfigureAwait(false);
                            await SafeInvokeOnUiAsync(() =>
                            {
                                if (_screenViewerWindow == null)
                                {
                                    _screenViewerWindow = new ScreenViewerWindow();
                                }

                                _screenViewerWindow.UpdateFrame(payload);
                                _screenViewerWindow.Show();
                            }).ConfigureAwait(false);
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (!_shutdownTokenSource.IsCancellationRequested)
                    {
                        StudentLogger.LogError("Screen share session failed.", ex);
                    }
                }
                finally
                {
                    client?.Dispose();
                    _state.ScreenShareConnected = false;
                    await SafeInvokeOnUiAsync(() => _screenViewerWindow?.Hide()).ConfigureAwait(false);
                }
            }
        }

        private static async Task<byte[]> ReceiveExactAsync(Stream stream, int size, CancellationToken token)
        {
            var buffer = new byte[size];
            var offset = 0;
            while (offset < size)
            {
                var read = await stream.ReadAsync(buffer, offset, size - offset, token).ConfigureAwait(false);
                if (read <= 0)
                {
                    throw new IOException("Remote connection closed.");
                }

                offset += read;
            }

            return buffer;
        }

        private async Task ReceiveFileAsync(string command, Stream stream)
        {
            var parts = command.Split(':');
            if (parts.Length != 3 || !long.TryParse(parts[2], out var length) || length < 0)
            {
                throw new IOException("Invalid file receive header.");
            }

            var fileName = SanitizeFileName(DecodeBase64(parts[1]));
            var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var saveDirectory = Path.Combine(desktopPath, StudentConfiguration.ReceivedFilesFolderName);
            Directory.CreateDirectory(saveDirectory);
            var savePath = GetAvailablePath(Path.Combine(saveDirectory, fileName));

            using (var fileStream = File.Create(savePath))
            {
                var transferBuffer = new byte[81920];
                var remaining = length;
                while (remaining > 0)
                {
                    var read = await stream.ReadAsync(transferBuffer, 0, (int)Math.Min(transferBuffer.Length, remaining), _shutdownTokenSource.Token).ConfigureAwait(false);
                    if (read <= 0)
                    {
                        throw new IOException("File transfer ended before all bytes were received.");
                    }

                    await fileStream.WriteAsync(transferBuffer, 0, read, _shutdownTokenSource.Token).ConfigureAwait(false);
                    remaining -= read;
                }
            }
        }

        private static async Task<int> ReadWithTimeoutAsync(Stream stream, byte[] buffer, int timeoutMilliseconds, CancellationToken token)
        {
            var readTask = stream.ReadAsync(buffer, 0, buffer.Length, token);
            var timeoutTask = Task.Delay(timeoutMilliseconds, token);
            var completedTask = await Task.WhenAny(readTask, timeoutTask).ConfigureAwait(false);
            if (completedTask == timeoutTask)
            {
                throw new TimeoutException("Timed out while waiting for teacher command.");
            }

            return await readTask.ConfigureAwait(false);
        }

        private static async Task<string> ReadLineWithTimeoutAsync(Stream stream, int timeoutMilliseconds, CancellationToken token)
        {
            var readTask = ReadHeaderLineAsync(stream, token);
            var timeoutTask = Task.Delay(timeoutMilliseconds, token);
            var completedTask = await Task.WhenAny(readTask, timeoutTask).ConfigureAwait(false);
            if (completedTask == timeoutTask)
            {
                throw new TimeoutException("Timed out while waiting for teacher command.");
            }

            return await readTask.ConfigureAwait(false);
        }

        private static async Task<string> ReadHeaderLineAsync(Stream stream, CancellationToken token)
        {
            var bytes = new MemoryStream();
            var buffer = new byte[1];
            while (true)
            {
                var read = await stream.ReadAsync(buffer, 0, 1, token).ConfigureAwait(false);
                if (read <= 0)
                {
                    return Encoding.UTF8.GetString(bytes.ToArray()).Trim();
                }

                if (buffer[0] == (byte)'\n')
                {
                    return Encoding.UTF8.GetString(bytes.ToArray()).Trim();
                }

                bytes.WriteByte(buffer[0]);
                if (bytes.Length > 8192)
                {
                    throw new IOException("Command header is too large.");
                }
            }
        }

        private static string ReadLine(ref string pending)
        {
            var index = pending.IndexOf('\n');
            if (index < 0)
            {
                return null;
            }

            var line = pending.Substring(0, index).Trim();
            pending = pending.Substring(index + 1);
            return line;
        }

        private static string EncodeBase64(string value)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? string.Empty));
        }

        private static string DecodeBase64(string value)
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(value));
        }

        private static string SanitizeFileName(string fileName)
        {
            var safeName = string.IsNullOrWhiteSpace(fileName) ? "received-file" : Path.GetFileName(fileName);
            foreach (var invalid in Path.GetInvalidFileNameChars())
            {
                safeName = safeName.Replace(invalid, '_');
            }

            return safeName;
        }

        private static string GetAvailablePath(string path)
        {
            if (!File.Exists(path))
            {
                return path;
            }

            var directory = Path.GetDirectoryName(path);
            var name = Path.GetFileNameWithoutExtension(path);
            var extension = Path.GetExtension(path);
            for (var index = 1; ; index++)
            {
                var candidate = Path.Combine(directory, name + "_" + index + extension);
                if (!File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        private void StopRemoteListener()
        {
            try
            {
                _remoteListener?.Stop();
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to stop remote listener.", ex);
            }

            _remoteListener = null;
            _state.RemoteReady = false;
            _state.RemoteConnected = false;

            try
            {
                Application.Current?.Dispatcher.Invoke(() => _remoteBannerWindow?.Hide());
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to hide remote banner.", ex);
            }
        }

        private void StopScreenShareListener()
        {
            try
            {
                _screenShareListener?.Stop();
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to stop screen share listener.", ex);
            }

            _screenShareListener = null;
            _state.ScreenShareReady = false;
            _state.ScreenShareConnected = false;

            try
            {
                Application.Current?.Dispatcher.Invoke(() => _screenViewerWindow?.Hide());
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to hide screen viewer window.", ex);
            }
        }

        public void Dispose()
        {
            _shutdownTokenSource.Cancel();

            try
            {
                _commandListener?.Stop();
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to stop command listener.", ex);
            }

            StopRemoteListener();
            StopScreenShareListener();

            try
            {
                _inputLockService.Dispose();
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to dispose input lock service.", ex);
            }

            try
            {
                _processRestrictionService.Dispose();
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to dispose process restriction service.", ex);
            }

            try
            {
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    _remoteBannerWindow?.Close();
                    _screenViewerWindow?.Close();
                });
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to close runtime windows.", ex);
            }
        }

        private void RunInBackground(Func<Task> asyncAction, string operationName)
        {
            Task.Run(() => RunGuardedAsync(asyncAction, operationName));
        }

        private async Task RunGuardedAsync(Func<Task> asyncAction, string operationName)
        {
            try
            {
                await asyncAction().ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_shutdownTokenSource.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                StudentLogger.LogError(operationName + " crashed.", ex);
            }
        }

        private static Task SafeInvokeOnUiAsync(Action action)
        {
            try
            {
                var application = Application.Current;
                if (application == null)
                {
                    action();
                    return Task.CompletedTask;
                }

                return application.Dispatcher.InvokeAsync(action).Task;
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("UI dispatcher invocation failed.", ex);
                return Task.CompletedTask;
            }
        }
    }
}
