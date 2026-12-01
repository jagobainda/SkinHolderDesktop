using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Services;

public interface IUserItemService
{
    public Task<List<UserItem>> GetUserItemsAsync(CancellationToken cancellationToken = default);
    public Task<bool> AddUserItemAsync(UserItem userItem);
    public Task<bool> UpdateUserItemAsync(UserItem userItem, int cantidad);
}

public class UserItemService(HttpClient httpClient, JsonSerializerOptions jsonOptions, ILoggerService loggerService) : BaseService(httpClient, jsonOptions), IUserItemService
{
    private readonly ILoggerService _loggerService = loggerService;

    public async Task<List<UserItem>> GetUserItemsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await HttpClient.GetAsync("/UserItems", cancellationToken);

            response.EnsureSuccessStatusCode();
            var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var userItems = await JsonSerializer.DeserializeAsync<List<UserItem>>(contentStream, JsonOptions, cancellationToken);

            return userItems!;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión al obtener los items del usuario: {ex.Message}", ELogType.Error);
            return [];
        }
        catch (JsonException ex)
        {
            await _loggerService.SendLog($"Error parseando items del usuario: {ex.Message}", ELogType.Error);
            return [];
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error al obtener los items del usuario: {ex.Message}", ELogType.Error);
            return [];
        }
    }

    public async Task<bool> AddUserItemAsync(UserItem userItem)
    {
        try
        {
            var content = CreateJsonContent(userItem);

            var response = await HttpClient.PostAsync("/UserItems", content);

            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión al agregar el item del usuario: {ex.Message}", ELogType.Error);
            return false;
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error al agregar el item del usuario: {ex.Message}", ELogType.Error);
            return false;
        }
    }

    public async Task<bool> UpdateUserItemAsync(UserItem userItem, int cantidad)
    {
        try
        {
            var updatedUserItem = new UserItem
            {
                Useritemid = userItem.Useritemid,
                Itemid = userItem.Itemid,
                Userid = userItem.Userid,
                Cantidad = cantidad,
                ItemName = userItem.ItemName
            };

            var content = CreateJsonContent(updatedUserItem);

            var response = await HttpClient.PutAsync($"/UserItems", content);

            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException ex)
        {
            await _loggerService.SendLog($"Error de conexión al actualizar el item del usuario: {ex.Message}", ELogType.Error);
            return false;
        }
        catch (Exception ex)
        {
            await _loggerService.SendLog($"Error al actualizar el item del usuario: {ex.Message}", ELogType.Error);
            return false;
        }
    }
}
