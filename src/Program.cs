using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace DropShelf
{
    internal static class Program
    {
        private const string SingleInstanceMutexName = @"Local\DropShelf_SingleInstance_SystemFix";

        [STAThread]
        private static void Main()
        {
            string logDir = AppSettings.IsCurrentProcessPortable()
                ? Path.GetDirectoryName(Application.ExecutablePath)
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DropShelf");
            AppLogger.Initialize(Path.Combine(logDir, "dropshelf.log"));

            bool createdNew;
            using (Mutex mutex = new Mutex(true, SingleInstanceMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    uint msg = NativeMethods.RegisterWindowMessage(InputMonitorWindow.ShowSettingsMessageName);
                    if (msg != 0)
                    {
                        NativeMethods.PostMessage(new IntPtr(0xFFFF), msg, IntPtr.Zero, IntPtr.Zero);
                    }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    AppLogger.LogError("ThreadException", e.Exception);
                    MessageBox.Show(Localizer.F("error.unexpected", e.Exception.Message), "DropShelf", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };

                AppLogger.LogInfo("DropShelf " + AppVersion.Display + " started.");
                using (TrayAppContext ctx = new TrayAppContext())
                {
                    Application.Run(ctx);
                }
            }
        }
    }
}
