using ClassroomControl.Student.Wpf.Models;
using System;
using System.ServiceProcess;

namespace ClassroomControl.Student.Wpf.Services
{
    public sealed class StudentWindowsService : ServiceBase
    {
        private StudentRuntimeService _runtime;

        public StudentWindowsService()
        {
            ServiceName = StudentConfiguration.WindowsServiceName;
            CanStop = true;
            CanShutdown = true;
            AutoLog = false;
        }

        protected override void OnStart(string[] args)
        {
            try
            {
                StudentLogger.LogInfo("Windows service start requested.");
                _runtime = new StudentRuntimeService(new StudentAgentState(), uiEnabled: false);
                _runtime.Start();
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Windows service failed to start.", ex);
                throw;
            }
        }

        protected override void OnStop()
        {
            StopRuntime("Windows service stop requested.");
        }

        protected override void OnShutdown()
        {
            StopRuntime("Windows service shutdown requested.");
            base.OnShutdown();
        }

        private void StopRuntime(string message)
        {
            StudentLogger.LogInfo(message);

            try
            {
                _runtime?.Dispose();
                _runtime = null;
            }
            catch (Exception ex)
            {
                StudentLogger.LogError("Windows service failed to stop cleanly.", ex);
            }
        }
    }
}
