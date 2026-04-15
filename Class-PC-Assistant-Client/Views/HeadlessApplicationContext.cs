using System;
using Forms = System.Windows.Forms;

namespace ClassroomControl.Student.Wpf.Views
{
    public sealed class HeadlessApplicationContext : Forms.ApplicationContext, IDisposable
    {
        public new void Dispose()
        {
            base.Dispose();
        }
    }
}
