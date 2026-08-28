using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using DLuzSensiBS.Core;

namespace DLuzSensiBS;

public partial class BlueStacksSidebarDockWindow : Window
{
    private readonly DLuzSensiViewModel _vm;
    private readonly DispatcherTimer _trackerTimer;

    private double _customOffsetY = 510;
    private bool _isDragging = false;
    private Point _dragStartPoint;
    private bool _hasDragged = false;
    private bool _isSensCardOpen = false;
    private bool _isCapaCardOpen = false;

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);
    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;

    public BlueStacksSidebarDockWindow(DLuzSensiViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        this.DataContext = vm;

        _trackerTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(60)
        };
        _trackerTimer.Tick += TrackerTimer_Tick;
        _trackerTimer.Start();

        this.Closed += (s, e) => _trackerTimer.Stop();
    }

    private void TrackerTimer_Tick(object? sender, EventArgs e)
    {
        if (_isDragging) return;

        if (WindowSnapHelper.TryFindEmulatorRect(out var rect))
        {
            // 1. Oculta se minimizado
            if (rect.Left < -20000 || rect.Width < 200 || rect.Height < 200)
            {
                if (this.Visibility != Visibility.Collapsed) this.Visibility = Visibility.Collapsed;
                return;
            }

            // 2. Oculta automaticamente em TELA CHEIA (F11 / Fullscreen)
            int screenW = GetSystemMetrics(SM_CXSCREEN);
            int screenH = GetSystemMetrics(SM_CYSCREEN);

            bool isFullscreen = (rect.Width >= screenW - 15 && rect.Height >= screenH - 15 && rect.Left <= 10 && rect.Top <= 10);
            if (isFullscreen)
            {
                if (this.Visibility != Visibility.Collapsed) this.Visibility = Visibility.Collapsed;
                return;
            }

            if (this.Visibility != Visibility.Visible) this.Visibility = Visibility.Visible;

            double targetLeft;
            double targetTop;

            if (_isCapaCardOpen)
            {
                this.Width = 340;
                this.Height = 490;
                targetLeft = rect.Right - 342;
                targetTop = Math.Clamp(rect.Top + _customOffsetY - 350, rect.Top + 30, rect.Bottom - 500);
            }
            else if (_isSensCardOpen)
            {
                this.Width = 330;
                this.Height = 400;
                targetLeft = rect.Right - 332;
                targetTop = Math.Clamp(rect.Top + _customOffsetY - 280, rect.Top + 30, rect.Bottom - 410);
            }
            else
            {
                this.Width = 36;
                this.Height = 118;
                targetLeft = rect.Right - 35;
                double maxTop = Math.Max(rect.Top + 60, rect.Bottom - 130);
                targetTop = Math.Clamp(rect.Top + _customOffsetY, rect.Top + 60, maxTop);
            }

            if (Math.Abs(this.Left - targetLeft) > 1 || Math.Abs(this.Top - targetTop) > 1)
            {
                this.Left = targetLeft;
                this.Top = targetTop;
            }
            this.Topmost = true;
        }
        else
        {
            if (this.Visibility != Visibility.Collapsed) this.Visibility = Visibility.Collapsed;
        }
    }

    private void BtnSensDock_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDragging = true;
        _hasDragged = false;
        _dragStartPoint = e.GetPosition(this);
        BtnSensDock.CaptureMouse();
    }

    private void BtnSensDock_MouseMove(object sender, MouseEventArgs e)
    {
        if (_isDragging && WindowSnapHelper.TryFindEmulatorRect(out var rect))
        {
            Point current = e.GetPosition(this);
            double deltaY = current.Y - _dragStartPoint.Y;

            if (Math.Abs(deltaY) > 3)
            {
                _hasDragged = true;
                _customOffsetY += deltaY;
                double maxTop = Math.Max(60, rect.Height - 130);
                _customOffsetY = Math.Clamp(_customOffsetY, 60, maxTop);
                this.Top = rect.Top + _customOffsetY;
            }
        }
    }

    private void BtnSensDock_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging)
        {
            _isDragging = false;
            BtnSensDock.ReleaseMouseCapture();

            if (!_hasDragged)
            {
                _isSensCardOpen = !_isSensCardOpen;
                _isCapaCardOpen = false;
                SensCardPanel.Visibility = _isSensCardOpen ? Visibility.Visible : Visibility.Collapsed;
                CapaCardPanel.Visibility = Visibility.Collapsed;
                TrackerTimer_Tick(null, EventArgs.Empty);
            }
        }
    }

    private void BtnCapaDock_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isCapaCardOpen = !_isCapaCardOpen;
        _isSensCardOpen = false;
        CapaCardPanel.Visibility = _isCapaCardOpen ? Visibility.Visible : Visibility.Collapsed;
        SensCardPanel.Visibility = Visibility.Collapsed;
        TrackerTimer_Tick(null, EventArgs.Empty);
    }

    private void BtnStudioDock_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Restaura / Abre a janela principal do DLuz Sensi BS
        var mainWin = Application.Current?.MainWindow;
        if (mainWin != null)
        {
            mainWin.WindowState = WindowState.Normal;
            mainWin.Show();
            mainWin.Activate();
            mainWin.Focus();
        }
    }

    private void BtnCloseCards_Click(object sender, RoutedEventArgs e)
    {
        _isSensCardOpen = false;
        _isCapaCardOpen = false;
        SensCardPanel.Visibility = Visibility.Collapsed;
        CapaCardPanel.Visibility = Visibility.Collapsed;
        TrackerTimer_Tick(null, EventArgs.Empty);
    }
}
