using ClassroomControl.Wpf.Models;
using ClassroomControl.Wpf.Services;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ClassroomControl.Wpf.Views
{
    public sealed class RemoteSessionWindow : Window
    {
        private readonly StudentRecord _student;
        private readonly TeacherProtocolClient _protocolClient;
        private readonly RemoteSessionClient _sessionClient;
        private readonly CancellationTokenSource _cancellationTokenSource = new CancellationTokenSource();
        private readonly Image _remoteImage;
        private readonly TextBlock _placeholderText;
        private readonly Grid _rootGrid;
        private readonly Grid _contentGrid;
        private readonly Border _viewportBorder;
        private BitmapSource _currentBitmap;
        private int _frameLeft;
        private int _frameTop;
        private int _frameWidth;
        private int _frameHeight;
        private bool _windowSizedToFrame;

        public RemoteSessionWindow(StudentRecord student, TeacherProtocolClient protocolClient)
        {
            _student = student;
            _protocolClient = protocolClient;
            _sessionClient = new RemoteSessionClient(protocolClient);
            _sessionClient.FrameReceived += SessionClient_OnFrameReceived;

            Title = $"원격제어 - {student.StudentName}";
            Width = 1280;
            Height = 840;
            MinWidth = 980;
            MinHeight = 640;
            Background = new SolidColorBrush(Color.FromRgb(4, 9, 19));
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowState = WindowState.Maximized;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            KeyDown += Window_OnKeyDown;
            KeyUp += Window_OnKeyUp;

            _rootGrid = new Grid();
            _rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52) });
            _rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var toolbar = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(17, 24, 39)),
                Child = new DockPanel
                {
                    Margin = new Thickness(12, 8, 12, 8)
                }
            };
            var toolbarPanel = (DockPanel)toolbar.Child;
            var stopButton = new Button { Width = 128, Height = 34, Content = "원격제어 중단" };
            stopButton.Click += StopButton_OnClick;
            stopButton.HorizontalAlignment = HorizontalAlignment.Left;
            DockPanel.SetDock(stopButton, Dock.Left);
            toolbarPanel.Children.Add(stopButton);
        
            _rootGrid.Children.Add(toolbar);

            _contentGrid = new Grid { Background = new SolidColorBrush(Color.FromRgb(4, 9, 19)) };
            Grid.SetRow(_contentGrid, 1);
            _viewportBorder = new Border
            {
                Margin = new Thickness(12),
                Background = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                SnapsToDevicePixels = true
            };
            _remoteImage = new Image
            {
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true,
                UseLayoutRounding = true
            };
            _viewportBorder.Child = _remoteImage;
            _viewportBorder.MouseMove += RemoteImage_OnMouseMove;
            _viewportBorder.MouseLeftButtonDown += RemoteImage_OnMouseLeftButtonDown;
            _viewportBorder.MouseLeftButtonUp += RemoteImage_OnMouseLeftButtonUp;
            _viewportBorder.MouseRightButtonDown += RemoteImage_OnMouseRightButtonDown;
            _viewportBorder.MouseRightButtonUp += RemoteImage_OnMouseRightButtonUp;
            _viewportBorder.MouseWheel += RemoteImage_OnMouseWheel;
            _placeholderText = new TextBlock
            {
                Text = "학생 화면을 불러오는 중입니다.",
                Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                FontSize = 24,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _contentGrid.Children.Add(_viewportBorder);
            _contentGrid.Children.Add(_placeholderText);
            _rootGrid.Children.Add(_contentGrid);
            Content = _rootGrid;

            Loaded += OnLoaded;
            Closed += OnClosed;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                await _sessionClient.StartAsync(_student, _cancellationTokenSource.Token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!_cancellationTokenSource.IsCancellationRequested)
                {
                    MessageBox.Show(this, ex.Message, "원격제어 종료", MessageBoxButton.OK, MessageBoxImage.Warning);
                    Close();
                }
            }
        }

        private async void OnClosed(object sender, EventArgs e)
        {
            _cancellationTokenSource.Cancel();
            _sessionClient.Dispose();
            try
            {
                await _protocolClient.SendCommandAsync(_student, "STOP_REMOTE_CONTROL", CancellationToken.None);
            }
            catch
            {
            }
        }

        private void SessionClient_OnFrameReceived(object sender, RemoteFrameReceivedEventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                using (var stream = new MemoryStream(e.FrameBytes))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = stream;
                    bitmap.EndInit();
                    bitmap.Freeze();

                    _currentBitmap = bitmap;
                    _frameLeft = e.FrameLeft;
                    _frameTop = e.FrameTop;
                    _frameWidth = e.FrameWidth > 0 ? e.FrameWidth : bitmap.PixelWidth;
                    _frameHeight = e.FrameHeight > 0 ? e.FrameHeight : bitmap.PixelHeight;
                    _remoteImage.Source = bitmap;
                    _placeholderText.Visibility = Visibility.Collapsed;

                    if (!_windowSizedToFrame)
                    {
                        ResizeWindowToBitmap(bitmap);
                        _windowSizedToFrame = true;
                    }
                }
            });
        }

        private void ResizeWindowToBitmap(BitmapSource bitmap)
        {
            UpdateLayout();
            var workArea = SystemParameters.WorkArea;
            var chromeWidth = Math.Max(0.0, ActualWidth - _rootGrid.ActualWidth);
            var chromeHeight = Math.Max(0.0, ActualHeight - _rootGrid.ActualHeight);
            var toolbarHeight = Math.Max(52.0, _rootGrid.RowDefinitions[0].ActualHeight);
            var viewportMarginWidth = 12.0;
            var viewportMarginHeight = 12.0;

            var maxWindowWidth = Math.Max(MinWidth, workArea.Width * 0.94);
            var maxWindowHeight = Math.Max(MinHeight, workArea.Height * 0.94);
            var maxContentWidth = Math.Max(1920.0, maxWindowWidth - chromeWidth - viewportMarginWidth);
            var maxContentHeight = Math.Max(1080.0, maxWindowHeight - chromeHeight - toolbarHeight - viewportMarginHeight);
            var scale = Math.Min(maxContentWidth / bitmap.PixelWidth, maxContentHeight / bitmap.PixelHeight);
            scale = Math.Max(0.1, Math.Min(scale, 1.0));

            var targetContentWidth = Math.Max(1920.0, bitmap.PixelWidth * scale);
            var targetContentHeight = Math.Max(1080.0, bitmap.PixelHeight * scale);

            Width = Math.Min(maxWindowWidth, Math.Max(MinWidth, targetContentWidth + chromeWidth + viewportMarginWidth));
            Height = Math.Min(maxWindowHeight, Math.Max(MinHeight, targetContentHeight + toolbarHeight + chromeHeight + viewportMarginHeight));
            Left = workArea.Left + ((workArea.Width - Width) / 2.0);
            Top = workArea.Top + ((workArea.Height - Height) / 2.0);
        }

        private Rect GetImageViewport()
        {
            if (_currentBitmap == null || _viewportBorder.ActualWidth <= 0 || _viewportBorder.ActualHeight <= 0)
            {
                return Rect.Empty;
            }

            var sourceWidth = _frameWidth > 0 ? _frameWidth : _currentBitmap.PixelWidth;
            var sourceHeight = _frameHeight > 0 ? _frameHeight : _currentBitmap.PixelHeight;
            if (sourceWidth <= 0 || sourceHeight <= 0)
            {
                return Rect.Empty;
            }

            var scale = Math.Min(_viewportBorder.ActualWidth / sourceWidth, _viewportBorder.ActualHeight / sourceHeight);
            if (double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0)
            {
                return Rect.Empty;
            }

            var displayedWidth = sourceWidth * scale;
            var displayedHeight = sourceHeight * scale;
            var left = (_viewportBorder.ActualWidth - displayedWidth) / 2.0;
            var top = (_viewportBorder.ActualHeight - displayedHeight) / 2.0;
            return new Rect(left, top, displayedWidth, displayedHeight);
        }

        private async Task SendMoveCommandAsync(Point point)
        {
            if (_currentBitmap == null)
            {
                return;
            }

            var viewport = GetImageViewport();
            if (viewport.IsEmpty || !viewport.Contains(point))
            {
                return;
            }
            
            var relativeX = (point.X - viewport.Left) / viewport.Width;
            var relativeY = (point.Y - viewport.Top) / viewport.Height;
            relativeX = Math.Max(0.0, Math.Min(1.0, relativeX));
            relativeY = Math.Max(0.0, Math.Min(1.0, relativeY));
            await _sessionClient.SendCommandAsync(
                string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "MOVE_META {0:F6} {1:F6} {2} {3} {4} {5}",
                    relativeX,
                    relativeY,
                    _frameLeft,
                    _frameTop,
                    _frameWidth > 0 ? _frameWidth : _currentBitmap.PixelWidth,
                    _frameHeight > 0 ? _frameHeight : _currentBitmap.PixelHeight),
                _cancellationTokenSource.Token);
        }

        private async void RemoteImage_OnMouseMove(object sender, MouseEventArgs e)
        {
            
            try { await SendMoveCommandAsync(e.GetPosition(_viewportBorder)); } catch { }
        }

        private async void RemoteImage_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            Focus();
            try
            {
                await SendMoveCommandAsync(e.GetPosition(_viewportBorder));
                await _sessionClient.SendCommandAsync("MOUSE_DOWN LEFT", _cancellationTokenSource.Token);
            }
            catch { }
        }

        private async void RemoteImage_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            try
            {
                await SendMoveCommandAsync(e.GetPosition(_viewportBorder));
                await _sessionClient.SendCommandAsync("MOUSE_UP LEFT", _cancellationTokenSource.Token);
            }
            catch { }
        }

        private async void RemoteImage_OnMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            Focus();
            try
            {
                await SendMoveCommandAsync(e.GetPosition(_viewportBorder));
                await _sessionClient.SendCommandAsync("MOUSE_DOWN RIGHT", _cancellationTokenSource.Token);
            }
            catch { }
        }

        private async void RemoteImage_OnMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            try
            {
                await SendMoveCommandAsync(e.GetPosition(_viewportBorder));
                await _sessionClient.SendCommandAsync("MOUSE_UP RIGHT", _cancellationTokenSource.Token);
            }
            catch { }
        }

        private async void RemoteImage_OnMouseWheel(object sender, MouseWheelEventArgs e)
        {
            try { await _sessionClient.SendCommandAsync($"WHEEL {e.Delta}", _cancellationTokenSource.Token); } catch { }
        }

        private async void Window_OnKeyDown(object sender, KeyEventArgs e)
        {
            try { await _sessionClient.SendCommandAsync($"KEY_DOWN {KeyInterop.VirtualKeyFromKey(e.Key)}", _cancellationTokenSource.Token); } catch { }
        }

        private async void Window_OnKeyUp(object sender, KeyEventArgs e)
        {
            try { await _sessionClient.SendCommandAsync($"KEY_UP {KeyInterop.VirtualKeyFromKey(e.Key)}", _cancellationTokenSource.Token); } catch { }
        }

        private void StopButton_OnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
