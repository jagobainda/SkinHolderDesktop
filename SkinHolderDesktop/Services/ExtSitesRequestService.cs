using Microsoft.Extensions.DependencyInjection;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface IExtSitesRequestService
{
    public Task<GamerPayItemInfo[]> MakeGamerPayRequestAsync(CancellationToken cancellationToken = default);
}

public class ExtSitesRequestService([FromKeyedServices("extsites")] HttpClient httpClient, ILoggerService loggerService) : IExtSitesRequestService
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
}
