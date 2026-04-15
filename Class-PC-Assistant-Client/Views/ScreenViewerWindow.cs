using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace ClassroomControl.Student.Wpf.Views
{
    public sealed class ScreenViewerWindow : Window
    {
        private readonly Image _image;

        public ScreenViewerWindow()
        {
            var bounds = Forms.SystemInformation.VirtualScreen;
            Left = bounds.Left;
            Top = bounds.Top;
            Width = bounds.Width;
            Height = bounds.Height;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Background = Brushes.Black;
            _image = new Image { Stretch = Stretch.Uniform };
            Content = _image;
        }

        public void UpdateFrame(byte[] frameBytes)
        {
            using (var stream = new MemoryStream(frameBytes))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                _image.Source = bitmap;
            }
        }
    }
}
