using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkinHolderDesktop.Core;
using SkinHolderDesktop.Services;
using SkinHolderDesktop.Views.Dialogs;
using System.Collections.ObjectModel;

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
    private readonly CancellationTokenSource _cts = new();
    private bool _sessionsLoadStarted;
    private bool _sessionsReloadPending;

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

    public ObservableCollection<ActiveSessionItem> Sessions { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadSessionsCommand))]
    [NotifyCanExecuteChangedFor(nameof(RevokeSessionCommand))]
    [NotifyCanExecuteChangedFor(nameof(LogoutAllCommand))]
    public partial bool IsSessionsBusy { get; set; }

    [ObservableProperty] public partial string? SessionsErrorMessage { get; set; }
    [ObservableProperty] public partial string? SessionsStatusMessage { get; set; }
    [ObservableProperty] public partial bool IsSessionsStatusSuccess { get; set; }
    [ObservableProperty] public partial bool HasNoSessions { get; set; }

    [RelayCommand]
    private async Task InitializeAsync()
    {
        var sessionsTask = _sessionsLoadStarted ? Task.CompletedTask : LoadSessionsAsync();
        _sessionsLoadStarted = true;

        IsLoading = true;

        try
        {
            var userInfo = await _userSettingsService.GetUserInfoAsync();
            if (_cts.IsCancellationRequested) return;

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
            if (!_cts.IsCancellationRequested) IsLoading = false;
        }

        await sessionsTask;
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
            if (_cts.IsCancellationRequested) return;

            if (success)
            {
                PasswordStatusMessage = "Contraseña actualizada correctamente.";
                IsPasswordSuccess = true;
                CurrentPassword = string.Empty;
                NewPassword = string.Empty;
                ConfirmNewPassword = string.Empty;
                await ReloadSessionsWhenIdleAsync();
            }
            else
            {
                PasswordStatusMessage = errorMessage ?? "Error al cambiar la contraseña.";
                IsPasswordSuccess = false;
            }
        }
        finally
        {
            if (!_cts.IsCancellationRequested) IsLoading = false;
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

        var userId = _authSession.UserId;
        IsLoading = true;

        try
        {
            var (success, errorMessage) = await _userSettingsService.DeleteAccountAsync(DeletePassword);

            if (success)
            {
                ReturnToLogin(userId, clearLastUsername: true);
                return;
            }

            if (_cts.IsCancellationRequested) return;

            DeleteStatusMessage = errorMessage ?? "Error al eliminar la cuenta.";
            IsDeleteSuccess = false;
        }
        finally
        {
            if (!_cts.IsCancellationRequested) IsLoading = false;
        }
    }

    private bool CanUseSessions() => !IsSessionsBusy;

    [RelayCommand(CanExecute = nameof(CanUseSessions))]
    private Task LoadSessionsAsync() => RunSessionsRequestAsync(ReloadSessionsAsync);

    [RelayCommand(CanExecute = nameof(CanUseSessions))]
    private async Task RevokeSessionAsync(ActiveSessionItem session)
    {
        var confirm = CustomMessageBox.Show(
            $"Cerrar la sesión de {session.DeviceName}",
            session.IsCurrent
                ? "Es la sesión que estás usando ahora. Tendrás que volver a iniciar sesión."
                : "Ese dispositivo tendrá que volver a iniciar sesión.",
            CustomMessageBoxButton.YesNo,
            CustomMessageBoxIcon.Error);

        if (confirm != true) return;

        await RunSessionsRequestAsync(async cancellationToken =>
        {
            var userId = _authSession.UserId;
            var (success, errorCode, errorMessage) = await _userSettingsService.RevokeSessionAsync(session.Id, CancellationToken.None);

            if (success && session.IsCurrent)
            {
                ReturnToLogin(userId);
                return;
            }

            if (cancellationToken.IsCancellationRequested) return;

            IsSessionsStatusSuccess = success;
            SessionsStatusMessage = success ? "Sesión cerrada correctamente." : errorMessage ?? "No se ha podido cerrar la sesión.";

            if (success || errorCode == "session_not_found")
                await ReloadSessionsAsync(cancellationToken);
        });
    }

    [RelayCommand(CanExecute = nameof(CanUseSessions))]
    private async Task LogoutAllAsync()
    {
        var confirm = CustomMessageBox.Show(
            "Cerrar sesión en todos los dispositivos",
            "Se cerrarán todas tus sesiones, incluida esta. Tendrás que volver a iniciar sesión en cada dispositivo.",
            CustomMessageBoxButton.YesNo,
            CustomMessageBoxIcon.Error);

        if (confirm != true) return;

        await RunSessionsRequestAsync(async cancellationToken =>
        {
            var userId = _authSession.UserId;
            var (success, errorMessage) = await _userSettingsService.LogoutAllAsync(CancellationToken.None);

            if (success)
            {
                ReturnToLogin(userId);
                return;
            }

            if (cancellationToken.IsCancellationRequested) return;

            IsSessionsStatusSuccess = false;
            SessionsStatusMessage = errorMessage ?? "No se ha podido cerrar sesión en todos los dispositivos.";
        });
    }

    private async Task ReloadSessionsWhenIdleAsync()
    {
        if (IsSessionsBusy)
            _sessionsReloadPending = true;
        else
            await LoadSessionsAsync();
    }

    private async Task RunSessionsRequestAsync(Func<CancellationToken, Task> request)
    {
        if (IsSessionsBusy || _cts.IsCancellationRequested) return;

        var cancellationToken = _cts.Token;
        IsSessionsBusy = true;
        SessionsStatusMessage = null;

        try
        {
            await request(cancellationToken);

            if (_sessionsReloadPending && _authSession.IsAuthenticated && !cancellationToken.IsCancellationRequested)
                await ReloadSessionsAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _sessionsReloadPending = false;
            if (!cancellationToken.IsCancellationRequested)
                IsSessionsBusy = false;
        }
    }

    private async Task ReloadSessionsAsync(CancellationToken cancellationToken)
    {
        SessionsErrorMessage = null;

        var (sessions, errorMessage) = await _userSettingsService.GetSessionsAsync(cancellationToken);
        if (cancellationToken.IsCancellationRequested) return;

        Sessions.Clear();
        HasNoSessions = sessions is { Count: 0 };

        if (sessions is null)
        {
            SessionsErrorMessage = errorMessage ?? "No se han podido cargar las sesiones";
            return;
        }

        foreach (var session in sessions)
            Sessions.Add(ActiveSessionItem.FromResponse(session));
    }

    private void ReturnToLogin(int userId, bool clearLastUsername = false)
    {
        if (_authSession.UserId != userId) return;

        _loginService.ClearLocalSession(clearLastUsername);
        _windowService.ShowLoginWindow();
    }

    public void Dispose()
    {
        if (_cts.IsCancellationRequested) return;

        _cts.Cancel();
        _cts.Dispose();
        GC.SuppressFinalize(this);
    }
}
