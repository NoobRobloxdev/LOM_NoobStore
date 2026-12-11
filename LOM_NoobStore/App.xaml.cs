using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace LOM_NoobStore
{
    public partial class App : Application
    {
        public App()
        {
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            try { ThemeManager.Apply(AppSettings.Load()); } catch { /* fall back to XAML defaults */ }
            base.OnStartup(e);
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            WriteCrashLog(e.Exception);
            MessageBox.Show(
                "LOM_Noob Store hit an unexpected error:\n\n" + e.Exception.Message +
                "\n\nA crash log was saved to:\n" + CrashLogPath,
                "LOM_Noob Store", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }

        private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            WriteCrashLog(e.ExceptionObject as Exception);
        }

        private static string CrashLogPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                         "LOM_NoobStore", "crash.log");

        private static void WriteCrashLog(Exception? ex)
        {
            try
            {
                var dir = Path.GetDirectoryName(CrashLogPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(CrashLogPath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine +
                    (ex?.ToString() ?? "Unknown error") + Environment.NewLine + Environment.NewLine);
            }
            catch { /* never throw from the crash logger */ }
        }
    }
}
