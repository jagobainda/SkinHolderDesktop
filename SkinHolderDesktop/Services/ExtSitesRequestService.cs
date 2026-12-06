using Microsoft.Extensions.DependencyInjection;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface IExtSitesRequestService
{
    public Task<GamerPayItemInfo[]> MakeGamerPayRequestAsync(CancellationToken cancellationToken = default);
    public Task<Dictionary<string, decimal>> MakeCSFloatRequestAsync(CancellationToken cancellationToken = default);
}

public class ExtSitesRequestService([FromKeyedServices("extsites")] HttpClient httpClient,
    [FromKeyedServices("csfloat")] HttpClient csFloatClient, ILoggerService loggerService) : IExtSitesRequestService
{
    private readonly ILoggerService _loggerService = loggerService;
    private readonly HttpClient _client = httpClient;

    public async Task<GamerPayItemInfo[]> MakeGamerPayRequestAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _client.GetAsync("https://api.gamerpay.gg/prices", cancellationToken);
            response.EnsureSuccessStatusCode();
            var jsonContent = await response.Content.ReadAsStringAsync(cancellationToken);

            using var doc = JsonDocument.Parse(jsonContent);

            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                List<GamerPayItemInfo> items = [];

                items.AddRange(from element in doc.RootElement.EnumerateArray()
                               let nombre = element.GetProperty("item").GetString()
                               let precio = element.GetProperty("price").GetDouble()
                               select new GamerPayItemInfo { Name = nombre, Price = (decimal)precio });

                return [.. items];
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException e)
        {
            await _loggerService.SendLog($"Error while making request to GamerPay API: {e.Message}", ELogType.Error);
        }
        catch (JsonException e)
        {
            await _loggerService.SendLog($"Error while parsing JSON from GamerPay API: {e.Message}", ELogType.Error);
        }
        catch (Exception e)
        {
            await _loggerService.SendLog($"Unexpected error: {e.Message}", ELogType.Error);
        }

        return [];
    }

    public async Task<Dictionary<string, decimal>> MakeCSFloatRequestAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Task<JsonDocument>[] downloads =
        [
            GetCSFloatJsonAsync("https://csfloat.com/api/v1/listings/price-list", cancellationToken),
            GetCSFloatJsonAsync("https://csfloat.com/api/v1/meta/exchange-rates", cancellationToken)
        ];

        try
        {
            var documents = await Task.WhenAll(downloads).ConfigureAwait(false);
            var priceList = documents[0].RootElement;
            var exchangeRates = documents[1].RootElement;

            if (priceList.ValueKind != JsonValueKind.Array) throw new JsonException("CSFloat price list must be an array.");

            if (exchangeRates.ValueKind != JsonValueKind.Object ||
                !exchangeRates.TryGetProperty("data", out var rates) || rates.ValueKind != JsonValueKind.Object ||
                !rates.TryGetProperty("eur", out var eurRate) || eurRate.ValueKind != JsonValueKind.Number ||
                !eurRate.TryGetDecimal(out var eur) || eur <= 0)
                throw new JsonException("CSFloat EUR exchange rate must be a positive number.");

            var prices = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in priceList.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object ||
                    !item.TryGetProperty("market_hash_name", out var nameElement) || nameElement.ValueKind != JsonValueKind.String ||
                    !item.TryGetProperty("min_price", out var priceElement) || priceElement.ValueKind != JsonValueKind.Number ||
                    !priceElement.TryGetDecimal(out var minPrice) || minPrice <= 0)
                    continue;

                var name = nameElement.GetString();
                if (string.IsNullOrWhiteSpace(name)) continue;

                prices.TryAdd(name.Trim(), Math.Round(minPrice * eur / 100m, 2));
            }

            cancellationToken.ThrowIfCancellationRequested();
            return prices;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _loggerService.SendLog($"Error while getting prices from CSFloat API: {e.Message}", ELogType.Error).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        }
        finally
        {
            foreach (var download in downloads)
                if (download.IsCompletedSuccessfully) (await download.ConfigureAwait(false)).Dispose();
        }
    }

    private async Task<JsonDocument> GetCSFloatJsonAsync(string url, CancellationToken cancellationToken)
    {
        using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        requestTimeout.CancelAfter(csFloatClient.Timeout);
        var requestToken = requestTimeout.Token;

        using var response = await csFloatClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, requestToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(requestToken).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: requestToken).ConfigureAwait(false);
    }
}
