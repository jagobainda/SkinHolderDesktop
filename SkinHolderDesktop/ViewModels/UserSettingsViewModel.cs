using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkinHolderDesktop.Core;
using SkinHolderDesktop.Services;
using SkinHolderDesktop.Views.Dialogs;

namespace SkinHolderDesktop.ViewModels;

public partial class UserSettingsViewModel(
    IUserSettingsService userSettingsService,
    IAuthSession authSession,
    ILoginService loginService,
    IWindowService windowService) : ObservableObject, IDisposable
{
    private readonly IUserSettingsService _userSettingsService = userSettingsService;
    private readonly IAuthSession _authSession = authSession;
    private readonly ILoginService _loginService = loginService;
    private readonly IWindowService _windowService = windowService;

    [ObservableProperty] public partial string Username { get; set; } = string.Empty;
    [ObservableProperty] public partial string CreatedAtText { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsLoading { get; set; }

    [ObservableProperty] public partial string CurrentPassword { get; set; } = string.Empty;
    [ObservableProperty] public partial string NewPassword { get; set; } = string.Empty;
    [ObservableProperty] public partial string ConfirmNewPassword { get; set; } = string.Empty;
    [ObservableProperty] public partial string PasswordStatusMessage { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsPasswordSuccess { get; set; }

    [ObservableProperty] public partial string DeletePassword { get; set; } = string.Empty;
    [ObservableProperty] public partial string DeleteStatusMessage { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsDeleteSuccess { get; set; }

    [RelayCommand]
    private async Task InitializeAsync()
    {
        IsLoading = true;

        try
        {
            var userInfo = await _userSettingsService.GetUserInfoAsync();

            if (userInfo != null)
            {
                Username = userInfo.Username;
                CreatedAtText = userInfo.CreatedAt.ToString("dd/MM/yyyy");
            }
            else
            {
                Username = _authSession.CurrentUsername ?? "Desconocido";
                CreatedAtText = "No disponible";
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        PasswordStatusMessage = string.Empty;

        if (string.IsNullOrEmpty(CurrentPassword))
        {
            PasswordStatusMessage = "Introduce tu contraseña actual.";
            IsPasswordSuccess = false;
            return;
        }

        if (string.IsNullOrEmpty(NewPassword))
        {
            PasswordStatusMessage = "Introduce la nueva contraseña.";
            IsPasswordSuccess = false;
            return;
        }

        if (NewPassword.Length is < 15 or > 128)
        {
            PasswordStatusMessage = "La nueva contraseña debe tener entre 15 y 128 caracteres.";
            IsPasswordSuccess = false;
            return;
        }

        if (NewPassword != ConfirmNewPassword)
        {
            PasswordStatusMessage = "Las contraseñas nuevas no coinciden.";
            IsPasswordSuccess = false;
            return;
        }

        if (CurrentPassword == NewPassword)
        {
            PasswordStatusMessage = "La nueva contraseña no puede ser igual a la actual.";
            IsPasswordSuccess = false;
            return;
        }

        IsLoading = true;

        try
        {
            var (success, errorMessage) = await _userSettingsService.ChangePasswordAsync(CurrentPassword, NewPassword);

            if (success)
            {
                PasswordStatusMessage = "Contraseña actualizada correctamente.";
                IsPasswordSuccess = true;
                CurrentPassword = string.Empty;
                NewPassword = string.Empty;
                ConfirmNewPassword = string.Empty;
            }
            else
            {
                PasswordStatusMessage = errorMessage ?? "Error al cambiar la contraseña.";
                IsPasswordSuccess = false;
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAccountAsync()
    {
        DeleteStatusMessage = string.Empty;

        if (string.IsNullOrEmpty(DeletePassword))
        {
            DeleteStatusMessage = "Introduce tu contraseña para confirmar.";
            IsDeleteSuccess = false;
            return;
        }

        var confirm = CustomMessageBox.Show(
            "Eliminar cuenta",
            "¿Estás seguro de que quieres eliminar tu cuenta? Esta acción no se puede deshacer.",
            CustomMessageBoxButton.YesNo,
            CustomMessageBoxIcon.Error);

        if (confirm != true) return;

        IsLoading = true;

        try
        {
            var (success, errorMessage) = await _userSettingsService.DeleteAccountAsync(DeletePassword);

            if (success)
            {
                _loginService.ClearLocalSession(clearLastUsername: true);
                _windowService.ShowLoginWindow();
                return;
            }

            DeleteStatusMessage = errorMessage ?? "Error al eliminar la cuenta.";
            IsDeleteSuccess = false;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void Dispose() => GC.SuppressFinalize(this);
}
