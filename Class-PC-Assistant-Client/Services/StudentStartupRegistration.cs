using Microsoft.Win32;
using System;
using System.Diagnostics;

namespace ClassroomControl.Student.Wpf.Services
{
    public static class StudentStartupRegistration
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static void EnsureRegisteredForCurrentUser()
        {
            try
            {
                var executablePath = Process.GetCurrentProcess().MainModule.FileName;
                if (string.IsNullOrWhiteSpace(executablePath))
                {
                    return;
                }

                var expectedValue = "\"" + executablePath + "\"";
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true) ?? Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (key == null)
                    {
                        return;
                    }

                    var currentValue = key.GetValue(StudentConfiguration.StartupRegistryValueName) as string;
                    if (!string.Equals(currentValue, expectedValue, StringComparison.Ordinal))
                    {
                        key.SetValue(StudentConfiguration.StartupRegistryValueName, expectedValue);
                        StudentLogger.LogInfo("Registered current user startup entry.");
                    }
                }
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to register current user startup entry.", ex);
            }
        }
    }
}
