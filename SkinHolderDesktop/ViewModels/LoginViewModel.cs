using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Services;
using SkinHolderDesktop.Views.Dialogs;
using System.Windows;

namespace SkinHolderDesktop.ViewModels;

public partial class LoginViewModel : ObservableObject
{
    private readonly ILoginService _loginService;
    private readonly IWindowService _windowService;
    private readonly ILoggerService _loggerService;

    [ObservableProperty]
    public partial string UserName { get; set; } = "";

    [ObservableProperty]
    public partial string Password { get; set; } = "";

    [ObservableProperty]
    public partial string? ErrorText { get; set; }

    [ObservableProperty]
    public partial bool MantenerSesionIniciada { get; set; }

    public LoginViewModel(ILoginService loginService, IWindowService windowService, ILoggerService loggerService, ISessionStorage sessionStorage)
    {
        _loginService = loginService;
        _windowService = windowService;
        _loggerService = loggerService;

        UserName = sessionStorage.GetLastUsername() ?? string.Empty;
    }

    [RelayCommand]
    private async Task IniciarSesionAsync()
    {
        ErrorText = "";

        if (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrEmpty(Password))
        {
            ErrorText = "Debes introducir usuario y contraseña.";
            return;
        }

        var (success, error) = await _loginService.LoginAsync(UserName.Trim(), Password, MantenerSesionIniciada);

        if (success)
        {
            Password = string.Empty;

            _windowService.ShowMainWindow();

            await _loggerService.SendLog("Login", ELogType.Info);

            return;
        }

        ErrorText = error ?? "Usuario o contraseña incorrectos.";
    }

    [RelayCommand]
    private static void Registrar()
    {
        CustomMessageBox.Show("Registro privado", "De momento el registro de nuevos usuarios es privado. El correo para solicitar un usuario es skinholder@jagoba.dev -> copiado al portapapeles.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Information);

        Clipboard.SetText("skinholder@jagoba.dev");
    }
}
