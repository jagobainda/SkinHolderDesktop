using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using SkinHolderDesktop.Core;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using SkinHolderDesktop.Services;
using SkinHolderDesktop.ViewModels.Shared;
using SkinHolderDesktop.Views.Shared;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace SkinHolderDesktop.ViewModels;

public partial class RegistrosViewModel(IRegistroService registroService, IItemPrecioService itemPrecioService, IUserItemService userItemService, ISteamRequestService steamRequestService,
    IExtSitesRequestService extSitesRequestService, ILoggerService loggerService, IAuthSession authSession, IMessenger messenger,
    Func<RegistroDetailsViewModel> detailsViewModelFactory, Func<RegistroDetails> detailsWindowFactory, Func<RegistroListViewModel> listViewModelFactory, Func<RegistroList> listWindowFactory) : ObservableObject, IDisposable
{
    private readonly CancellationTokenSource _cts = new();

    private List<UserItem> _userItems = [];

    private Registro _registro = new();

    private List<ItemPrecio> _itemPrecios = [];

    private bool _disposed;

    [ObservableProperty] public partial decimal TotalSteam { get; set; } = 0.0m;
    [ObservableProperty] public partial decimal TotalGamerPay { get; set; } = 0.0m;
    [ObservableProperty] public partial decimal TotalCSFloat { get; set; } = 0.0m;
    [ObservableProperty] public partial int ProgresoSteam { get; set; } = 0;
    [ObservableProperty] public partial int ProgresoGamerPay { get; set; } = 0;
    [ObservableProperty] public partial int ProgresoCSFloat { get; set; } = 0;
    [ObservableProperty] public partial int TotalItems { get; set; } = 0;
    [ObservableProperty] public partial int ItemsNoListadosGamerPay { get; set; } = 0;
    [ObservableProperty] public partial int ItemsWarningSteam { get; set; } = 0;
    [ObservableProperty] public partial int ItemsErrorSteam { get; set; } = 0;

    [ObservableProperty] public partial bool DetallesSteamEnabled { get; set; } = false;
    [ObservableProperty] public partial bool DetallesGamerPayEnabled { get; set; } = false;
    [ObservableProperty] public partial bool DetallesCSFloatEnabled { get; set; } = false;
    [ObservableProperty] public partial bool BotonesHabilitados { get; set; } = true;

    [RelayCommand]
    private async Task ConsultarAsync() => await EjecutarConsulta(async ct =>
                                                {
                                                    await ObtenerUserItems(ct);

                                                    TotalItems = _userItems.Count;

                                                    await ObtenerPrecios(ct);
                                                });

    private async Task EjecutarConsulta(Func<CancellationToken, Task> accion)
    {
        if (_disposed) return;

        var ct = _cts.Token;
        var sessionUserId = authSession.UserId;

        BotonesHabilitados = false;
        DetallesSteamEnabled = false;
        DetallesGamerPayEnabled = false;
        DetallesCSFloatEnabled = false;

        try
        {
            ct.ThrowIfCancellationRequested();
            Reset();
            await accion(ct);
            ct.ThrowIfCancellationRequested();
            await GuardarRegistro(sessionUserId, ct);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (!ct.IsCancellationRequested)
                await loggerService.SendLog($"Error al consultar precios: {ex.Message}", ELogType.Error);
        }
        finally
        {
            if (!_disposed)
            {
                BotonesHabilitados = true;
                DetallesSteamEnabled = TotalSteam > 0;
                DetallesGamerPayEnabled = TotalGamerPay > 0;
                DetallesCSFloatEnabled = TotalCSFloat > 0;
            }
        }
    }

    private void Reset()
    {
        TotalSteam = 0.0m;
        TotalGamerPay = 0.0m;
        TotalCSFloat = 0.0m;
        ProgresoSteam = 0;
        ProgresoGamerPay = 0;
        ProgresoCSFloat = 0;
        TotalItems = 0;
        ItemsNoListadosGamerPay = 0;
        ItemsWarningSteam = 0;
        ItemsErrorSteam = 0;
        _itemPrecios = [];
        _registro = new Registro();
    }

    private async Task ObtenerUserItems(CancellationToken ct) => _userItems = await userItemService.GetUserItemsAsync(ct);

    private async Task ObtenerPrecios(CancellationToken ct)
    {
        var gamerPayResponse = await extSitesRequestService.MakeGamerPayRequestAsync(ct);
        var csFloatResponse = await extSitesRequestService.MakeCSFloatRequestAsync(ct);

        ct.ThrowIfCancellationRequested();

        if (gamerPayResponse.Length == 0) await loggerService.SendLog("Consulta cancelada porque no se han podido obtener los items de GamerPay.", ELogType.Error);

        foreach (var userItem in _userItems)
        {
            ct.ThrowIfCancellationRequested();

            var steamHashName = string.IsNullOrWhiteSpace(userItem.SteamHashName) ? userItem.ItemName : userItem.SteamHashName;
            var gamerPayLookupName = string.IsNullOrWhiteSpace(userItem.GamerPayName) ? userItem.ItemName : userItem.GamerPayName;
            var csFloatLookupName = (string.IsNullOrWhiteSpace(userItem.CSFloatMarketHashName) ? userItem.ItemName : userItem.CSFloatMarketHashName)?.Trim();

            var steamResponse = await steamRequestService.MakeRequestAsync(steamHashName, cancellationToken: ct);

            ct.ThrowIfCancellationRequested();

            var gamerPayItem = gamerPayResponse.FirstOrDefault(gp => string.Equals(gp.Name?.Trim(), gamerPayLookupName?.Trim(), StringComparison.OrdinalIgnoreCase));
            var csFloatPrice = csFloatLookupName is not null && csFloatResponse.TryGetValue(csFloatLookupName, out var price) ? price : 0.0m;

            if (steamResponse.IsWarning) ItemsWarningSteam++;

            if (steamResponse.IsError) ItemsErrorSteam++;

            if (steamResponse.Price > 0) TotalSteam += steamResponse.Price * userItem.Cantidad;

            if (gamerPayItem != null) TotalGamerPay += gamerPayItem.Price * userItem.Cantidad;

            if (csFloatPrice > 0) TotalCSFloat += csFloatPrice * userItem.Cantidad;

            _itemPrecios.Add(new ItemPrecio
            {
                Preciosteam = Math.Max(steamResponse.Price, 0.0m),
                Preciogamerpay = gamerPayItem?.Price ?? 0.0m,
                Preciocsfloat = csFloatPrice,
                Useritemid = userItem.Useritemid
            });

            ProgresoSteam++;
            ProgresoGamerPay++;
            ProgresoCSFloat++;
        }
    }

    private async Task GuardarRegistro(int sessionUserId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!authSession.IsAuthenticated || authSession.UserId != sessionUserId) return;

        _registro = new Registro
        {
            Fechahora = DateTime.Now,
            Totalsteam = TotalSteam,
            Totalgamerpay = TotalGamerPay,
            Totalcsfloat = TotalCSFloat,
            Userid = sessionUserId
        };

        var registroId = await registroService.CreateRegistroAsync(_registro, ct);

        ct.ThrowIfCancellationRequested();
        if (registroId < 1 || !authSession.IsAuthenticated || authSession.UserId != sessionUserId) return;

        _itemPrecios.ForEach(ip => ip.Registroid = registroId);

        var successItemPrecios = await itemPrecioService.CreateItemPreciosAsync(_itemPrecios, ct);

        if (!successItemPrecios || ct.IsCancellationRequested) return;

        messenger.Send(new RefreshLastRegistroMessage());
    }

    [RelayCommand]
    private void MostrarDetalles()
    {
        var viewModel = detailsViewModelFactory();
        viewModel.Initialize(_registro, _userItems, _itemPrecios, "Detalles");

        var detailsWindow = detailsWindowFactory();
        detailsWindow.DataContext = viewModel;
        if (Application.Current?.MainWindow is { IsLoaded: true } owner)
            detailsWindow.Owner = owner;

        detailsWindow.ShowDialog();
    }

    [RelayCommand]
    private void HistorialRegistros()
    {
        var viewModel = listViewModelFactory();
        _ = viewModel.InitializeAsync();

        var listWindow = listWindowFactory();
        listWindow.DataContext = viewModel;
        if (Application.Current?.MainWindow is { IsLoaded: true } owner)
            listWindow.Owner = owner;

        listWindow.ShowDialog();
    }

    [RelayCommand]
    private async Task ExportarJsonAsync()
    {
        var registros = await registroService.GetRegistrosAsync();

        var jsonString = JsonSerializer.Serialize(registros, new JsonSerializerOptions { WriteIndented = true });

        var saveFileDialog = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"registros_{authSession.CurrentUsername}_{DateTime.Now:yyyy-MM-dd}.json",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*"
        };

        if (saveFileDialog.ShowDialog() != true) return;

        var filePath = saveFileDialog.FileName;

        await File.WriteAllTextAsync(filePath, jsonString);

        var folderPath = Path.GetDirectoryName(filePath);

        if (folderPath != null) Process.Start("explorer.exe", folderPath);
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        _cts.Cancel();
        _cts.Dispose();
        GC.SuppressFinalize(this);
    }
}
