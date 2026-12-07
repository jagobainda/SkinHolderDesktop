using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface IRegistroService
{
    public Task<Registro?> GetLatestRegistroAsync();
    public Task<List<Registro>> GetRegistrosAsync();
    public Task<Registro?> CreateRegistroAsync(IReadOnlyList<NuevoRegistroPrecio> precios, CancellationToken cancellationToken = default);
    public Task<List<RegistroPrecio>> GetRegistroPreciosAsync(long registroId);
    public Task<bool> DeleteRegistroAsync(long registroId);
}

public class RegistroService(HttpClient httpClient, JsonSerializerOptions jsonOptions, ILoggerService loggerService) : BaseService(httpClient, jsonOptions), IRegistroService
{
    private readonly ILoggerService _loggerService = loggerService;

    public async Task<Registro?> GetLatestRegistroAsync()
    {
        try
        {
            var response = await HttpClient.GetAsync("/Registros/last");

            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            response.EnsureSuccessStatusCode();

            var contentStream = await response.Content.ReadAsStreamAsync();
            return await JsonSerializer.DeserializeAsync<Registro>(contentStream, JsonOptions);
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión obteniendo último registro: {ex.Message}", ELogType.Error);
            return null;
        }
        catch (JsonException ex)
        {
            await _loggerService.SendLog($"Error parseando último registro: {ex.Message}", ELogType.Error);
            return null;
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado obteniendo último registro: {ex.Message}", ELogType.Error);
            return null;
        }
    }

    public async Task<List<Registro>> GetRegistrosAsync()
    {
        try
        {
            var response = await HttpClient.GetAsync("/Registros");

            response.EnsureSuccessStatusCode();

            var contentStream = await response.Content.ReadAsStreamAsync();
            var registros = await JsonSerializer.DeserializeAsync<List<Registro>>(contentStream, JsonOptions);

            return registros ?? [];
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión obteniendo registros: {ex.Message}", ELogType.Error);
            return [];
        }
        catch (JsonException ex)
        {
            await _loggerService.SendLog($"Error parseando listado de registros: {ex.Message}", ELogType.Error);
            return [];
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado obteniendo registros: {ex.Message}", ELogType.Error);
            return [];
        }
    }

    public async Task<Registro?> CreateRegistroAsync(IReadOnlyList<NuevoRegistroPrecio> precios, CancellationToken cancellationToken = default)
    {
        try
        {
            var content = CreateJsonContent(new { precios });

            var response = await HttpClient.PostAsync("/Registros", content, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                await _loggerService.SendLog($"No se pudo crear el registro. Código: {(int)response.StatusCode}", ELogType.Warning);
                return null;
            }

            var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<Registro>(contentStream, JsonOptions, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión creando registro: {ex.Message}", ELogType.Error);
            return null;
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado creando registro: {ex.Message}", ELogType.Error);
            return null;
        }
    }

    public async Task<List<RegistroPrecio>> GetRegistroPreciosAsync(long registroId)
    {
        try
        {
            var response = await HttpClient.GetAsync($"/Registros/{registroId}/precios");

            response.EnsureSuccessStatusCode();

            var contentStream = await response.Content.ReadAsStreamAsync();
            var precios = await JsonSerializer.DeserializeAsync<List<RegistroPrecio>>(contentStream, JsonOptions);

            return precios ?? [];
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión obteniendo precios del registro {registroId}: {ex.Message}", ELogType.Error);
            return [];
        }
        catch (JsonException ex)
        {
            await _loggerService.SendLog($"Error parseando precios del registro {registroId}: {ex.Message}", ELogType.Error);
            return [];
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado obteniendo precios del registro {registroId}: {ex.Message}", ELogType.Error);
            return [];
        }
    }

    public async Task<bool> DeleteRegistroAsync(long registroId)
    {
        try
        {
            var response = await HttpClient.DeleteAsync($"/Registros/{registroId}");

            if (!response.IsSuccessStatusCode)
            {
                await _loggerService.SendLog($"No se pudo borrar el registro {registroId}. Código: {(int)response.StatusCode}", ELogType.Warning);
            }

            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión borrando registro {registroId}: {ex.Message}", ELogType.Error);
            return false;
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error inesperado borrando registro {registroId}: {ex.Message}", ELogType.Error);
            return false;
        }
    }
}
