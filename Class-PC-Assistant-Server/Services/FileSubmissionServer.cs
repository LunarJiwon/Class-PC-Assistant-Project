using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ClassroomControl.Wpf.Services
{
    public sealed class FileSubmissionServer : IDisposable
    {
        private readonly string _saveDirectory;
        private readonly CancellationTokenSource _shutdownTokenSource = new CancellationTokenSource();
        private TcpListener _listener;

        public FileSubmissionServer(string baseDirectory)
        {
            _saveDirectory = Path.Combine(baseDirectory, TeacherConfiguration.SubmittedFilesFolderName);
        }

        public void Start()
        {
            Directory.CreateDirectory(_saveDirectory);
            _listener = new TcpListener(IPAddress.Any, TeacherConfiguration.FileSubmitPort);
            _listener.Start();
            Task.Run(AcceptLoopAsync);
        }

        private async Task AcceptLoopAsync()
        {
            while (!_shutdownTokenSource.IsCancellationRequested)
            {
                TcpClient client = null;
                try
                {
                    client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    _ = Task.Run(() => HandleClientAsync(client));
                }
                catch
                {
                    client?.Dispose();
                    if (_shutdownTokenSource.IsCancellationRequested)
                    {
                        break;
                    }
                }
            }
        }

        private async Task HandleClientAsync(TcpClient client)
        {
            using (client)
            using (var stream = client.GetStream())
            {
                var header = await ReadHeaderLineAsync(stream, _shutdownTokenSource.Token).ConfigureAwait(false);
                var parts = header.Split(':');
                if (parts.Length != 3 || !long.TryParse(parts[2], out var length) || length < 0)
                {
                    await WriteResponseAsync(stream, "ERR:BAD_FILE_HEADER").ConfigureAwait(false);
                    return;
                }

                var fileName = SanitizeFileName(DecodeBase64(parts[1]));
                var remoteEndPoint = client.Client.RemoteEndPoint as IPEndPoint;
                var prefix = remoteEndPoint == null ? "student" : remoteEndPoint.Address.ToString().Replace(':', '_');
                var savePath = GetAvailablePath(Path.Combine(_saveDirectory, prefix + "_" + fileName));

                using (var fileStream = File.Create(savePath))
                {
                    await CopyExactAsync(stream, fileStream, length, _shutdownTokenSource.Token).ConfigureAwait(false);
                }

                await WriteResponseAsync(stream, "OK:FILE_SUBMITTED").ConfigureAwait(false);
            }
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
                    throw new IOException("Connection closed before file header.");
                }

                if (buffer[0] == (byte)'\n')
                {
                    return Encoding.UTF8.GetString(bytes.ToArray()).Trim();
                }

                bytes.WriteByte(buffer[0]);
                if (bytes.Length > 8192)
                {
                    throw new IOException("File header is too large.");
                }
            }
        }

        private static async Task CopyExactAsync(Stream source, Stream destination, long length, CancellationToken token)
        {
            var buffer = new byte[81920];
            var remaining = length;
            while (remaining > 0)
            {
                var read = await source.ReadAsync(buffer, 0, (int)Math.Min(buffer.Length, remaining), token).ConfigureAwait(false);
                if (read <= 0)
                {
                    throw new IOException("Connection closed during file transfer.");
                }

                await destination.WriteAsync(buffer, 0, read, token).ConfigureAwait(false);
                remaining -= read;
            }
        }

        private static Task WriteResponseAsync(Stream stream, string response)
        {
            var bytes = Encoding.UTF8.GetBytes(response);
            return stream.WriteAsync(bytes, 0, bytes.Length);
        }

        private static string SanitizeFileName(string fileName)
        {
            var safeName = string.IsNullOrWhiteSpace(fileName) ? "submitted-file" : Path.GetFileName(fileName);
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

        private static string DecodeBase64(string value)
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(value));
        }

        public void Dispose()
        {
            _shutdownTokenSource.Cancel();
            try
            {
                _listener?.Stop();
            }
            catch
            {
            }

            _shutdownTokenSource.Dispose();
        }
    }
}
