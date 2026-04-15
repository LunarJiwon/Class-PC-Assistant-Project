using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace ClassroomControl.Wpf
{
    public static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [STAThread]
        public static void Main()
        {
            TryEnableDpiAwareness();
            var application = new Application();
            application.Run(new MainWindow());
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
