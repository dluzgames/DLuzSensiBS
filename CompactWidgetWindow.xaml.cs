using System.Windows;
using System.Windows.Input;

namespace DLuzSensiBS;

public partial class CompactWidgetWindow : Window
{
    public CompactWidgetWindow(DLuzSensiViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;

        // Posiciona no canto superior direito por padrão
        Left = SystemParameters.WorkArea.Right - Width - 30;
        Top = SystemParameters.WorkArea.Top + 30;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void Fechar_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
