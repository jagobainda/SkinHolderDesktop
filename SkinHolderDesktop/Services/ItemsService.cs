using CommunityToolkit.Mvvm.Messaging;
using SkinHolderDesktop.Core;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface IItemsService
{
    public Task<IReadOnlyList<Item>> GetItemsAsync(CancellationToken cancellationToken = default);
}

public class ItemsService : BaseService, IItemsService, IRecipient<SessionClearedMessage>
{
    private readonly ILoggerService _loggerService;
    private readonly Lock _catalogLock = new();
    private CancellationTokenSource _sessionCancellation = new();
    private Task<List<Item>?>? _catalog;

    public ItemsService(HttpClient httpClient, JsonSerializerOptions jsonOptions, ILoggerService loggerService, IMessenger messenger) : base(httpClient, jsonOptions)
    {
        _loggerService = loggerService;
        messenger.Register(this);
    }

    public async Task<IReadOnlyList<Item>> GetItemsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Task<List<Item>?> catalog;
        CancellationToken sessionToken;
        lock (_catalogLock)
        {
            sessionToken = _sessionCancellation.Token;
            catalog = _catalog ??= StartDownload(sessionToken);
        }

        var items = await catalog.WaitAsync(cancellationToken).ConfigureAwait(false);
        sessionToken.ThrowIfCancellationRequested();
        return items ?? [];
    }

    public void Receive(SessionClearedMessage message)
    {
        CancellationTokenSource previousSession;
        lock (_catalogLock)
        {
            previousSession = _sessionCancellation;
            _sessionCancellation = new();
            _catalog = null;
        }

        using (previousSession)
            previousSession.Cancel();
    }

    private Task<List<Item>?> StartDownload(CancellationToken sessionToken)
    {
        var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(sessionToken);
        requestTimeout.CancelAfter(HttpClient.Timeout);
        return Task.Run(async () =>
        {
            using (requestTimeout)
                return await DownloadItemsAsync(sessionToken, requestTimeout.Token).ConfigureAwait(false);
        });
    }

    private async Task<List<Item>?> DownloadItemsAsync(CancellationToken sessionToken, CancellationToken requestToken)
    {
        List<Item>? items = null;

        try
        {
            items = await ReadCatalogAsync(requestToken).ConfigureAwait(false);
            return items;
        }
        catch (OperationCanceledException) when (!sessionToken.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            if (items is null)
            {
                lock (_catalogLock)
                    if (sessionToken == _sessionCancellation.Token) _catalog = null;
            }
        }
    }

    private async Task<List<Item>?> ReadCatalogAsync(CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var response = await HttpClient.GetAsync("/Items", HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var items = await JsonSerializer.DeserializeAsync<List<Item>>(contentStream, JsonOptions, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return items;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await _loggerService.SendLog($"Error al obtener el catálogo de items: {ex.Message}", ELogType.Error, cancellationToken).ConfigureAwait(false);
            return null;
        }
    }
}
