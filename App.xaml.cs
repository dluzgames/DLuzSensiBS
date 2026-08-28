using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace DLuzSensiBS;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += App_DispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

        // Garante a ativação PRO Vitalícia no computador
        if (!Core.LicenseManager.IsProActivated)
        {
            Core.LicenseManager.Ativar("SENSI-PRO-DLUZ-2026-VITALICIO", out _);
        }

        base.OnStartup(e);
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        string log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "dluz_sensibs_error.log");
        File.WriteAllText(log, "DISPATCHER ERROR: " + e.Exception.ToString());
        MessageBox.Show("Erro de execução:\n\n" + e.Exception.Message, "DLuz Sensi BS", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        string log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "dluz_sensibs_error.log");
        File.WriteAllText(log, "DOMAIN ERROR: " + e.ExceptionObject.ToString());
    }
}
