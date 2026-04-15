using System.Windows;
using System.Windows.Controls;

namespace ClassroomControl.Wpf.Views
{
    public sealed class AddStudentWindow : Window
    {
        private readonly TextBox _studentNameTextBox;
        private readonly TextBox _ipAddressTextBox;

        public AddStudentWindow()
        {
            Title = "학생 추가";
            Width = 360;
            Height = 220;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var grid = new Grid { Margin = new Thickness(16) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            grid.Children.Add(new TextBlock { Text = "학생 이름" });
            _studentNameTextBox = new TextBox { Height = 32, Margin = new Thickness(0, 6, 0, 12), VerticalContentAlignment = VerticalAlignment.Center };
            Grid.SetRow(_studentNameTextBox, 1);
            grid.Children.Add(_studentNameTextBox);

            var ipLabel = new TextBlock { Text = "IP 주소" };
            Grid.SetRow(ipLabel, 2);
            grid.Children.Add(ipLabel);

            _ipAddressTextBox = new TextBox { Height = 32, Margin = new Thickness(0, 6, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
            Grid.SetRow(_ipAddressTextBox, 3);
            grid.Children.Add(_ipAddressTextBox);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            actions.Children.Add(new Button { Width = 82, Height = 34, Content = "취소", IsCancel = true, Margin = new Thickness(0, 0, 8, 0) });
            var confirmButton = new Button { Width = 82, Height = 34, Content = "추가", IsDefault = true };
            confirmButton.Click += ConfirmButton_OnClick;
            actions.Children.Add(confirmButton);
            Grid.SetRow(actions, 5);
            grid.Children.Add(actions);

            Content = grid;
        }

        public string StudentName => _studentNameTextBox.Text.Trim();
        public string IpAddress => _ipAddressTextBox.Text.Trim();

        private void ConfirmButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(StudentName) || string.IsNullOrWhiteSpace(IpAddress))
            {
                MessageBox.Show(this, "학생 이름과 IP 주소를 모두 입력하세요.", "입력 필요", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            DialogResult = true;
        }
    }
}
