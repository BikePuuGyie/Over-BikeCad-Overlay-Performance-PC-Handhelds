using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace OverBikeCad
{
    public partial class App : Application
    {
        Mutex _mutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            _mutex = new Mutex(true, "OverBikeCad.SingleInstance", out bool created);
            if (!created) { Shutdown(); return; }

            DispatcherUnhandledException += (s, a) => { Log(a.Exception); a.Handled = true; };
            AppDomain.CurrentDomain.UnhandledException += (s, a) => Log(a.ExceptionObject as Exception);

            base.OnStartup(e);
            new MainWindow().Show();
        }

        public static void Log(Exception ex)
        {
            if (ex == null) return;
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                File.AppendAllText(Path.Combine(Settings.Dir, "error.log"), DateTime.Now + "  " + ex + Environment.NewLine + Environment.NewLine);
            }
            catch { }
        }
    }
}
