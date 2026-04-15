using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace ClassroomControl.Student.Wpf.Views
{
    public sealed class RemoteBannerWindow : Window
    {
        public RemoteBannerWindow()
        {
            var bounds = Forms.SystemInformation.VirtualScreen;
            Left = bounds.Left;
            Top = bounds.Bottom - 48;
            Width = bounds.Width;
            Height = 48;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            AllowsTransparency = true;
            Background = new SolidColorBrush(Color.FromArgb(225, 17, 24, 39));

            Content = new TextBlock
            {
                Text = "Remote control in progress",
                Foreground = Brushes.White,
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
    }
}
