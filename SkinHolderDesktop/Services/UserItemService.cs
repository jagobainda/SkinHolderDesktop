using SkinHolderDesktop.Core;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface IUserItemService
{
    public Task<List<UserItem>?> GetUserItemsAsync(CancellationToken cancellationToken = default);
    public Task<(bool Success, bool NotFound, string? ErrorMessage)> AddUserItemAsync(int itemId, int cantidad, decimal? precioMedioCompra);
    public Task<(bool Success, bool NotFound, string? ErrorMessage)> UpdateUserItemAsync(long userItemId, int cantidad, decimal? precioMedioCompra);
    public Task<(bool Success, bool NotFound, string? ErrorMessage)> DeleteUserItemAsync(long userItemId);
}

public class UserItemService(HttpClient httpClient, JsonSerializerOptions jsonOptions, ILoggerService loggerService, IAuthSession authSession) : BaseService(httpClient, jsonOptions), IUserItemService
{
    private readonly ILoggerService _loggerService = loggerService;

    public async Task<List<UserItem>?> GetUserItemsAsync(CancellationToken cancellationToken = default)
    {
        var userId = authSession.UserId;

        try
        {
            var response = await HttpClient.GetAsync("/UserItems", cancellationToken).ConfigureAwait(false);

            response.EnsureSuccessStatusCode();
            var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var userItems = await JsonSerializer.DeserializeAsync<List<UserItem>>(contentStream, JsonOptions, cancellationToken).ConfigureAwait(false);

            return userItems ?? [];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión al obtener los items del usuario: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
        catch (JsonException ex)
        {
            await _loggerService.SendLog($"Error parseando items del usuario: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error al obtener los items del usuario: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return null;
        }
    }

    public Task<(bool Success, bool NotFound, string? ErrorMessage)> AddUserItemAsync(int itemId, int cantidad, decimal? precioMedioCompra) =>
        SendAsync(() => HttpClient.PostAsync("/UserItems", CreateJsonContent(new { itemId, cantidad, precioMedioCompra })), "agregar", "Error al agregar el item.");

    public Task<(bool Success, bool NotFound, string? ErrorMessage)> UpdateUserItemAsync(long userItemId, int cantidad, decimal? precioMedioCompra) =>
        SendAsync(() => HttpClient.PutAsync($"/UserItems/{userItemId}", CreateJsonContent(new { cantidad, precioMedioCompra })), "actualizar", "Error al actualizar el item.");

    public Task<(bool Success, bool NotFound, string? ErrorMessage)> DeleteUserItemAsync(long userItemId) =>
        SendAsync(() => HttpClient.DeleteAsync($"/UserItems/{userItemId}"), "borrar", "Error al borrar el item.");

    private async Task<(bool Success, bool NotFound, string? ErrorMessage)> SendAsync(Func<Task<HttpResponseMessage>> send, string action, string fallbackMessage)
    {
        var userId = authSession.UserId;

        try
        {
            using var response = await send().ConfigureAwait(false);

            if (response.IsSuccessStatusCode) return (true, false, null);

            var message = response.StatusCode switch
            {
                HttpStatusCode.Conflict => "Ya tienes ese item.",
                HttpStatusCode.NotFound => "Ese item ya no está en tu inventario.",
                _ => (await ReadProblemErrorAsync(response, fallbackMessage).ConfigureAwait(false)).Message
            };

            await _loggerService.SendLog($"No se pudo {action} el item del usuario. Código: {(int)response.StatusCode}", ELogType.Warning, userId: userId).ConfigureAwait(false);
            return (false, response.StatusCode == HttpStatusCode.NotFound, message);
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión al {action} el item del usuario: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return (false, false, fallbackMessage);
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error al {action} el item del usuario: {ex.Message}", ELogType.Error, userId: userId).ConfigureAwait(false);
            return (false, false, fallbackMessage);
        }
    }
}
