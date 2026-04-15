#if NET8_0_OR_GREATER
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using WinRT;
using WinRT.Interop;

namespace ClassroomControl.Wpf.Services
{
    public static class WindowsGraphicsCaptureService
    {
        public static bool IsSupported => GraphicsCaptureSession.IsSupported();

        public static async Task<byte[]> CaptureWindowJpegAsync(IntPtr windowHandle, long jpegQuality, CancellationToken cancellationToken)
        {
            if (windowHandle == IntPtr.Zero)
            {
                return Array.Empty<byte>();
            }

            if (!IsSupported)
            {
                return Array.Empty<byte>();
            }

            var item = GraphicsCaptureItemFactory.CreateForWindow(windowHandle);
            if (item == null || item.Size.Width <= 0 || item.Size.Height <= 0)
            {
                return Array.Empty<byte>();
            }

            using (var capture = new WindowCaptureSession(windowHandle, item))
            {
                return await capture.CaptureJpegAsync(jpegQuality, cancellationToken).ConfigureAwait(false);
            }
        }

        public sealed class WindowCaptureSession : IDisposable
        {
            private readonly object _syncRoot = new object();
            private readonly GraphicsCaptureItem _item;
            private readonly IDirect3DDevice _device;
            private readonly Direct3D11CaptureFramePool _framePool;
            private readonly GraphicsCaptureSession _session;
            private TaskCompletionSource<byte[]> _pendingFrameCompletion;
            private long _pendingJpegQuality;
            private bool _disposed;

            public WindowCaptureSession(IntPtr windowHandle)
                : this(windowHandle, GraphicsCaptureItemFactory.CreateForWindow(windowHandle))
            {
            }

            internal WindowCaptureSession(IntPtr windowHandle, GraphicsCaptureItem item)
            {
                WindowHandle = windowHandle;
                _item = item;
                _device = Direct3D11DeviceFactory.CreateDevice();
                _framePool = Direct3D11CaptureFramePool.CreateFreeThreaded(
                    _device,
                    DirectXPixelFormat.B8G8R8A8UIntNormalized,
                    2,
                    _item.Size);
                _session = _framePool.CreateCaptureSession(_item);
                try
                {
                    _session.IsBorderRequired = false;
                }
                catch
                {
                    // Windows may force the capture border depending on OS policy/capabilities.
                }

                _framePool.FrameArrived += FramePool_OnFrameArrived;
                _session.StartCapture();
            }

            public IntPtr WindowHandle { get; }

            public async Task<byte[]> CaptureJpegAsync(long jpegQuality, CancellationToken cancellationToken)
            {
                TaskCompletionSource<byte[]> completion;
                lock (_syncRoot)
                {
                    if (_disposed)
                    {
                        return Array.Empty<byte>();
                    }

                    if (_pendingFrameCompletion != null)
                    {
                        completion = _pendingFrameCompletion;
                    }
                    else
                    {
                        completion = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
                        _pendingFrameCompletion = completion;
                        _pendingJpegQuality = jpegQuality;
                    }
                }

                using (cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken)))
                {
                    var timeoutTask = Task.Delay(1000, cancellationToken);
                    var completedTask = await Task.WhenAny(completion.Task, timeoutTask).ConfigureAwait(false);
                    if (completedTask == timeoutTask)
                    {
                        lock (_syncRoot)
                        {
                            if (ReferenceEquals(_pendingFrameCompletion, completion))
                            {
                                _pendingFrameCompletion = null;
                            }
                        }

                        return Array.Empty<byte>();
                    }

                    return await completion.Task.ConfigureAwait(false);
                }
            }

            private async void FramePool_OnFrameArrived(Direct3D11CaptureFramePool sender, object args)
            {
                TaskCompletionSource<byte[]> completion;
                long jpegQuality;
                lock (_syncRoot)
                {
                    completion = _pendingFrameCompletion;
                    jpegQuality = _pendingJpegQuality;
                    _pendingFrameCompletion = null;
                }

                using (var frame = sender.TryGetNextFrame())
                {
                    if (completion == null)
                    {
                        return;
                    }

                    if (frame == null)
                    {
                        completion.TrySetResult(Array.Empty<byte>());
                        return;
                    }

                    try
                    {
                        var bytes = await EncodeSurfaceAsJpegAsync(frame.Surface, jpegQuality).ConfigureAwait(false);
                        completion.TrySetResult(bytes);
                    }
                    catch (Exception ex)
                    {
                        completion.TrySetException(ex);
                    }
                }
            }

            public void Dispose()
            {
                lock (_syncRoot)
                {
                    _disposed = true;
                    _pendingFrameCompletion?.TrySetCanceled();
                    _pendingFrameCompletion = null;
                }

                _session?.Dispose();
                _framePool?.Dispose();
                _device?.Dispose();
            }
        }

        private static async Task<byte[]> EncodeSurfaceAsJpegAsync(IDirect3DSurface surface, long jpegQuality)
        {
            using (var softwareBitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(surface).AsTask().ConfigureAwait(false))
            using (var convertedBitmap = SoftwareBitmap.Convert(softwareBitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore))
            using (var stream = new InMemoryRandomAccessStream())
            {
                var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, stream).AsTask().ConfigureAwait(false);
                encoder.SetSoftwareBitmap(convertedBitmap);
                await encoder.BitmapProperties.SetPropertiesAsync(new[]
                {
                    new System.Collections.Generic.KeyValuePair<string, BitmapTypedValue>(
                        "ImageQuality",
                        new BitmapTypedValue(Math.Max(0.0, Math.Min(1.0, jpegQuality / 100.0)), Windows.Foundation.PropertyType.Single))
                }).AsTask().ConfigureAwait(false);
                await encoder.FlushAsync().AsTask().ConfigureAwait(false);

                stream.Seek(0);
                var bytes = new byte[stream.Size];
                using (var reader = new DataReader(stream.GetInputStreamAt(0)))
                {
                    await reader.LoadAsync((uint)stream.Size).AsTask().ConfigureAwait(false);
                    reader.ReadBytes(bytes);
                }

                return bytes;
            }
        }

        private static class Direct3D11DeviceFactory
        {
            private const uint D3D11CreateDeviceBgraSupport = 0x20;
            private const uint D3D11SdkVersion = 7;
            private static readonly Guid IDXGIDeviceGuid = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");

            public static IDirect3DDevice CreateDevice()
            {
                var result = D3D11CreateDevice(
                    IntPtr.Zero,
                    D3DDriverType.Hardware,
                    IntPtr.Zero,
                    D3D11CreateDeviceBgraSupport,
                    IntPtr.Zero,
                    0,
                    D3D11SdkVersion,
                    out var d3dDevice,
                    out _,
                    out var context);

                if (result < 0)
                {
                    Marshal.ThrowExceptionForHR(result);
                }

                try
                {
                    var dxgiDeviceGuid = IDXGIDeviceGuid;
                    result = Marshal.QueryInterface(d3dDevice, ref dxgiDeviceGuid, out var dxgiDevice);
                    if (result < 0)
                    {
                        Marshal.ThrowExceptionForHR(result);
                    }

                    try
                    {
                        result = CreateDirect3D11DeviceFromDXGIDevice(dxgiDevice, out var graphicsDevice);
                        if (result < 0)
                        {
                            Marshal.ThrowExceptionForHR(result);
                        }

                        return MarshalInterface<IDirect3DDevice>.FromAbi(graphicsDevice);
                    }
                    finally
                    {
                        Marshal.Release(dxgiDevice);
                    }
                }
                finally
                {
                    if (context != IntPtr.Zero)
                    {
                        Marshal.Release(context);
                    }

                    if (d3dDevice != IntPtr.Zero)
                    {
                        Marshal.Release(d3dDevice);
                    }
                }
            }

            [DllImport("d3d11.dll")]
            private static extern int D3D11CreateDevice(
                IntPtr adapter,
                D3DDriverType driverType,
                IntPtr software,
                uint flags,
                IntPtr featureLevels,
                uint featureLevelsCount,
                uint sdkVersion,
                out IntPtr device,
                out int featureLevel,
                out IntPtr immediateContext);

            [DllImport("d3d11.dll")]
            private static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr graphicsDevice);

            private enum D3DDriverType : uint
            {
                Hardware = 1
            }
        }

        private static class GraphicsCaptureItemFactory
        {
            private static readonly Guid GraphicsCaptureItemGuid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");

            public static GraphicsCaptureItem CreateForWindow(IntPtr windowHandle)
            {
                var factoryPointer = GetGraphicsCaptureItemInteropPointer();
                var itemGuid = GraphicsCaptureItemGuid;
                var itemPointer = IntPtr.Zero;
                try
                {
                    var vtable = Marshal.ReadIntPtr(factoryPointer);
                    var createForWindowPointer = Marshal.ReadIntPtr(vtable, IntPtr.Size * 3);
                    var createForWindow = Marshal.GetDelegateForFunctionPointer<CreateForWindowDelegate>(createForWindowPointer);
                    var result = createForWindow(factoryPointer, windowHandle, ref itemGuid, out itemPointer);
                    if (result < 0)
                    {
                        Marshal.ThrowExceptionForHR(result);
                    }

                    var item = GraphicsCaptureItem.FromAbi(itemPointer);
                    itemPointer = IntPtr.Zero;
                    return item;
                }
                finally
                {
                    if (itemPointer != IntPtr.Zero)
                    {
                        Marshal.Release(itemPointer);
                    }
                    if (factoryPointer != IntPtr.Zero)
                    {
                        Marshal.Release(factoryPointer);
                    }
                }
            }

            private static IntPtr GetGraphicsCaptureItemInteropPointer()
            {
                var className = new HString("Windows.Graphics.Capture.GraphicsCaptureItem");
                var interopGuid = GraphicsCaptureItemInteropGuid;
                var result = RoGetActivationFactory(className.Handle, ref interopGuid, out var factoryPointer);
                className.Dispose();
                if (result < 0)
                {
                    Marshal.ThrowExceptionForHR(result);
                }

                return factoryPointer;
            }

            private static readonly Guid GraphicsCaptureItemInteropGuid = new Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");

            [UnmanagedFunctionPointer(CallingConvention.StdCall)]
            private delegate int CreateForWindowDelegate(IntPtr thisPtr, IntPtr window, ref Guid iid, out IntPtr result);

            [DllImport("combase.dll")]
            private static extern int RoGetActivationFactory(IntPtr activatableClassId, ref Guid iid, out IntPtr factory);

            private sealed class HString : IDisposable
            {
                public HString(string value)
                {
                    var result = WindowsCreateString(value, value.Length, out var handle);
                    if (result < 0)
                    {
                        Marshal.ThrowExceptionForHR(result);
                    }

                    Handle = handle;
                }

                public IntPtr Handle { get; private set; }

                public void Dispose()
                {
                    if (Handle != IntPtr.Zero)
                    {
                        WindowsDeleteString(Handle);
                        Handle = IntPtr.Zero;
                    }
                }

                [DllImport("combase.dll", CharSet = CharSet.Unicode)]
                private static extern int WindowsCreateString(string sourceString, int length, out IntPtr hstring);

                [DllImport("combase.dll")]
                private static extern int WindowsDeleteString(IntPtr hstring);
            }
        }
    }
}
#endif
