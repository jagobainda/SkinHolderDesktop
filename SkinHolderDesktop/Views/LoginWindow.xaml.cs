using SkinHolderDesktop.ViewModels;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace SkinHolderDesktop.Views;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel _viewModel;

    public LoginWindow(LoginViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        _viewModel = viewModel;

        PasswordBox.Password = _viewModel.Password;
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;

        Closed += (_, _) => _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        Loaded += async (_, _) => Logo.Source = await Task.Run(LoadLogoAsync);
    }

    private static readonly HttpClient _httpClient = new();
    private const string BgImgUrl = "https://cdn.jagoba.dev/imgs/bg_login.png";

    private static async Task<BitmapImage?> LoadLogoAsync()
    {
        try
        {
            var bytes = await _httpClient.GetByteArrayAsync(BgImgUrl);
            using var stream = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is LoginViewModel vm) if (vm.Password != ((PasswordBox)sender).Password) vm.Password = ((PasswordBox)sender).Password;
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LoginViewModel.Password)) if (PasswordBox.Password != _viewModel.Password) PasswordBox.Password = _viewModel.Password ?? string.Empty;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

    private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
}
