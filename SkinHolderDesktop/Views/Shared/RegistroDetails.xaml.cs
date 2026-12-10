using System.Windows;
using System.Windows.Input;

namespace SkinHolderDesktop.Views.Shared;

public partial class RegistroDetails : Window
{
    public RegistroDetails()
    {
        InitializeComponent();

        Closed += (_, _) => (DataContext as IDisposable)?.Dispose();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

    private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
}
