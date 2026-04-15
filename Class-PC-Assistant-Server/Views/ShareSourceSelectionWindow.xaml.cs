using ClassroomControl.Wpf.Services;
using System.Windows;
using System.Windows.Controls;

namespace ClassroomControl.Wpf.Views
{
    public sealed class ShareSourceSelectionWindow : Window
    {
        public ShareSourceSelectionWindow()
        {
            Title = "화면공유 방식 선택";
            Width = 360;
            Height = 180;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            root.Children.Add(new TextBlock
            {
                Text = "화면공유 방식 선택",
                FontSize = 15,
                Margin = new Thickness(0, 0, 0, 14)
            });

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var monitorButton = new Button { Width = 100, Height = 34, Content = "모니터", Margin = new Thickness(0, 0, 8, 0) };
            monitorButton.Click += (_, __) =>
            {
                SelectedKind = ScreenShareSourceKind.Monitor;
                DialogResult = true;
            };
            buttons.Children.Add(monitorButton);

            var windowButton = new Button { Width = 100, Height = 34, Content = "프로그램", Margin = new Thickness(0, 0, 8, 0) };
            windowButton.Click += (_, __) =>
            {
                SelectedKind = ScreenShareSourceKind.Window;
                DialogResult = true;
            };
            buttons.Children.Add(windowButton);

            buttons.Children.Add(new Button { Width = 82, Height = 34, Content = "취소", IsCancel = true });
            Grid.SetRow(buttons, 2);
            root.Children.Add(buttons);

            Content = root;
        }

        public ScreenShareSourceKind SelectedKind { get; private set; } = ScreenShareSourceKind.Monitor;
    }
}
