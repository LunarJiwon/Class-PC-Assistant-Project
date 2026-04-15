using ClassroomControl.Wpf.Services;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace ClassroomControl.Wpf.Views
{
    public sealed class WindowSelectionWindow : Window
    {
        private readonly ListBox _windowListBox;

        public WindowSelectionWindow(IReadOnlyList<WindowShareTarget> windows)
        {
            Title = "Select window to share";
            Width = 560;
            Height = 420;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.CanResize;

            var root = new Grid { Margin = new Thickness(18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            root.Children.Add(new TextBlock
            {
                Text = "Select a window to share.",
                FontSize = 15,
                Margin = new Thickness(0, 0, 0, 12)
            });

            _windowListBox = new ListBox
            {
                DisplayMemberPath = nameof(WindowShareTarget.DisplayName),
                ItemsSource = windows
            };
            if (windows.Count > 0)
            {
                _windowListBox.SelectedIndex = 0;
            }
            _windowListBox.MouseDoubleClick += (_, __) => ConfirmSelection();
            Grid.SetRow(_windowListBox, 1);
            root.Children.Add(_windowListBox);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };
            actions.Children.Add(new Button { Width = 82, Height = 34, Content = "Cancel", IsCancel = true, Margin = new Thickness(0, 0, 8, 0) });
            var confirmButton = new Button { Width = 82, Height = 34, Content = "OK", IsDefault = true };
            confirmButton.Click += (_, __) => ConfirmSelection();
            actions.Children.Add(confirmButton);
            Grid.SetRow(actions, 2);
            root.Children.Add(actions);

            Content = root;
        }

        public WindowShareTarget SelectedWindow => _windowListBox.SelectedItem as WindowShareTarget;

        private void ConfirmSelection()
        {
            if (SelectedWindow == null)
            {
                MessageBox.Show(this, "Select a window first.", "Window share", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            DialogResult = true;
        }
    }
}
