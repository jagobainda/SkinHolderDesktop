using SkinHolderDesktop.Core;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface ILoggerService
{
    public Task SendLog(string message, ELogType logType, CancellationToken cancellationToken = default, int? userId = null);
}

public class LoggerService(HttpClient httpClient, JsonSerializerOptions jsonOptions, IAuthSession authSession) : BaseService(httpClient, jsonOptions), ILoggerService
{

    public async Task SendLog(string message, ELogType logType, CancellationToken cancellationToken = default, int? userId = null)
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

            using var request = new HttpRequestMessage(HttpMethod.Post, "/Log/AddLog") { Content = CreateJsonContent(log) };
            if (userId is not null) request.Options.Set(AuthHandler.ExpectedUserId, userId.Value);

            using var response = await HttpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            cancellationToken.ThrowIfCancellationRequested();
            Debug.WriteLine("Error en el reporte de errores");
        }
    }
}
