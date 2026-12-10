using SkinHolderDesktop.Services;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

namespace SkinHolderDesktop.Core;

public class AuthHandler(IAuthSession authSession, ILoginService loginService, IWindowService windowService) : DelegatingHandler
{
    public static readonly HttpRequestOptionsKey<int> ExpectedUserId = new(nameof(ExpectedUserId));

    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var userId = authSession.UserId;
        var tokenUsed = authSession.Token;

        if (request.Options.TryGetValue(ExpectedUserId, out var expectedUserId) && authSession.UserId != expectedUserId)
            throw new OperationCanceledException();

        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);

        if (!string.IsNullOrEmpty(tokenUsed))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenUsed);
            if (request.Content is not null)
                await request.Content.LoadIntoBufferAsync(cancellationToken).ConfigureAwait(false);
        }

        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode != HttpStatusCode.Unauthorized || string.IsNullOrEmpty(tokenUsed))
            return response;

        string? newToken;
        try
        {
            newToken = await TryRefreshAsync(tokenUsed, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch
        {
            response.Dispose();
            throw;
        }

        if (string.IsNullOrEmpty(newToken) || authSession.UserId != userId)
            return response;

        response.Dispose();

        using var retryRequest = await CloneRequestAsync(request, newToken, cancellationToken).ConfigureAwait(false);
        var retryResponse = await base.SendAsync(retryRequest, cancellationToken).ConfigureAwait(false);

        try
        {
            if (retryResponse.StatusCode == HttpStatusCode.Unauthorized)
                await ExpireSessionAsync(newToken, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            retryResponse.Dispose();
            throw;
        }

        return retryResponse;
    }

    private async Task<string?> TryRefreshAsync(string failedToken, CancellationToken cancellationToken)
    {
        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var currentToken = authSession.Token;
            if (!string.IsNullOrEmpty(currentToken) && !string.Equals(currentToken, failedToken, StringComparison.Ordinal))
                return currentToken;

            if (!authSession.IsAuthenticated || string.IsNullOrEmpty(authSession.RefreshToken))
                return null;

            var outcome = await loginService.RefreshAsync().ConfigureAwait(false);
            if (outcome == RefreshOutcome.Success)
                return authSession.Token;

            if (outcome == RefreshOutcome.Unauthorized && string.Equals(authSession.Token, failedToken, StringComparison.Ordinal))
                ExpireSessionCore();

            return null;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private async Task ExpireSessionAsync(string failedToken, CancellationToken cancellationToken)
    {
        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (authSession.IsAuthenticated && string.Equals(authSession.Token, failedToken, StringComparison.Ordinal))
                ExpireSessionCore();
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private void ExpireSessionCore()
    {
        loginService.ClearLocalSession();
        windowService.ShowLoginWindow("Sesión expirada");
    }

    private static async Task<HttpRequestMessage> CloneRequestAsync(HttpRequestMessage original, string accessToken, CancellationToken cancellationToken)
    {
        var clone = new HttpRequestMessage(original.Method, original.RequestUri)
        {
            Version = original.Version,
            VersionPolicy = original.VersionPolicy
        };

        foreach (var header in original.Headers)
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);

        clone.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var cloneOptions = (IDictionary<string, object?>)clone.Options;
        foreach (var option in original.Options)
            cloneOptions[option.Key] = option.Value;

        if (original.Content is not null)
        {
            var bytes = await original.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            var content = new ByteArrayContent(bytes);
            foreach (var header in original.Content.Headers)
                content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            clone.Content = content;
        }

        return clone;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _refreshLock.Dispose();
        base.Dispose(disposing);
    }
}
