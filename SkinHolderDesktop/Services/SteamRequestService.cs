using Microsoft.Extensions.DependencyInjection;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface ISteamRequestService
{
    public Task<SteamItemInfo> MakeRequestAsync(string marketHashName, string country = "ES", int currency = 3, int appId = 730, CancellationToken cancellationToken = default);
}

public class SteamRequestService([FromKeyedServices("steam")] HttpClient httpClient, ILoggerService loggerService) : ISteamRequestService
{
    private const string BaseUrl = "https://steamcommunity.com/market/priceoverview/?country={0}&currency={1}&appid={2}&market_hash_name={3}";
    private const int MaxRateLimitWaits = 3;
    private const int MaxTransientAttempts = 3;
    private static readonly TimeSpan MinRequestInterval = TimeSpan.FromMilliseconds(3400);
    private static readonly TimeSpan RateLimitDelay = TimeSpan.FromSeconds(65);
    private static readonly TimeSpan TransientDelay = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _requestLock = new(1, 1);
    private long? _lastRequestStart;

    public async Task<SteamItemInfo> MakeRequestAsync(string marketHashName, string country = "ES", int currency = 3, int appId = 730, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);

        var url = string.Format(BaseUrl, country, currency, appId, Uri.EscapeDataString(marketHashName));
        var rateLimitWaits = 0;
        var transientAttempts = 0;

        while (true)
        {
            HttpStatusCode? statusCode = null;
            string failure;

            try
            {
                using var response = await SendThrottledAsync(url, cancellationToken).ConfigureAwait(false);

                if (response.IsSuccessStatusCode) return ParseItemInfo(marketHashName, await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));

                statusCode = response.StatusCode;
                failure = $"Código: {(int)response.StatusCode}";
            }
            catch (HttpRequestException ex)
            {
                failure = $"Error de conexión: {ex.Message}";
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                failure = "Timeout";
            }

            if (statusCode == HttpStatusCode.TooManyRequests)
            {
                if (rateLimitWaits == MaxRateLimitWaits) return await FailAsync(marketHashName, failure, cancellationToken).ConfigureAwait(false);

                rateLimitWaits++;
                await loggerService.SendLog($"Steam ha limitado las peticiones para '{marketHashName}'. Espera {rateLimitWaits}/{MaxRateLimitWaits} de {RateLimitDelay.TotalSeconds} s.", ELogType.Warning, cancellationToken).ConfigureAwait(false);
                await Task.Delay(RateLimitDelay, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (++transientAttempts == MaxTransientAttempts) return await FailAsync(marketHashName, failure, cancellationToken).ConfigureAwait(false);

            await Task.Delay(TransientDelay, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<HttpResponseMessage> SendThrottledAsync(string url, CancellationToken cancellationToken)
    {
        await _requestLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            while (TimeUntilNextRequest() is var wait && wait > TimeSpan.Zero)
                await Task.Delay(wait, cancellationToken).ConfigureAwait(false);

            _lastRequestStart = Stopwatch.GetTimestamp();
            return await httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _requestLock.Release();
        }
    }

    private TimeSpan TimeUntilNextRequest() => _lastRequestStart is { } lastStart ? MinRequestInterval - Stopwatch.GetElapsedTime(lastStart) : TimeSpan.Zero;

    private async Task<SteamItemInfo> FailAsync(string marketHashName, string failure, CancellationToken cancellationToken)
    {
        await loggerService.SendLog($"No se ha podido obtener el precio de Steam para '{marketHashName}'. {failure}", ELogType.Error, cancellationToken).ConfigureAwait(false);

        return new SteamItemInfo { HashName = marketHashName, Price = -1, IsError = true };
    }

    private static SteamItemInfo ParseItemInfo(string marketHashName, string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;

            if (root.ValueKind == JsonValueKind.Object)
            {
                if (ParsePositivePrice(root, "lowest_price") is { } lowestPrice) return new SteamItemInfo { HashName = marketHashName, Price = lowestPrice };

                if (ParsePositivePrice(root, "median_price") is { } medianPrice) return new SteamItemInfo { HashName = marketHashName, Price = medianPrice, IsWarning = true };
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
        }

        return new SteamItemInfo { HashName = marketHashName, Price = -1, IsWarning = true };
    }

    private static decimal? ParsePositivePrice(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var element) || element.ValueKind != JsonValueKind.String) return null;

        var normalized = new string([.. (element.GetString() ?? string.Empty).Where(c => char.IsAsciiDigit(c) || c is ',' or '.' or '-')])
            .Replace("--", "00")
            .Replace(".", string.Empty)
            .Replace(',', '.');

        return decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) && price > 0 ? price : null;
    }
}
