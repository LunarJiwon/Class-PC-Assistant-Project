using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace ClassroomControl.Student.Wpf.Views
{
    public sealed class InputLockOverlayWindow : Window
    {
        public InputLockOverlayWindow()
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
            AllowsTransparency = true;
            Background = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0));

            Content = new Grid
            {
                Children =
                {
                    new TextBlock
                    {
                        Text = "입력 잠금",
                        Foreground = Brushes.White,
                        FontSize = 34,
                        FontWeight = FontWeights.Bold,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            };
        }
    }
}
