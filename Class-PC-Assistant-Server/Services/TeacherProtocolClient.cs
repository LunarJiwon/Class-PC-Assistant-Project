using ClassroomControl.Wpf.Models;
using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ClassroomControl.Wpf.Services
{
    public sealed class TeacherProtocolClient
    {
        public async Task<string> FetchHandshakeNameAsync(string ipAddress, CancellationToken cancellationToken)
        {
            using (var client = await ConnectAsync(ipAddress, TeacherConfiguration.CommandPort, cancellationToken).ConfigureAwait(false))
            using (var stream = client.GetStream())
            {
                var pingPayload = Encoding.UTF8.GetBytes("PING\n");
                await stream.WriteAsync(pingPayload, 0, pingPayload.Length, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);

                var buffer = new byte[256];
                var count = await ReadWithTimeoutAsync(stream, buffer, cancellationToken).ConfigureAwait(false);
                if (count <= 0)
                {
                    throw new IOException("학생 프로그램과 핸드셰이크에 실패했습니다.");
                }

                var response = Encoding.UTF8.GetString(buffer, 0, count).Trim();
                const string pongPrefix = "PONG:";
                if (response.StartsWith(pongPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    return response.Substring(pongPrefix.Length).Trim();
                }

                if (string.Equals(response, "ERR:UNKNOWN_COMMAND", StringComparison.OrdinalIgnoreCase))
                {
                    return await FetchLegacyHandshakeNameAsync(ipAddress, cancellationToken).ConfigureAwait(false);
                }

                return response;
            }
        }

        public async Task<string> SendCommandAsync(StudentRecord student, string command, CancellationToken cancellationToken)
        {
            using (var client = await ConnectAsync(student.IpAddress, TeacherConfiguration.CommandPort, cancellationToken).ConfigureAwait(false))
            using (var stream = client.GetStream())
            {
                var payload = Encoding.UTF8.GetBytes(command.EndsWith("\n", StringComparison.Ordinal) ? command : command + "\n");
                await stream.WriteAsync(payload, 0, payload.Length, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);

                var buffer = new byte[256];
                var count = await ReadWithTimeoutAsync(stream, buffer, cancellationToken).ConfigureAwait(false);
                if (count <= 0)
                {
                    throw new IOException("학생 프로그램 응답이 없습니다.");
                }

                return Encoding.UTF8.GetString(buffer, 0, count).Trim();
            }
        }

        public async Task<string[]> FetchBlockedProcessesAsync(StudentRecord student, CancellationToken cancellationToken)
        {
            var response = await SendCommandAsync(student, "GET_BLOCKED_PROCESSES", cancellationToken).ConfigureAwait(false);
            const string prefix = "OK:BLOCKED:";
            if (!response.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("학생 PC의 제한 목록을 가져오지 못했습니다: " + response);
            }

            var encodedItems = response.Substring(prefix.Length);
            if (string.IsNullOrWhiteSpace(encodedItems))
            {
                return Array.Empty<string>();
            }

            var parts = encodedItems.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            var results = new string[parts.Length];
            for (var index = 0; index < parts.Length; index++)
            {
                results[index] = DecodeBase64(parts[index]);
            }

            return results;
        }

        public Task<string> AddBlockedProcessAsync(StudentRecord student, string processName, CancellationToken cancellationToken)
        {
            return SendCommandAsync(student, "ADD_BLOCKED_PROCESS:" + EncodeBase64(processName), cancellationToken);
        }

        public Task<string> RemoveBlockedProcessAsync(StudentRecord student, string processName, CancellationToken cancellationToken)
        {
            return SendCommandAsync(student, "REMOVE_BLOCKED_PROCESS:" + EncodeBase64(processName), cancellationToken);
        }

        public Task<string> OpenUrlAsync(StudentRecord student, string url, CancellationToken cancellationToken)
        {
            return SendCommandAsync(student, "OPEN_URL:" + EncodeBase64(url), cancellationToken);
        }

        public Task<string> RequestFileSubmitAsync(StudentRecord student, CancellationToken cancellationToken)
        {
            return SendCommandAsync(student, "REQUEST_FILE_SUBMIT", cancellationToken);
        }

        public async Task<string> SendFileAsync(StudentRecord student, string filePath, CancellationToken cancellationToken)
        {
            var fileName = Path.GetFileName(filePath);
            var fileInfo = new FileInfo(filePath);
            using (var client = await ConnectAsync(student.IpAddress, TeacherConfiguration.CommandPort, cancellationToken).ConfigureAwait(false))
            using (var stream = client.GetStream())
            using (var fileStream = File.OpenRead(filePath))
            {
                var header = "RECEIVE_FILE:" + EncodeBase64(fileName) + ":" + fileInfo.Length + "\n";
                var headerBytes = Encoding.UTF8.GetBytes(header);
                await stream.WriteAsync(headerBytes, 0, headerBytes.Length, cancellationToken).ConfigureAwait(false);
                await fileStream.CopyToAsync(stream, 81920, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);

                var buffer = new byte[512];
                var count = await ReadWithTimeoutAsync(stream, buffer, cancellationToken).ConfigureAwait(false);
                if (count <= 0)
                {
                    throw new IOException("파일 전송 후 학생 PC 응답이 없습니다.");
                }

                return Encoding.UTF8.GetString(buffer, 0, count).Trim();
            }
        }

        public async Task<TcpClient> ConnectRemoteAsync(StudentRecord student, CancellationToken cancellationToken)
        {
            return await ConnectAsync(student.IpAddress, TeacherConfiguration.RemoteControlPort, cancellationToken).ConfigureAwait(false);
        }

        public async Task<TcpClient> ConnectScreenShareAsync(StudentRecord student, CancellationToken cancellationToken)
        {
            return await ConnectAsync(student.IpAddress, TeacherConfiguration.ScreenSharePort, cancellationToken).ConfigureAwait(false);
        }

        private static async Task<TcpClient> ConnectAsync(string ipAddress, int port, CancellationToken cancellationToken)
        {
            var client = new TcpClient();
            using (cancellationToken.Register(() => client.Dispose()))
            {
                await client.ConnectAsync(ipAddress, port).ConfigureAwait(false);
            }

            client.NoDelay = true;
            client.ReceiveTimeout = 2500;
            client.SendTimeout = 2500;
            return client;
        }

        private static async Task<string> FetchLegacyHandshakeNameAsync(string ipAddress, CancellationToken cancellationToken)
        {
            using (var client = await ConnectAsync(ipAddress, TeacherConfiguration.CommandPort, cancellationToken).ConfigureAwait(false))
            using (var stream = client.GetStream())
            {
                var buffer = new byte[256];
                var count = await ReadWithTimeoutAsync(stream, buffer, cancellationToken).ConfigureAwait(false);
                if (count <= 0)
                {
                    throw new IOException("Timed out while waiting for legacy student handshake.");
                }

                return Encoding.UTF8.GetString(buffer, 0, count).Trim();
            }
        }

        private static async Task<int> ReadWithTimeoutAsync(NetworkStream stream, byte[] buffer, CancellationToken cancellationToken)
        {
            var readTask = stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);
            var timeoutTask = Task.Delay(2500, cancellationToken);
            var completedTask = await Task.WhenAny(readTask, timeoutTask).ConfigureAwait(false);
            if (completedTask == timeoutTask)
            {
                throw new IOException("Timed out while waiting for student response.");
            }

            return await readTask.ConfigureAwait(false);
        }

        private static string EncodeBase64(string value)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? string.Empty));
        }

        private static string DecodeBase64(string value)
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(value));
        }
    }
}
