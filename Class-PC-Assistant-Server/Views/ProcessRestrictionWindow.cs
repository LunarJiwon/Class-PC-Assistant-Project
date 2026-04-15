using ClassroomControl.Wpf.Models;
using ClassroomControl.Wpf.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace ClassroomControl.Wpf.Views
{
    public sealed class ProcessRestrictionWindow : Window
    {
        private readonly StudentRecord _student;
        private readonly TeacherProtocolClient _protocolClient;
        private readonly ObservableCollection<string> _blockedProcesses = new ObservableCollection<string>();
        private readonly ListBox _processListBox;

        public ProcessRestrictionWindow(StudentRecord student, TeacherProtocolClient protocolClient)
        {
            _student = student;
            _protocolClient = protocolClient;

            Title = "프로그램 제한 - " + student.StudentName;
            Width = 420;
            Height = 420;
            MinWidth = 360;
            MinHeight = 320;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            root.Children.Add(new TextBlock { Text = "제한된 프로세스명" });

            _processListBox = new ListBox { ItemsSource = _blockedProcesses, Margin = new Thickness(0, 8, 0, 12) };
            Grid.SetRow(_processListBox, 1);
            root.Children.Add(_processListBox);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var addButton = new Button { Width = 82, Height = 34, Content = "추가", Margin = new Thickness(0, 0, 8, 0) };
            addButton.Click += AddButton_OnClick;
            actions.Children.Add(addButton);
            var removeButton = new Button { Width = 82, Height = 34, Content = "해제", Margin = new Thickness(0, 0, 8, 0) };
            removeButton.Click += RemoveButton_OnClick;
            actions.Children.Add(removeButton);
            actions.Children.Add(new Button { Width = 82, Height = 34, Content = "닫기", IsCancel = true });
            Grid.SetRow(actions, 2);
            root.Children.Add(actions);

            Content = root;
            Loaded += async (_, __) => await RefreshAsync();
        }

        private async System.Threading.Tasks.Task RefreshAsync()
        {
            var items = await _protocolClient.FetchBlockedProcessesAsync(_student, CancellationToken.None);
            _blockedProcesses.Clear();
            foreach (var item in items.OrderBy(value => value, StringComparer.OrdinalIgnoreCase))
            {
                _blockedProcesses.Add(item);
            }
        }

        private async void AddButton_OnClick(object sender, RoutedEventArgs e)
        {
            var dialog = new TextInputWindow("프로그램 제한 추가", "제한할 프로세스명을 입력하세요. 예: notepad.exe") { Owner = this };
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            await _protocolClient.AddBlockedProcessAsync(_student, dialog.Value, CancellationToken.None);
            await RefreshAsync();
        }

        private async void RemoveButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (_processListBox.SelectedItem is not string processName)
            {
                MessageBox.Show(this, "해제할 프로세스명을 선택하세요.", "프로그램 제한", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            await _protocolClient.RemoveBlockedProcessAsync(_student, processName, CancellationToken.None);
            await RefreshAsync();
        }
    }
}
