using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ClassroomControl.Wpf.Models
{
    public sealed class StudentRecord : INotifyPropertyChanged
    {
        private string _deviceId = string.Empty;
        private string _studentName = string.Empty;
        private string _hostName = string.Empty;
        private string _ipAddress = string.Empty;
        private string _status = "오프라인";
        private string _controlState = "정상";
        private bool _inputLocked;
        private bool _remoteActive;
        private bool _broadcastActive;

        public string DeviceId { get => _deviceId; set => SetField(ref _deviceId, value); }
        public string StudentName { get => _studentName; set => SetField(ref _studentName, value); }
        public string HostName { get => _hostName; set => SetField(ref _hostName, value); }
        public string IpAddress { get => _ipAddress; set => SetField(ref _ipAddress, value); }
        public string Status { get => _status; set => SetField(ref _status, value); }
        public string ControlState { get => _controlState; set => SetField(ref _controlState, value); }
        public bool InputLocked { get => _inputLocked; set => SetField(ref _inputLocked, value); }
        public bool RemoteActive { get => _remoteActive; set => SetField(ref _remoteActive, value); }
        public bool BroadcastActive { get => _broadcastActive; set => SetField(ref _broadcastActive, value); }

        public event PropertyChangedEventHandler PropertyChanged;

        public StudentRecord Clone()
        {
            return (StudentRecord)MemberwiseClone();
        }

        public void RefreshControlState()
        {
            if (RemoteActive) ControlState = "원격 제어 중";
            else if (BroadcastActive) ControlState = "화면 공유 중";
            else if (InputLocked) ControlState = "입력 잠금";
            else ControlState = "정상";
        }

        private void SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (Equals(field, value))
            {
                return;
            }

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
