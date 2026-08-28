using System;
using System.IO;
using System.Windows;

namespace DLuzSensiBS;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup_error.log");
        try
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                File.WriteAllText(logPath, e.ExceptionObject?.ToString() ?? "Unknown exception");
            };

            var app = new App();
            app.DispatcherUnhandledException += (s, e) =>
            {
                File.WriteAllText(logPath, e.Exception?.ToString() ?? "Dispatcher exception");
                e.Handled = false;
            };

            app.InitializeComponent();
            var mainWin = new MainWindow();
            app.Run(mainWin);
        }
        catch (Exception ex)
        {
            File.WriteAllText(logPath, ex.ToString());
        }
    }
}
