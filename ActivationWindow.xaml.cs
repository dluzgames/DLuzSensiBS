using System;
using System.Diagnostics;
using System.Windows;
using DLuzSensiBS.Core;

namespace DLuzSensiBS;

public partial class ActivationWindow : Window
{
    private readonly DLuzSensiViewModel _vm;

    public ActivationWindow(DLuzSensiViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        TxtHwid.Text = LicenseManager.ObterHWID();
    }

    private void BtnAtivar_Click(object sender, RoutedEventArgs e)
    {
        string serial = TxtSerial.Text.Trim();
        if (string.IsNullOrWhiteSpace(serial) || serial == "SENSI-PRO-")
        {
            TxtStatus.Foreground = System.Windows.Media.Brushes.OrangeRed;
            TxtStatus.Text = "Por favor, digite ou cole seu serial completo.";
            return;
        }

        bool ok = LicenseManager.Ativar(serial, out string msg);
        if (ok)
        {
            TxtStatus.Foreground = System.Windows.Media.Brushes.LimeGreen;
            TxtStatus.Text = msg;
            _vm.AtualizarStatusLicenca();

            MessageBox.Show(msg, "DLuz Sensi BS PRO", MessageBoxButton.OK, MessageBoxImage.Information);
            this.DialogResult = true;
            this.Close();
        }
        else
        {
            TxtStatus.Foreground = System.Windows.Media.Brushes.OrangeRed;
            TxtStatus.Text = msg;
        }
    }

    private void BtnComprar_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://loja.dluz.com.br/produto/dluz-sensi-bs-pro/",
                UseShellExecute = true
            });
        }
        catch { }
    }
}
