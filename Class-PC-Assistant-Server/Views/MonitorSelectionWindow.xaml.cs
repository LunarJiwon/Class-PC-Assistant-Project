using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Forms = System.Windows.Forms;

namespace ClassroomControl.Wpf.Views
{
    public sealed class MonitorSelectionWindow : Window
    {
        private readonly IReadOnlyList<Forms.Screen> _screens;
        private readonly ComboBox _monitorComboBox;

        public MonitorSelectionWindow(IReadOnlyList<Forms.Screen> screens)
        {
            _screens = screens;
            Title = "공유할 모니터 선택";
            Width = 420;
            Height = 190;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var grid = new Grid { Margin = new Thickness(18) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            grid.Children.Add(new TextBlock { Text = "화면공유할 모니터를 선택하세요." });

            _monitorComboBox = new ComboBox { Margin = new Thickness(0, 10, 0, 0), Height = 34 };
            for (var index = 0; index < screens.Count; index++)
            {
                var screen = screens[index];
                _monitorComboBox.Items.Add($"모니터 {index + 1} ({screen.Bounds.Width}x{screen.Bounds.Height})");
            }
            _monitorComboBox.SelectedIndex = 0;
            Grid.SetRow(_monitorComboBox, 1);
            grid.Children.Add(_monitorComboBox);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            actions.Children.Add(new Button { Width = 82, Height = 34, Content = "취소", IsCancel = true, Margin = new Thickness(0, 0, 8, 0) });
            var confirmButton = new Button { Width = 82, Height = 34, Content = "확인", IsDefault = true };
            confirmButton.Click += ConfirmButton_OnClick;
            actions.Children.Add(confirmButton);
            Grid.SetRow(actions, 3);
            grid.Children.Add(actions);

            Content = grid;
        }

        public Forms.Screen SelectedScreen => _screens[_monitorComboBox.SelectedIndex];

        private void ConfirmButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_monitorComboBox.SelectedIndex < 0)
            {
                MessageBox.Show(this, "공유할 모니터를 선택해 주세요.", "모니터 선택", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            DialogResult = true;
        }
    }
}
