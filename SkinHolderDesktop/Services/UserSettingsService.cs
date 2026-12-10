using SkinHolderDesktop.Core;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using SkinHolderDesktop.Models.Auth;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface IUserSettingsService
{
    public Task<UserInfoResponse?> GetUserInfoAsync();
    public Task<(bool Success, string? ErrorMessage)> ChangePasswordAsync(string currentPassword, string newPassword);
    public Task<(bool Success, string? ErrorMessage)> DeleteAccountAsync(string currentPassword);
    public Task<(List<AuthSessionResponse>? Sessions, string? ErrorMessage)> GetSessionsAsync(CancellationToken cancellationToken);
    public Task<(bool Success, string? ErrorCode, string? ErrorMessage)> RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken);
    public Task<(bool Success, string? ErrorMessage)> LogoutAllAsync(CancellationToken cancellationToken);
}

public class UserSettingsService(HttpClient httpClient, JsonSerializerOptions jsonOptions, ILoggerService loggerService, IAuthSession authSession) : BaseService(httpClient, jsonOptions), IUserSettingsService
{
    private readonly ILoggerService _loggerService = loggerService;

    public async Task<UserInfoResponse?> GetUserInfoAsync()
    {
        var userId = authSession.UserId;

        try
        {
            var response = await HttpClient.GetAsync("UserSettings").ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                await _loggerService.SendLog($"Error al obtener info de usuario. Código: {(int)response.StatusCode}", ELogType.Warning, userId: userId).ConfigureAwait(false);
                return null;
            }

            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return JsonSerializer.Deserialize<UserInfoResponse>(json, JsonOptions);
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión al obtener info de usuario: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
        catch (JsonException ex)
        {
            await _loggerService.SendLog($"Error de deserialización al obtener info de usuario: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
        catch (TaskCanceledException ex)
        {
            await _loggerService.SendLog($"Timeout al obtener info de usuario: {ex.Message}", ELogType.Warning, userId: userId).ConfigureAwait(false);
            return null;
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado al obtener info de usuario: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
    }

    public async Task<(bool Success, string? ErrorMessage)> ChangePasswordAsync(string currentPassword, string newPassword)
    {
        var userId = authSession.UserId;

        var payload = new { currentPassword, newPassword };

        try
        {
            using var content = CreateJsonContent(payload);
            using var response = await HttpClient.PutAsync("UserSettings/password", content).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var (code, message) = await ReadProblemErrorAsync(response, "Error al cambiar la contraseña.").ConfigureAwait(false);
                await _loggerService.SendLog($"Error al cambiar contraseña. Código: {(int)response.StatusCode}, Error: {code ?? "desconocido"}", ELogType.Warning, userId: userId).ConfigureAwait(false);
                return (false, message);
            }

            return (true, null);
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión al cambiar contraseña: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return (false, "Error de conexión con el servidor.");
        }
        catch (TaskCanceledException ex)
        {
            await _loggerService.SendLog($"Timeout al cambiar contraseña: {ex.Message}", ELogType.Warning, userId: userId).ConfigureAwait(false);
            return (false, "Tiempo de espera agotado.");
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado al cambiar contraseña: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return (false, "Error inesperado.");
        }
    }

    public async Task<(bool Success, string? ErrorMessage)> DeleteAccountAsync(string currentPassword)
    {
        var userId = authSession.UserId;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Delete, "UserSettings/account")
            {
                Content = CreateJsonContent(new { currentPassword })
            };

            using var response = await HttpClient.SendAsync(request).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var (code, message) = await ReadProblemErrorAsync(response, "Error al eliminar la cuenta.").ConfigureAwait(false);
                await _loggerService.SendLog($"Error al eliminar cuenta. Código: {(int)response.StatusCode}, Error: {code ?? "desconocido"}", ELogType.Warning, userId: userId).ConfigureAwait(false);
                return (false, message);
            }

            return (true, null);
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión al eliminar cuenta: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return (false, "Error de conexión con el servidor.");
        }
        catch (TaskCanceledException ex)
        {
            await _loggerService.SendLog($"Timeout al eliminar cuenta: {ex.Message}", ELogType.Warning, userId: userId).ConfigureAwait(false);
            return (false, "Tiempo de espera agotado.");
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado al eliminar cuenta: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return (false, "Error inesperado.");
        }
    }

    public async Task<(List<AuthSessionResponse>? Sessions, string? ErrorMessage)> GetSessionsAsync(CancellationToken cancellationToken)
    {
        var userId = authSession.UserId;

        const string fallbackMessage = "No se han podido cargar las sesiones";

        try
        {
            using var response = await HttpClient.GetAsync("auth/sessions", cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var (code, message) = await ReadProblemErrorAsync(response, fallbackMessage).ConfigureAwait(false);
                await _loggerService.SendLog($"Error al obtener sesiones. Código: {(int)response.StatusCode}, Error: {code ?? "desconocido"}", ELogType.Warning, userId: userId).ConfigureAwait(false);
                return (null, message);
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return (JsonSerializer.Deserialize<List<AuthSessionResponse>>(json, JsonOptions) ?? [], null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión al obtener sesiones: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return (null, "Error de conexión con el servidor.");
        }
        catch (JsonException ex)
        {
            await _loggerService.SendLog($"Error de deserialización al obtener sesiones: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return (null, fallbackMessage);
        }
        catch (TaskCanceledException ex)
        {
            await _loggerService.SendLog($"Timeout al obtener sesiones: {ex.Message}", ELogType.Warning, userId: userId).ConfigureAwait(false);
            return (null, "Tiempo de espera agotado.");
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado al obtener sesiones: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return (null, "Error inesperado.");
        }
    }

    public Task<(bool Success, string? ErrorCode, string? ErrorMessage)> RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken) => SendSessionCommandAsync(
        HttpMethod.Delete,
        $"auth/sessions/{Uri.EscapeDataString(sessionId.ToString("D"))}",
        "cerrar sesión",
        "No se ha podido cerrar la sesión.",
        cancellationToken);

    public async Task<(bool Success, string? ErrorMessage)> LogoutAllAsync(CancellationToken cancellationToken)
    {
        var (success, _, errorMessage) = await SendSessionCommandAsync(
            HttpMethod.Post,
            "auth/logout-all",
            "cerrar sesión en todos los dispositivos",
            "No se ha podido cerrar sesión en todos los dispositivos.",
            cancellationToken).ConfigureAwait(false);

        return (success, errorMessage);
    }

    private async Task<(bool Success, string? ErrorCode, string? ErrorMessage)> SendSessionCommandAsync(HttpMethod method, string path, string action, string fallbackMessage, CancellationToken cancellationToken)
    {
        var userId = authSession.UserId;

        try
        {
            using var request = new HttpRequestMessage(method, path);
            using var response = await HttpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var (code, message) = await ReadProblemErrorAsync(response, fallbackMessage).ConfigureAwait(false);
                await _loggerService.SendLog($"Error al {action}. Código: {(int)response.StatusCode}, Error: {code ?? "desconocido"}", ELogType.Warning, userId: userId).ConfigureAwait(false);
                return (false, code, message);
            }

            return (true, null, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión al {action}: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return (false, null, "Error de conexión con el servidor.");
        }
        catch (TaskCanceledException ex)
        {
            await _loggerService.SendLog($"Timeout al {action}: {ex.Message}", ELogType.Warning, userId: userId).ConfigureAwait(false);
            return (false, null, "Tiempo de espera agotado.");
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado al {action}: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return (false, null, "Error inesperado.");
        }
    }
}
