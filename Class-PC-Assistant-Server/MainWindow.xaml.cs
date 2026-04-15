using ClassroomControl.Wpf.Models;
using ClassroomControl.Wpf.Services;
using ClassroomControl.Wpf.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace ClassroomControl.Wpf
{
    public sealed class MainWindow : Window
    {
        private readonly ObservableCollection<StudentRecord> _students = new ObservableCollection<StudentRecord>();
        private readonly StudentRepository _repository;
        private readonly TeacherProtocolClient _protocolClient = new TeacherProtocolClient();
        private readonly FileSubmissionServer _fileSubmissionServer;
        private readonly DispatcherTimer _statusTimer;
        private readonly DataGrid _studentGrid;
        private readonly TextBlock _summaryTextBlock;
        private readonly TextBox _detailTextBox;
        private readonly Button _lockButton;
        private readonly Button _remoteButton;
        private readonly Button _screenShareButton;
        private CancellationTokenSource _broadcastCancellationTokenSource;
        private TeacherScreenShareSession _screenShareSession;
        private RemoteSessionWindow _remoteSessionWindow;

        public MainWindow()
        {
            Title = "Classroom Control";
            Width = 1320;
            Height = 840;
            MinWidth = 1120;
            MinHeight = 720;

            _repository = new StudentRepository(AppDomain.CurrentDomain.BaseDirectory);
            foreach (var student in _repository.Load())
            {
                _students.Add(student);
            }

            _fileSubmissionServer = new FileSubmissionServer(AppDomain.CurrentDomain.BaseDirectory);
            _fileSubmissionServer.Start();

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(210) });

            var headerStack = new StackPanel { Margin = new Thickness(8) };
            headerStack.Children.Add(new TextBlock { Text = "학생 관리", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(31, 41, 55)), Margin = new Thickness(0, 0, 0, 8) });

            var actionStack = new WrapPanel { Orientation = Orientation.Horizontal };
            actionStack.Children.Add(CreateActionButton("학생 추가", AddStudentButton_OnClick));
            actionStack.Children.Add(CreateActionButton("학생 삭제", DeleteStudentButton_OnClick));
            _lockButton = CreateActionButton("입력 잠금", LockButton_OnClick);
            actionStack.Children.Add(_lockButton);
            _remoteButton = CreateActionButton("원격 제어", RemoteButton_OnClick);
            actionStack.Children.Add(_remoteButton);
            _screenShareButton = CreateActionButton("화면 공유", ScreenShareButton_OnClick);
            actionStack.Children.Add(_screenShareButton);
            actionStack.Children.Add(CreateActionButton("프로그램 제한", ProcessRestrictionButton_OnClick, 112));
            actionStack.Children.Add(CreateActionButton("URL 전송", UrlButton_OnClick));
            actionStack.Children.Add(CreateActionButton("파일 전송", SendFileButton_OnClick));
            actionStack.Children.Add(CreateActionButton("파일 제출", RequestFileSubmitButton_OnClick));
            actionStack.Children.Add(CreateActionButton("PC 종료", ShutdownButton_OnClick));
            actionStack.Children.Add(CreateActionButton("PC 재시작", RestartButton_OnClick, 96));
            headerStack.Children.Add(actionStack);

            _summaryTextBlock = new TextBlock { Margin = new Thickness(0, 8, 0, 0), FontSize = 14 };
            headerStack.Children.Add(_summaryTextBlock);
            root.Children.Add(headerStack);

            _studentGrid = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                IsReadOnly = true,
                SelectionMode = DataGridSelectionMode.Extended,
                SelectionUnit = DataGridSelectionUnit.FullRow,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                RowBackground = Brushes.White,
                AlternatingRowBackground = new SolidColorBrush(Color.FromRgb(249, 250, 251)),
                HeadersVisibility = DataGridHeadersVisibility.Column,
                ItemsSource = _students,
                Margin = new Thickness(8, 0, 8, 8)
            };
            _studentGrid.Columns.Add(new DataGridTextColumn { Header = "학생", Binding = new System.Windows.Data.Binding(nameof(StudentRecord.StudentName)), Width = new DataGridLength(2, DataGridLengthUnitType.Star) });
            _studentGrid.Columns.Add(new DataGridTextColumn { Header = "IP", Binding = new System.Windows.Data.Binding(nameof(StudentRecord.IpAddress)), Width = new DataGridLength(2, DataGridLengthUnitType.Star) });
            _studentGrid.Columns.Add(new DataGridTextColumn { Header = "호스트", Binding = new System.Windows.Data.Binding(nameof(StudentRecord.HostName)), Width = new DataGridLength(2, DataGridLengthUnitType.Star) });
            _studentGrid.Columns.Add(new DataGridTextColumn { Header = "연결 상태", Binding = new System.Windows.Data.Binding(nameof(StudentRecord.Status)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            _studentGrid.Columns.Add(new DataGridTextColumn { Header = "제어 상태", Binding = new System.Windows.Data.Binding(nameof(StudentRecord.ControlState)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            _studentGrid.SelectionChanged += StudentGrid_OnSelectionChanged;
            Grid.SetRow(_studentGrid, 1);
            root.Children.Add(_studentGrid);

            var detailPanel = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(250, 251, 253)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(224, 229, 236)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16),
                Margin = new Thickness(8)
            };
            Grid.SetRow(detailPanel, 2);
            var detailGrid = new Grid();
            detailGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            detailGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            detailGrid.Children.Add(new TextBlock { Text = "학생 정보", FontSize = 16, FontWeight = FontWeights.SemiBold });
            _detailTextBox = new TextBox
            {
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                FontSize = 14,
                Margin = new Thickness(0, 10, 0, 0)
            };
            Grid.SetRow(_detailTextBox, 1);
            detailGrid.Children.Add(_detailTextBox);
            detailPanel.Child = detailGrid;
            root.Children.Add(detailPanel);

            Content = root;

            _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _statusTimer.Tick += async (_, __) => await RefreshStatusesAsync();
            Loaded += async (_, __) =>
            {
                UpdateSummary();
                UpdateSelectionUi();
                await RefreshStatusesAsync();
                _statusTimer.Start();
            };
            Closing += (_, __) =>
            {
                _broadcastCancellationTokenSource?.Cancel();
                _screenShareSession?.Dispose();
                _fileSubmissionServer.Dispose();
                _statusTimer.Stop();
            };
        }

        private IReadOnlyList<StudentRecord> SelectedStudents => _studentGrid.SelectedItems.Cast<StudentRecord>().ToList();

        private static Button CreateActionButton(string title, RoutedEventHandler onClick, double width = 88)
        {
            var button = new Button { Width = width, Height = 38, Content = title, Margin = new Thickness(0, 0, 8, 8) };
            button.Click += onClick;
            return button;
        }

        private async Task RefreshStatusesAsync()
        {
            foreach (var student in _students)
            {
                try
                {
                    var hostName = await _protocolClient.FetchHandshakeNameAsync(student.IpAddress, CancellationToken.None);
                    student.HostName = string.IsNullOrWhiteSpace(hostName) ? "Student-Agent" : hostName;
                    student.Status = "온라인";
                }
                catch
                {
                    student.Status = "오프라인";
                    student.RemoteActive = false;
                    student.BroadcastActive = false;
                    student.InputLocked = false;
                }

                student.RefreshControlState();
            }

            SaveStudents();
            UpdateSelectionUi();
        }

        private void UpdateSummary()
        {
            var onlineCount = _students.Count(student => student.Status == "온라인");
            _summaryTextBlock.Text = $"총 학생: {_students.Count}명 | 온라인: {onlineCount}명 | 선택: {SelectedStudents.Count}명 | 제출 저장 위치: {Path.Combine(AppDomain.CurrentDomain.BaseDirectory, TeacherConfiguration.SubmittedFilesFolderName)}";
        }

        private void UpdateSelectionUi()
        {
            var selected = SelectedStudents;
            UpdateSummary();
            if (selected.Count == 0)
            {
                _detailTextBox.Text = "학생을 선택하면 IP, 연결 상태, 제어 상태를 확인할 수 있습니다.";
            }
            else if (selected.Count == 1)
            {
                var student = selected[0];
                _detailTextBox.Text =
                    $"선택 학생: {student.StudentName}{Environment.NewLine}" +
                    $"호스트명: {student.HostName}{Environment.NewLine}" +
                    $"IP 주소: {student.IpAddress}{Environment.NewLine}" +
                    $"연결 상태: {student.Status}{Environment.NewLine}" +
                    $"제어 상태: {student.ControlState}";
            }
            else
            {
                _detailTextBox.Text = $"{selected.Count}명의 학생이 선택되었습니다.{Environment.NewLine}" +
                                     string.Join(Environment.NewLine, selected.Select(student => $"{student.StudentName} | {student.IpAddress} | {student.Status} | {student.ControlState}"));
            }

            _lockButton.Content = selected.Count > 0 && selected.All(student => student.InputLocked) ? "잠금 해제" : "입력 잠금";
            _remoteButton.Content = selected.Count == 1 && selected[0].RemoteActive ? "원격 해제" : "원격 제어";
            _screenShareButton.Content = selected.Count > 0 && selected.All(student => student.BroadcastActive) ? "공유 중단" : "화면 공유";
        }

        private void SaveStudents()
        {
            _repository.Save(_students);
            UpdateSummary();
        }

        private bool EnsureSelectedStudentsOnline(IReadOnlyList<StudentRecord> selected, string actionTitle)
        {
            var offlineStudents = selected.Where(student => student.Status != "온라인").Select(student => student.StudentName).ToList();
            if (offlineStudents.Count == 0)
            {
                return true;
            }

            MessageBox.Show(this, $"{actionTitle} 작업은 온라인 학생에게만 보낼 수 있습니다.{Environment.NewLine}{string.Join(", ", offlineStudents)}", "오프라인 학생 포함", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        private async void AddStudentButton_OnClick(object sender, RoutedEventArgs e)
        {
            var dialog = new AddStudentWindow { Owner = this };
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            if (_students.Any(student => student.StudentName.Equals(dialog.StudentName, StringComparison.OrdinalIgnoreCase) || student.IpAddress.Equals(dialog.IpAddress, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(this, "이미 같은 학생 이름 또는 IP 주소가 등록되어 있습니다.", "중복 학생", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var hostName = await _protocolClient.FetchHandshakeNameAsync(dialog.IpAddress, CancellationToken.None);
                var student = new StudentRecord
                {
                    DeviceId = Guid.NewGuid().ToString("N"),
                    StudentName = dialog.StudentName,
                    HostName = string.IsNullOrWhiteSpace(hostName) ? "Student-Agent" : hostName,
                    IpAddress = dialog.IpAddress,
                    Status = "온라인"
                };
                student.RefreshControlState();
                _students.Add(student);
                SaveStudents();
                _studentGrid.SelectedItem = student;
                UpdateSelectionUi();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "학생 추가 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void DeleteStudentButton_OnClick(object sender, RoutedEventArgs e)
        {
            var selected = SelectedStudents;
            if (selected.Count == 0)
            {
                MessageBox.Show(this, "학생을 먼저 선택하세요.", "학생 선택 필요", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (MessageBox.Show(this, $"선택한 {selected.Count}명의 학생을 삭제하시겠습니까?", "학생 삭제 확인", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }
            foreach (var student in selected)
            {
                _students.Remove(student);
            }
            SaveStudents();
            UpdateSelectionUi();
        }

        private async void LockButton_OnClick(object sender, RoutedEventArgs e)
        {
            var selected = SelectedStudents;
            if (selected.Count == 0)
            {
                MessageBox.Show(this, "학생을 먼저 선택하세요.", "학생 선택 필요", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!EnsureSelectedStudentsOnline(selected, "입력 잠금")) return;

            var shouldUnlock = selected.All(student => student.InputLocked);
            foreach (var student in selected)
            {
                try
                {
                    await _protocolClient.SendCommandAsync(student, shouldUnlock ? "UNLOCK_INPUT" : "LOCK_INPUT", CancellationToken.None);
                    student.InputLocked = !shouldUnlock;
                    student.RemoteActive = false;
                    student.BroadcastActive = false;
                    student.RefreshControlState();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, $"{student.StudentName}: {ex.Message}", shouldUnlock ? "잠금 해제 실패" : "입력 잠금 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }

            SaveStudents();
            UpdateSelectionUi();
        }

        private async void RemoteButton_OnClick(object sender, RoutedEventArgs e)
        {
            var selected = SelectedStudents;
            if (selected.Count != 1)
            {
                MessageBox.Show(this, "원격 제어는 학생 1명만 선택했을 때 사용할 수 있습니다.", "학생 선택 필요", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var student = selected[0];
            if (student.RemoteActive && _remoteSessionWindow != null)
            {
                _remoteSessionWindow.Close();
                return;
            }

            if (!EnsureSelectedStudentsOnline(selected, "원격 제어")) return;

            try
            {
                await _protocolClient.SendCommandAsync(student, "START_REMOTE_CONTROL", CancellationToken.None);
                student.RemoteActive = true;
                student.BroadcastActive = false;
                student.InputLocked = false;
                student.RefreshControlState();
                SaveStudents();
                UpdateSelectionUi();

                _remoteSessionWindow = new RemoteSessionWindow(student, _protocolClient) { Owner = this };
                _remoteSessionWindow.Closed += (_, __) =>
                {
                    student.RemoteActive = false;
                    student.RefreshControlState();
                    SaveStudents();
                    UpdateSelectionUi();
                    _remoteSessionWindow = null;
                };
                _remoteSessionWindow.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "원격 제어 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async void ScreenShareButton_OnClick(object sender, RoutedEventArgs e)
        {
            var selected = SelectedStudents;
            if (selected.Count == 0)
            {
                MessageBox.Show(this, "화면 공유할 학생을 먼저 선택하세요.", "학생 선택 필요", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (selected.All(student => student.BroadcastActive))
            {
                StopScreenShare(selected);
                return;
            }

            if (!EnsureSelectedStudentsOnline(selected, "화면 공유")) return;

            ScreenShareSource selectedSource;
            var sourceWindow = new ShareSourceSelectionWindow { Owner = this };
            if (sourceWindow.ShowDialog() != true) return;

            if (sourceWindow.SelectedKind == ScreenShareSourceKind.Window)
            {
                var windows = WindowShareEnumerator.GetShareableWindows();
                if (windows.Count == 0)
                {
                    MessageBox.Show(this, "공유할 수 있는 창을 찾지 못했습니다.", "창 공유", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var windowSelectionWindow = new WindowSelectionWindow(windows) { Owner = this };
                if (windowSelectionWindow.ShowDialog() != true) return;
                selectedSource = ScreenShareSource.FromWindow(windowSelectionWindow.SelectedWindow);
            }
            else
            {
                var screens = Forms.Screen.AllScreens;
                Forms.Screen selectedScreen = screens[0];
                if (screens.Length > 1)
                {
                    var monitorWindow = new MonitorSelectionWindow(screens) { Owner = this };
                    if (monitorWindow.ShowDialog() != true) return;
                    selectedScreen = monitorWindow.SelectedScreen;
                }

                selectedSource = ScreenShareSource.FromMonitor(selectedScreen);
            }

            try
            {
                foreach (var student in selected)
                {
                    await _protocolClient.SendCommandAsync(student, "START_SCREEN_SHARE", CancellationToken.None);
                    student.BroadcastActive = true;
                    student.RemoteActive = false;
                    student.InputLocked = false;
                    student.RefreshControlState();
                }

                _broadcastCancellationTokenSource?.Cancel();
                _screenShareSession?.Dispose();
                _broadcastCancellationTokenSource = new CancellationTokenSource();
                _screenShareSession = new TeacherScreenShareSession(_protocolClient);
                _ = Task.Run(() => _screenShareSession.StartAsync(selected, selectedSource, _broadcastCancellationTokenSource.Token));

                SaveStudents();
                UpdateSelectionUi();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "화면 공유 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void ProcessRestrictionButton_OnClick(object sender, RoutedEventArgs e)
        {
            var selected = SelectedStudents;
            if (selected.Count != 1)
            {
                MessageBox.Show(this, "프로그램 제한 목록 관리는 학생 1명만 선택했을 때 사용할 수 있습니다.", "학생 선택 필요", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!EnsureSelectedStudentsOnline(selected, "프로그램 제한")) return;
            new ProcessRestrictionWindow(selected[0], _protocolClient) { Owner = this }.ShowDialog();
        }

        private async void UrlButton_OnClick(object sender, RoutedEventArgs e)
        {
            var selected = SelectedStudents;
            if (selected.Count == 0)
            {
                MessageBox.Show(this, "URL을 보낼 학생을 선택하세요.", "학생 선택 필요", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!EnsureSelectedStudentsOnline(selected, "URL 전송")) return;
            var dialog = new TextInputWindow("URL 전송", "학생 PC에서 열 URL을 입력하세요.", "https://") { Owner = this };
            if (dialog.ShowDialog() != true) return;

            foreach (var student in selected)
            {
                try
                {
                    await _protocolClient.OpenUrlAsync(student, dialog.Value, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, $"{student.StudentName}: {ex.Message}", "URL 전송 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private async void SendFileButton_OnClick(object sender, RoutedEventArgs e)
        {
            var selected = SelectedStudents;
            if (selected.Count == 0)
            {
                MessageBox.Show(this, "파일을 보낼 학생을 선택하세요.", "학생 선택 필요", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!EnsureSelectedStudentsOnline(selected, "파일 전송")) return;
            using (var dialog = new Forms.OpenFileDialog())
            {
                dialog.Title = "학생에게 전송할 파일 선택";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog() != Forms.DialogResult.OK) return;

                foreach (var student in selected)
                {
                    try
                    {
                        await _protocolClient.SendFileAsync(student, dialog.FileName, CancellationToken.None);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, $"{student.StudentName}: {ex.Message}", "파일 전송 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
        }

        private async void RequestFileSubmitButton_OnClick(object sender, RoutedEventArgs e)
        {
            var selected = SelectedStudents;
            if (selected.Count == 0)
            {
                MessageBox.Show(this, "파일 제출을 요청할 학생을 선택하세요.", "학생 선택 필요", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!EnsureSelectedStudentsOnline(selected, "파일 제출")) return;
            foreach (var student in selected)
            {
                try
                {
                    await _protocolClient.RequestFileSubmitAsync(student, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, $"{student.StudentName}: {ex.Message}", "파일 제출 요청 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private async void ShutdownButton_OnClick(object sender, RoutedEventArgs e)
        {
            await ExecutePowerCommandAsync("SHUTDOWN_PC", "PC 종료");
        }

        private async void RestartButton_OnClick(object sender, RoutedEventArgs e)
        {
            await ExecutePowerCommandAsync("RESTART_PC", "PC 재시작");
        }

        private async Task ExecutePowerCommandAsync(string command, string title)
        {
            var selected = SelectedStudents;
            if (selected.Count == 0)
            {
                MessageBox.Show(this, "학생을 먼저 선택하세요.", "학생 선택 필요", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!EnsureSelectedStudentsOnline(selected, title)) return;

            foreach (var student in selected)
            {
                try
                {
                    await _protocolClient.SendCommandAsync(student, command, CancellationToken.None);
                    student.Status = title == "PC 종료" ? "종료 중" : "재시작 중";
                    student.InputLocked = false;
                    student.RemoteActive = false;
                    student.BroadcastActive = false;
                    student.RefreshControlState();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, $"{student.StudentName}: {ex.Message}", $"{title} 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }

            SaveStudents();
            UpdateSelectionUi();
        }

        private void StopScreenShare(IEnumerable<StudentRecord> students)
        {
            _broadcastCancellationTokenSource?.Cancel();
            _broadcastCancellationTokenSource = null;
            _screenShareSession?.Dispose();
            _screenShareSession = null;

            foreach (var student in students)
            {
                _ = _protocolClient.SendCommandAsync(student, "STOP_SCREEN_SHARE", CancellationToken.None);
                student.BroadcastActive = false;
                student.RefreshControlState();
            }

            SaveStudents();
            UpdateSelectionUi();
        }

        private void StudentGrid_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateSelectionUi();
        }
    }
}
