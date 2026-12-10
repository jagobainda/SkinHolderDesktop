using Microsoft.Extensions.DependencyInjection;
using SkinHolderDesktop.Core;
using SkinHolderDesktop.Models.Auth;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public enum RefreshOutcome
{
    Success,
    Unauthorized,
    Failed
}

public interface ILoginService
{
    public Task<(bool Success, string? ErrorMessage)> LoginAsync(string username, string password, bool keepSignedIn);
    public Task<(bool Restored, string? ErrorMessage)> TryRestoreSessionAsync();
    public Task<RefreshOutcome> RefreshAsync();
    public Task PendingRevocation { get; }
    public Task LogoutAsync();
    public void ClearLocalSession(bool clearLastUsername = false);
}

public class LoginService(
    [FromKeyedServices("auth")] HttpClient httpClient,
    JsonSerializerOptions jsonOptions,
    IAuthSession authSession,
    ISessionStorage sessionStorage) : BaseService(httpClient, jsonOptions), ILoginService
{
    private const string ClientType = "desktop";
    private readonly Lock _sessionStateLock = new();

    public Task PendingRevocation { get; private set; } = Task.CompletedTask;

    public async Task<(bool Success, string? ErrorMessage)> LoginAsync(string username, string password, bool keepSignedIn)
    {
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);

        var payload = new
        {
            username,
            password,
            client = ClientType,
            deviceName = Environment.MachineName
        };

        try
        {
            using var content = CreateJsonContent(payload);
            using var response = await HttpClient.PostAsync("auth/login", content).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var (_, message) = await ReadProblemErrorAsync(response, "Usuario o contraseña incorrectos.").ConfigureAwait(false);
                return (false, message);
            }

            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var data = JsonSerializer.Deserialize<TokenResponse>(json, JsonOptions);

            if (!IsValidTokenResponse(data))
                return (false, "Respuesta inválida del servidor.");

            string? previousRefreshToken;
            lock (_sessionStateLock)
            {
                previousRefreshToken = sessionStorage.GetRefreshToken();
            }

            if (!string.IsNullOrWhiteSpace(previousRefreshToken) &&
                !string.Equals(previousRefreshToken, data.RefreshToken, StringComparison.Ordinal))
                await RevokeRefreshTokenAsync(previousRefreshToken).ConfigureAwait(false);

            lock (_sessionStateLock)
            {
                sessionStorage.Save(data.User.Username, keepSignedIn ? data.RefreshToken : null);
                authSession.SetSession(data, keepSignedIn);
            }

            return (true, null);
        }
        catch (HttpRequestException)
        {
            return (false, "Error de conexión con el servidor.");
        }
        catch (JsonException)
        {
            return (false, "Error interpretando la respuesta.");
        }
        catch (TaskCanceledException)
        {
            return (false, "Tiempo de espera agotado al iniciar sesión.");
        }
        catch (Exception)
        {
            return (false, "Error inesperado durante el login.");
        }
    }

    public async Task<(bool Restored, string? ErrorMessage)> TryRestoreSessionAsync()
    {
        var savedRefreshToken = sessionStorage.GetRefreshToken();
        if (string.IsNullOrWhiteSpace(savedRefreshToken))
            return (false, null);

        var outcome = await RefreshWithTokenAsync(savedRefreshToken, keepSignedIn: true, requireMatchingCurrentToken: false).ConfigureAwait(false);
        if (outcome == RefreshOutcome.Success)
            return (true, null);

        if (outcome == RefreshOutcome.Unauthorized)
        {
            ClearLocalSession();
            return (false, null);
        }

        return (false, "No se pudo conectar con el servidor para restaurar la sesión.");
    }

    public Task<RefreshOutcome> RefreshAsync()
    {
        string? currentRefreshToken;
        bool keepSignedIn;
        lock (_sessionStateLock)
        {
            currentRefreshToken = authSession.RefreshToken;
            keepSignedIn = authSession.KeepSignedIn;
        }

        if (string.IsNullOrWhiteSpace(currentRefreshToken))
            return Task.FromResult(RefreshOutcome.Unauthorized);

        return RefreshWithTokenAsync(currentRefreshToken, keepSignedIn, requireMatchingCurrentToken: true);
    }

    public Task LogoutAsync()
    {
        lock (_sessionStateLock)
        {
            var refreshToken = authSession.RefreshToken;
            ClearLocalSessionCore(clearLastUsername: false);

            return PendingRevocation = Task.WhenAll(PendingRevocation, RevokeRefreshTokenAsync(refreshToken));
        }
    }

    private async Task RevokeRefreshTokenAsync(string? refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return;

        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var content = CreateJsonContent(new { refreshToken });
            using var response = await HttpClient.PostAsync("auth/logout", content, cts.Token).ConfigureAwait(false);
        }
        catch
        {
        }
    }

    public void ClearLocalSession(bool clearLastUsername = false)
    {
        lock (_sessionStateLock)
        {
            ClearLocalSessionCore(clearLastUsername);
        }
    }

    private void ClearLocalSessionCore(bool clearLastUsername)
    {
        authSession.Clear();

        if (clearLastUsername)
            sessionStorage.ClearAll();
        else
            sessionStorage.ClearRefreshToken();
    }

    private async Task<RefreshOutcome> RefreshWithTokenAsync(string refreshToken, bool keepSignedIn, bool requireMatchingCurrentToken)
    {
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);

        try
        {
            using var content = CreateJsonContent(new { refreshToken });
            using var response = await HttpClient.PostAsync("auth/refresh", content).ConfigureAwait(false);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest)
                return RefreshOutcome.Unauthorized;

            if (!response.IsSuccessStatusCode)
                return RefreshOutcome.Failed;

            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var data = JsonSerializer.Deserialize<TokenResponse>(json, JsonOptions);

            if (!IsValidTokenResponse(data))
                return RefreshOutcome.Failed;

            lock (_sessionStateLock)
            {
                if (requireMatchingCurrentToken && !string.Equals(authSession.RefreshToken, refreshToken, StringComparison.Ordinal))
                    return RefreshOutcome.Failed;

                if (keepSignedIn)
                    sessionStorage.Save(data.User.Username, data.RefreshToken);

                authSession.SetSession(data, keepSignedIn);
            }

            return RefreshOutcome.Success;
        }
        catch
        {
            return RefreshOutcome.Failed;
        }
    }

    private static bool IsValidTokenResponse([NotNullWhen(true)] TokenResponse? data) =>
        data is not null &&
        !string.IsNullOrWhiteSpace(data.AccessToken) &&
        !string.IsNullOrWhiteSpace(data.RefreshToken);
}
