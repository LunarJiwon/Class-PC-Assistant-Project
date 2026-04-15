using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ClassroomControl.Student.Wpf.Services
{
    public sealed class ProcessRestrictionService : IDisposable
    {
        private readonly object _syncRoot = new object();
        private readonly HashSet<string> _blockedProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly CancellationTokenSource _shutdownTokenSource = new CancellationTokenSource();
        private readonly string _filePath;

        public ProcessRestrictionService()
        {
            var root = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "ClassroomControl",
                "Student");
            _filePath = Path.Combine(root, StudentConfiguration.BlockedProcessesFileName);
            Load();
            Task.Run(EnforcementLoopAsync);
        }

        public string[] GetBlockedProcesses()
        {
            lock (_syncRoot)
            {
                return _blockedProcesses.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
            }
        }

        public void Add(string processName)
        {
            var normalized = NormalizeProcessName(processName);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return;
            }

            lock (_syncRoot)
            {
                if (_blockedProcesses.Add(normalized))
                {
                    Save();
                }
            }
        }

        public void Remove(string processName)
        {
            var normalized = NormalizeProcessName(processName);
            lock (_syncRoot)
            {
                if (_blockedProcesses.Remove(normalized))
                {
                    Save();
                }
            }
        }

        private async Task EnforcementLoopAsync()
        {
            while (!_shutdownTokenSource.IsCancellationRequested)
            {
                try
                {
                    EnforceOnce();
                }
                catch (Exception ex)
                {
                    StudentLogger.LogError("Process restriction enforcement failed.", ex);
                }

                try
                {
                    await Task.Delay(1000, _shutdownTokenSource.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        private void EnforceOnce()
        {
            var blocked = GetBlockedProcesses();
            foreach (var processName in blocked)
            {
                Process[] processes;
                try
                {
                    processes = Process.GetProcessesByName(processName);
                }
                catch
                {
                    continue;
                }

                foreach (var process in processes)
                {
                    using (process)
                    {
                        try
                        {
                            if (!process.HasExited)
                            {
                                process.Kill();
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(_filePath))
                {
                    return;
                }

                foreach (var line in File.ReadAllLines(_filePath, Encoding.UTF8))
                {
                    var normalized = NormalizeProcessName(line);
                    if (!string.IsNullOrWhiteSpace(normalized))
                    {
                        _blockedProcesses.Add(normalized);
                    }
                }
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to load blocked process list.", ex);
            }
        }

        private void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_filePath));
                File.WriteAllLines(_filePath, _blockedProcesses.OrderBy(name => name, StringComparer.OrdinalIgnoreCase), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Failed to save blocked process list.", ex);
            }
        }

        private static string NormalizeProcessName(string processName)
        {
            var value = (processName ?? string.Empty).Trim();
            if (value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                value = value.Substring(0, value.Length - 4);
            }

            return value;
        }

        public void Dispose()
        {
            _shutdownTokenSource.Cancel();
            _shutdownTokenSource.Dispose();
        }
    }
}
