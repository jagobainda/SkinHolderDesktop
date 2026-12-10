using Microsoft.Extensions.DependencyInjection;
using SkinHolderDesktop.Enums;
using System.IO;
using System.Net;
using System.Net.Http;

namespace SkinHolderDesktop.Services;

public interface IExtSitesRequestService
{
    public Task<ExternalMarketPrices> GetMarketPricesAsync(CancellationToken cancellationToken = default);
}

public class ExtSitesRequestService([FromKeyedServices("csfloat")] HttpClient csFloatClient,
    [FromKeyedServices("buff")] HttpClient buffClient, ILoggerService loggerService) : IExtSitesRequestService
{
    private const string CSFloatPriceListUrl = "https://csfloat.com/api/v1/listings/price-list";
    private const string CSFloatExchangeRatesUrl = "https://csfloat.com/api/v1/meta/exchange-rates";
    private const string BuffPriceListUrl = "https://prices.csgotrader.app/latest/buff163.json";
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly ILoggerService _loggerService = loggerService;

    public async Task<ExternalMarketPrices> GetMarketPricesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);

        var eurDownload = DownloadAsync(csFloatClient, CSFloatExchangeRatesUrl, "CSFloat exchange rates", MarketPrices.ParseEurRateAsync, 0m, 1, cancellationToken);
        var csFloatDownload = DownloadAsync(csFloatClient, CSFloatPriceListUrl, "CSFloat", MarketPrices.ParseCSFloatAsync, [], 1, cancellationToken);
        var buffDownload = DownloadAsync(buffClient, BuffPriceListUrl, "Buff", MarketPrices.ParseBuffAsync, [], 2, cancellationToken);

        await Task.WhenAll(eurDownload, csFloatDownload, buffDownload).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        var eur = await eurDownload.ConfigureAwait(false);
        if (eur <= 0) return ExternalMarketPrices.Empty;

        return new ExternalMarketPrices(new MarketPriceIndex(await csFloatDownload.ConfigureAwait(false), eur), new MarketPriceIndex(await buffDownload.ConfigureAwait(false), eur));
    }

    private async Task<T> DownloadAsync<T>(HttpClient client, string url, string source, Func<Stream, CancellationToken, Task<T>> parse, T fallback, int maxAttempts, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            HttpStatusCode? statusCode = null;
            try
            {
                using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                requestTimeout.CancelAfter(client.Timeout);
                var requestToken = requestTimeout.Token;

                using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, requestToken).ConfigureAwait(false);
                statusCode = response.StatusCode;
                response.EnsureSuccessStatusCode();

                await using var stream = await response.Content.ReadAsStreamAsync(requestToken).ConfigureAwait(false);
                var result = await parse(stream, requestToken).ConfigureAwait(false);
                requestToken.ThrowIfCancellationRequested();
                return result;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e) when (attempt < maxAttempts && IsTransient(e))
            {
                await Task.Delay(RetryDelay, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                cancellationToken.ThrowIfCancellationRequested();
                statusCode ??= (e as HttpRequestException)?.StatusCode;
                var status = statusCode is { } code ? $"{(int)code}" : "sin-respuesta";
                var category = e switch
                {
                    OperationCanceledException => "timeout",
                    HttpRequestException { StatusCode: not null } => "http",
                    HttpRequestException or IOException => "red",
                    MissingEurRateException => "sin-eur",
                    _ => "json"
                };
                await _loggerService.SendLog($"{source}: HTTP {status}, {category}", ELogType.Error, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                return fallback;
            }
        }
    }

    private static bool IsTransient(Exception e) =>
        e is HttpRequestException { StatusCode: null or >= HttpStatusCode.InternalServerError } or IOException or OperationCanceledException;
}
