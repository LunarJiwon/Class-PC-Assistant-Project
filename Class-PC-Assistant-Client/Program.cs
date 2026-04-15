using ClassroomControl.Student.Wpf.Models;
using ClassroomControl.Student.Wpf.Services;
using ClassroomControl.Student.Wpf.Views;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Forms = System.Windows.Forms;

namespace ClassroomControl.Student.Wpf
{
    public static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [System.STAThread]
        public static void Main(string[] args)
        {
            StudentLogger.Initialize();
            RegisterGlobalExceptionHandlers();

            try
            {
                TryEnableDpiAwareness();
                if (args.Any(arg => string.Equals(arg, "--configure-password", StringComparison.OrdinalIgnoreCase)))
                {
                    Environment.ExitCode = ConfigurePassword() ? 0 : 1;
                    return;
                }

                var verifyPrefix = "--verify-password=";
                var verifyArgument = args.FirstOrDefault(arg => arg.StartsWith(verifyPrefix, StringComparison.OrdinalIgnoreCase));
                if (verifyArgument != null)
                {
                    var password = verifyArgument.Substring(verifyPrefix.Length);
                    Environment.ExitCode = StudentPasswordStore.VerifyPassword(password) ? 0 : 1;
                    return;
                }

                if (args.Any(arg => string.Equals(arg, "--service", StringComparison.OrdinalIgnoreCase)))
                {
                    ServiceBase.Run(new StudentWindowsService());
                    return;
                }

                var trayOnly = args.Any(arg => string.Equals(arg, "--tray-only", StringComparison.OrdinalIgnoreCase));
                StudentStartupRegistration.EnsureRegisteredForCurrentUser();
                bool createdNew;
                using (var mutex = new Mutex(true, StudentConfiguration.SingleInstanceMutexName, out createdNew))
                {
                    if (!createdNew)
                    {
                        StudentLogger.LogInfo("Another instance is already running.");
                        MessageBox.Show("Student agent is already running.", "Duplicate launch blocked", MessageBoxButton.OK, MessageBoxImage.Information);

                        return;
                    }

                    if (trayOnly)
                    {
                        RunTrayOnlyMode();
                    }
                    else
                    {
                        RunInteractiveMode();
                    }
                }
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Fatal error in application entry point.", ex);
                throw;
            }
        }

        private static void RunInteractiveMode()
        {
            var state = new StudentAgentState();
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            if (!StudentPasswordStore.IsConfigured)
            {
                var setupWindow = new PasswordSetupWindow();
                if (setupWindow.ShowDialog() != true)
                {
                    app.Shutdown();
                    return;
                }
            }

            using (var runtime = new StudentRuntimeService(state))
            using (var trayContext = new StudentTrayContext(runtime, state))
            {
                runtime.Start();
                StudentLogger.LogInfo("Starting interactive tray mode.");
                Forms.Application.Run(trayContext);
            }

            app.Shutdown();
        }

        private static void RunTrayOnlyMode()
        {
            var state = new StudentAgentState();
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            if (!StudentPasswordStore.IsConfigured)
            {
                var setupWindow = new PasswordSetupWindow();
                if (setupWindow.ShowDialog() != true)
                {
                    app.Shutdown();
                    return;
                }
            }

            using (var trayContext = new StudentTrayContext(null, state))
            {
                StudentLogger.LogInfo("Starting tray-only mode.");
                Forms.Application.Run(trayContext);
            }

            app.Shutdown();
        }

        private static bool ConfigurePassword()
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var setupWindow = new PasswordSetupWindow();
            var result = setupWindow.ShowDialog() == true;
            app.Shutdown();
            return result;
        }

        private static void RegisterGlobalExceptionHandlers()
        {
            AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
            {
                StudentLogger.LogError("Unhandled AppDomain exception.", eventArgs.ExceptionObject as Exception);
            };

            TaskScheduler.UnobservedTaskException += (_, eventArgs) =>
            {
                StudentLogger.LogError("Unobserved task exception.", eventArgs.Exception);
                eventArgs.SetObserved();
            };

            Forms.Application.ThreadException += (_, eventArgs) =>
            {
                StudentLogger.LogError("Unhandled UI thread exception.", eventArgs.Exception);
            };
        }

        private static void TryEnableDpiAwareness()
        {
            var perMonitorV2 = new IntPtr(-4);
            if (!SetProcessDpiAwarenessContext(perMonitorV2))
            {
                SetProcessDPIAware();
            }
        }

    }
}
