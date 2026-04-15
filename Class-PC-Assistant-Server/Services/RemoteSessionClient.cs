using ClassroomControl.Wpf.Models;
using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace ClassroomControl.Wpf.Services
{
    public sealed class RemoteFrameReceivedEventArgs : EventArgs
    {
        public RemoteFrameReceivedEventArgs(byte[] frameBytes, int frameLeft, int frameTop, int frameWidth, int frameHeight)
        {
            FrameBytes = frameBytes;
            FrameLeft = frameLeft;
            FrameTop = frameTop;
            FrameWidth = frameWidth;
            FrameHeight = frameHeight;
        }

        public byte[] FrameBytes { get; }
        public int FrameLeft { get; }
        public int FrameTop { get; }
        public int FrameWidth { get; }
        public int FrameHeight { get; }
    }

    public sealed class RemoteSessionClient : IDisposable
    {
        private readonly TeacherProtocolClient _protocolClient;
        private TcpClient _remoteClient;
        private NetworkStream _stream;

        public RemoteSessionClient(TeacherProtocolClient protocolClient)
        {
            _protocolClient = protocolClient;
        }

        public event EventHandler<RemoteFrameReceivedEventArgs> FrameReceived;

        public async Task StartAsync(StudentRecord student, CancellationToken cancellationToken)
        {
            _remoteClient = await _protocolClient.ConnectRemoteAsync(student, cancellationToken).ConfigureAwait(false);
            _stream = _remoteClient.GetStream();

            while (!cancellationToken.IsCancellationRequested)
            {
                var sizeBytes = await ReceiveExactAsync(4, cancellationToken).ConfigureAwait(false);
                var payloadSize = BitConverter.ToInt32(sizeBytes, 0);
                if (payloadSize <= 0 || payloadSize > 50 * 1024 * 1024)
                {
                    throw new InvalidDataException("원격 프레임 크기가 올바르지 않습니다.");
                }

                var frameLeft = BitConverter.ToInt32(await ReceiveExactAsync(4, cancellationToken).ConfigureAwait(false), 0);
                var frameTop = BitConverter.ToInt32(await ReceiveExactAsync(4, cancellationToken).ConfigureAwait(false), 0);
                var frameWidth = BitConverter.ToInt32(await ReceiveExactAsync(4, cancellationToken).ConfigureAwait(false), 0);
                var frameHeight = BitConverter.ToInt32(await ReceiveExactAsync(4, cancellationToken).ConfigureAwait(false), 0);
                var payload = await ReceiveExactAsync(payloadSize, cancellationToken).ConfigureAwait(false);
                FrameReceived?.Invoke(this, new RemoteFrameReceivedEventArgs(payload, frameLeft, frameTop, frameWidth, frameHeight));
            }
        }

        public async Task SendCommandAsync(string command, CancellationToken cancellationToken)
        {
            if (_stream == null)
            {
                return;
            }

            var payload = System.Text.Encoding.ASCII.GetBytes(command.EndsWith("\n", StringComparison.Ordinal) ? command : command + "\n");
            await _stream.WriteAsync(payload, 0, payload.Length, cancellationToken).ConfigureAwait(false);
            await _stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        private async Task<byte[]> ReceiveExactAsync(int size, CancellationToken cancellationToken)
        {
            var buffer = new byte[size];
            var offset = 0;
            while (offset < size)
            {
                var read = await _stream.ReadAsync(buffer, offset, size - offset, cancellationToken).ConfigureAwait(false);
                if (read <= 0)
                {
                    throw new IOException("원격 세션이 종료되었습니다.");
                }

                offset += read;
            }

            return buffer;
        }

        public void Dispose()
        {
            try { _stream?.Dispose(); } catch { }
            try { _remoteClient?.Close(); } catch { }
            _stream = null;
            _remoteClient = null;
        }
    }
}
