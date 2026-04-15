using System;

namespace ClassroomControl.Student.Wpf.Models
{
    public sealed class StudentAgentState
    {
        public bool InputLocked { get; set; }
        public bool RemoteReady { get; set; }
        public bool RemoteConnected { get; set; }
        public bool ScreenShareReady { get; set; }
        public bool ScreenShareConnected { get; set; }
        public string LastCommand { get; set; } = "Waiting";
        public DateTime LastUpdatedAt { get; set; } = DateTime.Now;

        public string GetModeLabel()
        {
            if (RemoteConnected) return "Remote control active";
            if (ScreenShareConnected) return "Screen share active";
            if (InputLocked) return "Input locked";
            return "Idle";
        }
    }
}
