namespace ClassroomControl.Student.Wpf.Services
{
    public static class StudentConfiguration
    {
        public const string WindowsServiceName = "ClassroomControlStudent";
        public const string WindowsServiceDisplayName = "Classroom Control Student Agent";
        public const string StartupRegistryValueName = "ClassroomControlStudentWpf";
        public const int CommandPort = 2776;
        public const int RemoteControlPort = 2777;
        public const int ScreenSharePort = 2778;
        public const int FileSubmitPort = 2779;
        public const int RemoteJpegQuality = 68;
        public const int RemoteFrameIntervalMilliseconds = 15;
        public const string SingleInstanceMutexName = @"Global\ClassroomControlStudentWpf";
        public const string ReceivedFilesFolderName = "수신파일";
        public const string BlockedProcessesFileName = "blocked-processes.txt";
    }
}
