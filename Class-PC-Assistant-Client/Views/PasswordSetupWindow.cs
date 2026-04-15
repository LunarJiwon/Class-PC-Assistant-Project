using ClassroomControl.Student.Wpf.Services;
using System.Windows;
using System.Windows.Controls;

namespace ClassroomControl.Student.Wpf.Views
{
    public sealed class PasswordSetupWindow : Window
    {
        private readonly PasswordBox _passwordBox;
        private readonly PasswordBox _confirmPasswordBox;

        public PasswordSetupWindow()
        {
            Title = "프로그램 종료 비밀번호 설정";
            Width = 390;
            Height = 230;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;

            var grid = new Grid { Margin = new Thickness(18) };
            for (var index = 0; index < 6; index++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            grid.Children.Add(new TextBlock { Text = "학생용 프로그램 종료에 사용할 비밀번호를 설정하세요." });

            var passwordLabel = new TextBlock { Text = "비밀번호", Margin = new Thickness(0, 12, 0, 0) };
            Grid.SetRow(passwordLabel, 1);
            grid.Children.Add(passwordLabel);

            _passwordBox = new PasswordBox { Height = 32, Margin = new Thickness(0, 6, 0, 0) };
            Grid.SetRow(_passwordBox, 2);
            grid.Children.Add(_passwordBox);

            var confirmLabel = new TextBlock { Text = "비밀번호 확인", Margin = new Thickness(0, 12, 0, 0) };
            Grid.SetRow(confirmLabel, 3);
            grid.Children.Add(confirmLabel);

            _confirmPasswordBox = new PasswordBox { Height = 32, Margin = new Thickness(0, 6, 0, 0) };
            Grid.SetRow(_confirmPasswordBox, 4);
            grid.Children.Add(_confirmPasswordBox);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            var confirmButton = new Button { Content = "설정", Width = 84, Height = 32, IsDefault = true };
            confirmButton.Click += ConfirmButton_OnClick;
            actions.Children.Add(confirmButton);
            Grid.SetRow(actions, 7);
            grid.Children.Add(actions);

            Content = grid;
            Loaded += (_, __) => _passwordBox.Focus();
        }

        private void ConfirmButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_passwordBox.Password))
            {
                MessageBox.Show(this, "비밀번호를 입력하세요.", "비밀번호 설정", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (_passwordBox.Password != _confirmPasswordBox.Password)
            {
                MessageBox.Show(this, "비밀번호가 일치하지 않습니다.", "비밀번호 설정", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            StudentPasswordStore.SetPassword(_passwordBox.Password);
            DialogResult = true;
        }
    }
}
