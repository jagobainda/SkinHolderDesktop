using SkinHolderDesktop.Core;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface ILoggerService
{
    public Task SendLog(string message, ELogType logType, CancellationToken cancellationToken = default);
}

public class LoggerService(HttpClient httpClient, JsonSerializerOptions jsonOptions, IAuthSession authSession) : BaseService(httpClient, jsonOptions), ILoggerService
{

    public async Task SendLog(string message, ELogType logType, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!authSession.IsAuthenticated) return;

        try
        {
            var log = new Logger
            {
                LogDescription = message,
                LogPlaceId = (int)ELogPlace.Desktop,
                LogTypeId = (int)logType
            };

            using var content = CreateJsonContent(log);
            using var response = await HttpClient.PostAsync("/Log/AddLog", content, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            cancellationToken.ThrowIfCancellationRequested();
            Debug.WriteLine("Error en el reporte de errores");
        }
    }
}
