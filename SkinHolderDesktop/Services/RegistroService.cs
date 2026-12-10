using SkinHolderDesktop.Core;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface IRegistroService
{
    public Task<Registro?> GetLatestRegistroAsync();
    public Task<List<Registro>?> GetRegistrosAsync(CancellationToken cancellationToken = default);
    public Task<Registro?> CreateRegistroAsync(IReadOnlyList<NuevoRegistroPrecio> precios, CancellationToken cancellationToken = default);
    public Task<List<RegistroPrecio>> GetRegistroPreciosAsync(long registroId, CancellationToken cancellationToken = default);
    public Task<bool> DeleteRegistroAsync(long registroId);
}

public class RegistroService(HttpClient httpClient, JsonSerializerOptions jsonOptions, ILoggerService loggerService, IAuthSession authSession) : BaseService(httpClient, jsonOptions), IRegistroService
{
    private readonly ILoggerService _loggerService = loggerService;

    public async Task<Registro?> GetLatestRegistroAsync()
    {
        var userId = authSession.UserId;

        try
        {
            var response = await HttpClient.GetAsync("/Registros/last").ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            response.EnsureSuccessStatusCode();

            var contentStream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            return await JsonSerializer.DeserializeAsync<Registro>(contentStream, JsonOptions).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión obteniendo último registro: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
        catch (JsonException ex)
        {
            await _loggerService.SendLog($"Error parseando último registro: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado obteniendo último registro: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
    }

    public async Task<List<Registro>?> GetRegistrosAsync(CancellationToken cancellationToken = default)
    {
        var userId = authSession.UserId;

        try
        {
            var response = await HttpClient.GetAsync("/Registros", cancellationToken).ConfigureAwait(false);

            response.EnsureSuccessStatusCode();

            var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var registros = await JsonSerializer.DeserializeAsync<List<Registro>>(contentStream, JsonOptions, cancellationToken).ConfigureAwait(false);

            return registros ?? [];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión obteniendo registros: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
        catch (JsonException ex)
        {
            await _loggerService.SendLog($"Error parseando listado de registros: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado obteniendo registros: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
    }

    public async Task<Registro?> CreateRegistroAsync(IReadOnlyList<NuevoRegistroPrecio> precios, CancellationToken cancellationToken = default)
    {
        var userId = authSession.UserId;

        try
        {
            var content = CreateJsonContent(new { precios });

            var response = await HttpClient.PostAsync("/Registros", content, cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                await _loggerService.SendLog($"No se pudo crear el registro. Código: {(int)response.StatusCode}", ELogType.Warning, userId: userId).ConfigureAwait(false);
                return null;
            }

            var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            return await JsonSerializer.DeserializeAsync<Registro>(contentStream, JsonOptions, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión creando registro: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado creando registro: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
    }

    public async Task<List<RegistroPrecio>> GetRegistroPreciosAsync(long registroId, CancellationToken cancellationToken = default)
    {
        var userId = authSession.UserId;

        try
        {
            var response = await HttpClient.GetAsync($"/Registros/{registroId}/precios", cancellationToken).ConfigureAwait(false);

            response.EnsureSuccessStatusCode();

            var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var precios = await JsonSerializer.DeserializeAsync<List<RegistroPrecio>>(contentStream, JsonOptions, cancellationToken).ConfigureAwait(false);

            return precios ?? [];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión obteniendo precios del registro {registroId}: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return [];
        }
        catch (JsonException ex)
        {
            await _loggerService.SendLog($"Error parseando precios del registro {registroId}: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return [];
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado obteniendo precios del registro {registroId}: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return [];
        }
    }

    public async Task<bool> DeleteRegistroAsync(long registroId)
    {
        var userId = authSession.UserId;

        try
        {
            var response = await HttpClient.DeleteAsync($"/Registros/{registroId}").ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                await _loggerService.SendLog($"No se pudo borrar el registro {registroId}. Código: {(int)response.StatusCode}", ELogType.Warning, userId: userId).ConfigureAwait(false);
            }

            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión borrando registro {registroId}: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return false;
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado borrando registro {registroId}: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return false;
        }
    }
}
