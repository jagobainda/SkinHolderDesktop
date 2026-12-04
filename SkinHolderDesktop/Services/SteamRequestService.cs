using Microsoft.Extensions.DependencyInjection;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface ISteamRequestService
{
    public Task<SteamItemInfo> MakeRequestAsync(string marketHashName, string country = "ES", int currency = 3, int appId = 730, CancellationToken cancellationToken = default);
}

public class SteamRequestService([FromKeyedServices("steam")] HttpClient httpClient, ILoggerService loggerService) : ISteamRequestService
{
    private const int MaxRetryAttempts = 5;
    private readonly HttpClient _client = httpClient;
    private const string BaseUrl = "https://steamcommunity.com/market/priceoverview/?country={0}&currency={1}&appid={2}&market_hash_name={3}";

    private readonly ILoggerService _loggerService = loggerService;

    public async Task<SteamItemInfo> MakeRequestAsync(string marketHashName, string country = "ES", int currency = 3, int appId = 730, CancellationToken cancellationToken = default)
    {
        var url = string.Format(BaseUrl, country, currency, appId, marketHashName);
        var attempts = 0;

        while (attempts <= MaxRetryAttempts)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var response = await _client.GetAsync(url, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

                    return new SteamItemInfo
                    {
                        HashName = marketHashName,
                        Price = await ExtractPriceFromJson(responseContent),
                        IsError = false,
                        IsWarning = attempts != 0
                    };
                }

                await _loggerService.SendLog($"Respuesta no satisfactoria de Steam para '{marketHashName}'. Código: {(int)response.StatusCode}. Intento {attempts + 1}/{MaxRetryAttempts + 1}", ELogType.Warning);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (HttpRequestException ex)
            {
                await _loggerService.SendLog($"Error de conexión con Steam API para '{marketHashName}': {ex.Message}", ELogType.Error);
            }
            catch (TaskCanceledException ex)
            {
                await _loggerService.SendLog($"Timeout con Steam API para '{marketHashName}': {ex.Message}", ELogType.Warning);
            }
            catch (Exception ex)
            {
                await _loggerService.SendLog($"Error inesperado en Steam API para '{marketHashName}': {ex.Message}", ELogType.Error);
            }

            attempts++;
            if (attempts <= MaxRetryAttempts) await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }

        return new SteamItemInfo
        {
            HashName = marketHashName,
            Price = -1,
            IsError = true,
            IsWarning = false
        };
    }

    private async Task<decimal> ExtractPriceFromJson(string input)
    {
        if (string.IsNullOrEmpty(input)) return -1m;

        try
        {
            using var doc = JsonDocument.Parse(input);

            if (!doc.RootElement.TryGetProperty("lowest_price", out var lowestPriceElement)) return -1m;

            var priceString = lowestPriceElement.GetString()?
                .Replace("-", "0")
                .Replace("€", "") ?? string.Empty;

            return decimal.TryParse(priceString, out var price) ? price : -1m;
        }
        catch (JsonException ex)
        {
            await _loggerService.SendLog($"Error parsing JSON response: {ex.Message}", ELogType.Error);
            return -1m;
        }
    }
}
