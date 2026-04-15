using ClassroomControl.Student.Wpf.Models;
using ClassroomControl.Student.Wpf.Services;
using System;
using System.Drawing;
using System.Windows;
using Forms = System.Windows.Forms;

namespace ClassroomControl.Student.Wpf.Views
{
    public sealed class StudentTrayContext : Forms.ApplicationContext, IDisposable
    {
        private readonly StudentRuntimeService _runtime;
        private readonly StudentAgentState _state;
        private readonly Forms.NotifyIcon _notifyIcon;
        private readonly Forms.Timer _timer;

        public StudentTrayContext(StudentRuntimeService runtime, StudentAgentState state)
        {
            _runtime = runtime;
            _state = state;

            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Status", null, (_, __) => ShowStatus());
            menu.Items.Add("Exit", null, (_, __) => ExitRequested());

            _notifyIcon = new Forms.NotifyIcon
            {
                Icon = SystemIcons.Application,
                Visible = true,
                Text = BuildTooltip(),
                ContextMenuStrip = menu
            };

            _timer = new Forms.Timer { Interval = 1000 };
            _timer.Tick += (_, __) =>
            {
                try
                {
                    _notifyIcon.Text = BuildTooltip();
                }
                catch (Exception ex)
                {
                    StudentLogger.LogError("Failed to refresh tray tooltip.", ex);
                }
            };
            _timer.Start();
        }

        private string BuildTooltip()
        {
            var text = _runtime == null ? "CS - Service active" : "CS - " + _state.GetModeLabel();
            return text.Substring(0, Math.Min(63, text.Length));
        }

        private void ShowStatus()
        {
            try
            {
                MessageBox.Show(
                    _runtime == null ? "학생용 서비스가 실행 중입니다." : $"상태: {_state.GetModeLabel()}\n마지막 명령: {_state.LastCommand}",
                    "Student Agent Status",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to show tray status window.", ex);
            }
        }

        private void ExitRequested()
        {
            try
            {
                var dialog = new PasswordDialogWindow();
                if (dialog.ShowDialog() == true)
                {
                    if (StudentPasswordStore.VerifyPassword(dialog.Password))
                    {
                        _notifyIcon.Visible = false;
                        ExitThread();
                    }
                    else
                    {
                        MessageBox.Show("비밀번호가 일치하지 않습니다.", "종료", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to process tray exit request.", ex);
            }
        }

        protected override void ExitThreadCore()
        {
            try
            {
                _timer?.Stop();
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed while closing tray context.", ex);
            }

            base.ExitThreadCore();
        }

        public new void Dispose()
        {
            try
            {
                _timer?.Stop();
                _timer?.Dispose();
                _notifyIcon?.Dispose();
                _runtime?.Dispose();
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to dispose tray context.", ex);
            }

            base.Dispose();
        }
    }
}
