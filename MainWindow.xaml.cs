using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Forms;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;

namespace DLuzSensiBS;

public partial class MainWindow : Window
{
    public DLuzSensiViewModel ViewModel => (DLuzSensiViewModel)DataContext;
    private BlueStacksSidebarDockWindow? _dockWindow;
    private NotifyIcon? _notifyIcon;

    public MainWindow()
    {
        InitializeComponent();
        this.Loaded += MainWindow_Loaded;
        this.StateChanged += MainWindow_StateChanged;
        InicializarBandejaSistema();
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // Inicia a barra lateral inteligente acoplada ao BlueStacks
        _dockWindow = new BlueStacksSidebarDockWindow(ViewModel);
        _dockWindow.Show();
    }

    private void InicializarBandejaSistema()
    {
        try
        {
            _notifyIcon = new NotifyIcon
            {
                Text = "DLuz Sensi BS — 1000Hz Sensi & Capa",
                Visible = true
            };

            string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
            if (File.Exists(iconPath))
            {
                _notifyIcon.Icon = new System.Drawing.Icon(iconPath);
            }
            else
            {
                try
                {
                    _notifyIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule?.FileName ?? "") ?? System.Drawing.SystemIcons.Application;
                }
                catch
                {
                    _notifyIcon.Icon = System.Drawing.SystemIcons.Application;
                }
            }

            // Menu de Contexto da Bandeja (Clique com Botão Direito no Ícone)
            var contextMenu = new ContextMenuStrip();
            
            var itemAbrir = new ToolStripMenuItem("🎯 Abrir DLuz Sensi BS");
            itemAbrir.Font = new Font(itemAbrir.Font, System.Drawing.FontStyle.Bold);
            itemAbrir.Click += (s, e) => RestaurarJanela();

            var itemAlternar = new ToolStripMenuItem("⚡ Alternar Sensi 1000Hz");
            itemAlternar.Click += (s, e) =>
            {
                if (ViewModel != null)
                {
                    _ = ViewModel.AlternarMotorCommand.ExecuteAsync(null);
                }
            };

            var itemSeparador = new ToolStripSeparator();

            var itemSair = new ToolStripMenuItem("❌ Sair do Aplicativo");
            itemSair.Click += (s, e) =>
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                Application.Current.Shutdown();
            };

            contextMenu.Items.Add(itemAbrir);
            contextMenu.Items.Add(itemAlternar);
            contextMenu.Items.Add(itemSeparador);
            contextMenu.Items.Add(itemSair);

            _notifyIcon.ContextMenuStrip = contextMenu;

            // Clique simples ou duplo restaura a janela
            _notifyIcon.DoubleClick += (s, e) => RestaurarJanela();
            _notifyIcon.Click += (s, e) =>
            {
                if (e is MouseEventArgs me && me.Button == MouseButtons.Left)
                {
                    RestaurarJanela();
                }
            };
        }
        catch { }
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        if (this.WindowState == WindowState.Minimized)
        {
            // Oculta da barra de tarefas e mantém na bandeja do Windows
            this.Hide();
            if (_notifyIcon != null)
            {
                _notifyIcon.ShowBalloonTip(
                    1500,
                    "DLuz Sensi BS",
                    "O aplicativo continua rodando em segundo plano na bandeja.",
                    ToolTipIcon.Info);
            }
        }
    }

    public void RestaurarJanela()
    {
        this.Show();
        this.WindowState = WindowState.Normal;
        this.Activate();
        this.Focus();
    }

    private void Header_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
        {
            this.DragMove();
        }
    }

    private void BtnMinimize_Click(object sender, RoutedEventArgs e)
    {
        this.WindowState = WindowState.Minimized;
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        this.Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);

        try
        {
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                _notifyIcon = null;
            }
        }
        catch { }

        try
        {
            _dockWindow?.Close();
        }
        catch { }

        if (ViewModel != null && ViewModel.MapeamentoAtivo)
        {
            _ = ViewModel.AlternarMotorCommand.ExecuteAsync(null);
        }

        try
        {
            Application.Current.Shutdown();
        }
        catch { }
    }
}
