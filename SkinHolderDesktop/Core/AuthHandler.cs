using SkinHolderDesktop.Services;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

namespace SkinHolderDesktop.Core;

public class AuthHandler(IAuthSession authSession, ILoginService loginService, IWindowService windowService) : DelegatingHandler
{
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var tokenUsed = authSession.Token;
        if (!string.IsNullOrEmpty(tokenUsed))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenUsed);
            if (request.Content is not null)
                await request.Content.LoadIntoBufferAsync(cancellationToken);
        }

        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode != HttpStatusCode.Unauthorized || string.IsNullOrEmpty(tokenUsed))
            return response;

        string? newToken;
        try
        {
            newToken = await TryRefreshAsync(tokenUsed, cancellationToken).WaitAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch
        {
            response.Dispose();
            throw;
        }

        if (string.IsNullOrEmpty(newToken))
            return response;

        response.Dispose();

        using var retryRequest = await CloneRequestAsync(request, newToken, cancellationToken);
        var retryResponse = await base.SendAsync(retryRequest, cancellationToken);

        try
        {
            if (retryResponse.StatusCode == HttpStatusCode.Unauthorized)
                await ExpireSessionAsync(newToken, cancellationToken);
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
        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            var currentToken = authSession.Token;
            if (!string.IsNullOrEmpty(currentToken) && !string.Equals(currentToken, failedToken, StringComparison.Ordinal))
                return currentToken;

            if (!authSession.IsAuthenticated || string.IsNullOrEmpty(authSession.RefreshToken))
                return null;

            var outcome = await loginService.RefreshAsync();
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
        await _refreshLock.WaitAsync(cancellationToken);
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
            var bytes = await original.Content.ReadAsByteArrayAsync(cancellationToken);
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
