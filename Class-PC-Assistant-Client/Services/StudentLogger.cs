using System;
using System.IO;
using System.Text;

namespace ClassroomControl.Student.Wpf.Services
{
    public static class StudentLogger
    {
        private static readonly object SyncRoot = new object();
        private static string _logFilePath;

        public static string LogDirectoryPath
        {
            get
            {
                var root = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "ClassroomControl",
                    "Student");
                return Path.Combine(root, "logs");
            }
        }

        public static void Initialize()
        {
            try
            {
                Directory.CreateDirectory(LogDirectoryPath);
                _logFilePath = Path.Combine(LogDirectoryPath, "student-agent.log");
                LogInfo("Logger initialized.");
            }
            catch
            {
            }
        }

        public static void LogInfo(string message)
        {
            Write("INFO", message, null);
        }

        public static void LogError(string message, Exception exception)
        {
            Write("ERROR", message, exception);
        }

        private static void Write(string level, string message, Exception exception)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_logFilePath))
                {
                    Directory.CreateDirectory(LogDirectoryPath);
                    _logFilePath = Path.Combine(LogDirectoryPath, "student-agent.log");
                }

                var builder = new StringBuilder();
                builder.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
                builder.Append(" [");
                builder.Append(level);
                builder.Append("] ");
                builder.AppendLine(message);
                if (exception != null)
                {
                    builder.AppendLine(exception.ToString());
                }

                lock (SyncRoot)
                {
                    File.AppendAllText(_logFilePath, builder.ToString(), Encoding.UTF8);
                }
            }
            catch
            {
            }
        }
    }
}
