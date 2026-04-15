using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Forms = System.Windows.Forms;

namespace ClassroomControl.Student.Wpf.Services
{
    public sealed class ScreenCaptureFrame
    {
        public Rectangle Bounds { get; set; }
        public byte[] JpegBytes { get; set; }
    }

    public sealed class ScreenCaptureService
    {
        public ScreenCaptureFrame CaptureDesktopFrame()
        {
            try
            {
                var bounds = Forms.SystemInformation.VirtualScreen;
                using (var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb))
                using (var graphics = Graphics.FromImage(bitmap))
                using (var stream = new MemoryStream())
                {
                    graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bitmap.Size);
                    var encoder = ImageCodecInfo.GetImageEncoders().First(codec => codec.MimeType == "image/jpeg");
                    var parameters = new EncoderParameters(1);
                    parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)StudentConfiguration.RemoteJpegQuality);
                    bitmap.Save(stream, encoder, parameters);
                    return new ScreenCaptureFrame
                    {
                        Bounds = bounds,
                        JpegBytes = stream.ToArray()
                    };
                }
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to capture desktop frame.", ex);
                return new ScreenCaptureFrame
                {
                    Bounds = Rectangle.Empty,
                    JpegBytes = Array.Empty<byte>()
                };
            }
        }
    }
}
