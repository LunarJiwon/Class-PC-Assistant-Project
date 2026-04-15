using System.Windows;
using System.Windows.Controls;

namespace ClassroomControl.Student.Wpf.Views
{
    public sealed class PasswordDialogWindow : Window
    {
        private readonly PasswordBox _passwordBox;

        public PasswordDialogWindow()
        {
            Title = "프로그램 종료";
            Width = 340;
            Height = 180;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var grid = new Grid { Margin = new Thickness(18) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.Children.Add(new TextBlock { Text = "비밀번호를 입력하세요." });
            _passwordBox = new PasswordBox { Height = 32, Margin = new Thickness(0, 10, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(_passwordBox, 1);
            grid.Children.Add(_passwordBox);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            actions.Children.Add(new Button { Content = "취소", Width = 78, Height = 32, IsCancel = true, Margin = new Thickness(0, 0, 8, 0) });
            var confirmButton = new Button { Content = "종료", Width = 78, Height = 32, IsDefault = true };
            confirmButton.Click += ConfirmButtonOnClick;
            actions.Children.Add(confirmButton);
            Grid.SetRow(actions, 3);
            grid.Children.Add(actions);
            Content = grid;
        }

        public string Password => _passwordBox.Password;

        private void ConfirmButtonOnClick(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }
    }
}
