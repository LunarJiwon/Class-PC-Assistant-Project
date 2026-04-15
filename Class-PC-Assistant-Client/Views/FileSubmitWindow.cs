using ClassroomControl.Student.Wpf.Services;
using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Forms = System.Windows.Forms;

namespace ClassroomControl.Student.Wpf.Views
{
    public sealed class FileSubmitWindow : Window
    {
        private readonly string _teacherIpAddress;
        private readonly TextBox _filePathTextBox;
        private readonly Button _submitButton, _cancelButton;

        public FileSubmitWindow(string teacherIpAddress)
        {
            _teacherIpAddress = teacherIpAddress;
            Title = "파일 제출";
            Width = 520;
            Height = 190;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            root.Children.Add(new TextBlock { Text = "파일 제출", FontSize = 16, FontWeight = FontWeights.Bold });

            var fileRow = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            fileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fileRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _filePathTextBox = new TextBox { Height = 32, IsReadOnly = true, VerticalContentAlignment = VerticalAlignment.Center };
            fileRow.Children.Add(_filePathTextBox);
            var browseButton = new Button { Width = 88, Height = 32, Content = "파일 찾기", Margin = new Thickness(8, 0, 0, 0) };
            browseButton.Click += BrowseButton_OnClick;
            Grid.SetColumn(browseButton, 1);
            fileRow.Children.Add(browseButton);
            Grid.SetRow(fileRow, 1);
            root.Children.Add(fileRow);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _cancelButton = new Button { Width = 82, Height = 34, Content = "취소", IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
            _cancelButton.Click += (_, __) => Close();
            actions.Children.Add(_cancelButton);
            _submitButton = new Button { Width = 82, Height = 34, Content = "제출", IsDefault = true };
            _submitButton.Click += SubmitButton_OnClick;
            actions.Children.Add(_submitButton);
            Grid.SetRow(actions, 3);
            root.Children.Add(actions);
            Content = root;
            
        }

        private void BrowseButton_OnClick(object sender, RoutedEventArgs e)
        {
            using (var dialog = new Forms.OpenFileDialog())
            {
                dialog.Title = "파일 선택";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog() == Forms.DialogResult.OK)
                {
                    _filePathTextBox.Text = dialog.FileName;
                }
            }
        }

        private async void SubmitButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (!File.Exists(_filePathTextBox.Text))
            {
                MessageBox.Show(this, "파일이 존재하지 않습니다.", "파일 제출", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            
            if (new FileInfo(_filePathTextBox.Text).Length > 500L * 1024 * 1024)
            {
                MessageBox.Show(this, "500MB를 초과하는 파일은 제출할 수 없습니다.", "파일 제출", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _submitButton.IsEnabled = false;
            try
            {
                await SubmitFileAsync(_filePathTextBox.Text).ConfigureAwait(true);
                Close();
                MessageBox.Show(this, "파일이 성공적으로 제출되었습니다.", "파일 제출", MessageBoxButton.OK, MessageBoxImage.Information);

                
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "파일 제출", MessageBoxButton.OK, MessageBoxImage.Warning);
                _submitButton.IsEnabled = true;
            }
        }

        private async Task SubmitFileAsync(string filePath)
        {
            var fileName = Path.GetFileName(filePath);
            var fileInfo = new FileInfo(filePath);
            using (var client = new TcpClient())
            {
                await client.ConnectAsync(_teacherIpAddress, StudentConfiguration.FileSubmitPort).ConfigureAwait(false);
                using (var stream = client.GetStream())
                using (var fileStream = File.OpenRead(filePath))
                {
                    var header = "SUBMIT_FILE:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(fileName)) + ":" + fileInfo.Length + "\n";
                    var headerBytes = Encoding.UTF8.GetBytes(header);
                    await stream.WriteAsync(headerBytes, 0, headerBytes.Length).ConfigureAwait(false);
                    await fileStream.CopyToAsync(stream).ConfigureAwait(false);
                    await stream.FlushAsync().ConfigureAwait(false);

                    var responseBuffer = new byte[256];
                    var read = await stream.ReadAsync(responseBuffer, 0, responseBuffer.Length).ConfigureAwait(false);
                    var response = Encoding.UTF8.GetString(responseBuffer, 0, read).Trim();
                    if (!response.StartsWith("OK:", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new IOException("파일 제출에 실패했습니다.");
                    }
                }
            }
        }
    }
}


