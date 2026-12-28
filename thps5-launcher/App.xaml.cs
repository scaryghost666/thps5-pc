using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace Thps5Launcher
{
    public partial class App : Application
    {
        private Mutex _single;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            var folder = AppDomain.CurrentDomain.BaseDirectory;
            _single = new Mutex(true, "Local\\Thps5Launcher-" + folder.ToLowerInvariant().Replace('\\', '/').TrimEnd('/'), out var first);
            if (!first)
            {
                Native.ShowOtherInstance();
                Shutdown();
                return;
            }
            DispatcherUnhandledException += (s, a) =>
            {
                a.Handled = true;
                Record(a.Exception);
                if (MainWindow is MainWindow w && w.IsLoaded) w.ReportError("Something went wrong in the launcher", a.Exception.Message);
                else { MessageBox.Show(a.Exception.Message, "THPS5 Launcher", MessageBoxButton.OK, MessageBoxImage.Error); Shutdown(1); }
            };
            MainWindow = new MainWindow();
            MainWindow.Show();
        }

        private static void Record(Exception e)
        {
            Console.Error.WriteLine(e);
            try
            {
                var user = Path.Combine(Core.Installation.FindRoot(AppDomain.CurrentDomain.BaseDirectory), "user");
                Directory.CreateDirectory(user);
                File.AppendAllText(Path.Combine(user, "launcher_errors.log"), DateTime.Now.ToString("s") + " " + e + "\r\n");
            }
            catch (Exception) { /* nothing more can be done about a folder that cannot be written */ }
        }
    }
}
