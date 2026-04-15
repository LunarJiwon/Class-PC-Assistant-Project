using System.Windows;
using System.Windows.Controls;

namespace ClassroomControl.Wpf.Views
{
    public sealed class TextInputWindow : Window
    {
        private readonly TextBox _textBox;

        public TextInputWindow(string title, string label, string initialValue = "")
        {
            Title = title;
            Width = 420;
            Height = 180;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var grid = new Grid { Margin = new Thickness(16) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.Children.Add(new TextBlock { Text = label });

            _textBox = new TextBox { Height = 32, Text = initialValue, Margin = new Thickness(0, 8, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
            Grid.SetRow(_textBox, 1);
            grid.Children.Add(_textBox);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            actions.Children.Add(new Button { Width = 82, Height = 34, Content = "취소", IsCancel = true, Margin = new Thickness(0, 0, 8, 0) });
            var confirmButton = new Button { Width = 82, Height = 34, Content = "확인", IsDefault = true };
            confirmButton.Click += ConfirmButton_OnClick;
            actions.Children.Add(confirmButton);
            Grid.SetRow(actions, 3);
            grid.Children.Add(actions);

            Content = grid;
            Loaded += (_, __) =>
            {
                _textBox.Focus();
                _textBox.SelectAll();
            };
        }

        public string Value => _textBox.Text.Trim();

        private void ConfirmButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(Value))
            {
                MessageBox.Show(this, "값을 입력하세요.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            DialogResult = true;
        }
    }
}
