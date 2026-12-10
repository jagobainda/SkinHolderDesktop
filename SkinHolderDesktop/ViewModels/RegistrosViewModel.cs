using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using SkinHolderDesktop.Core;
using SkinHolderDesktop.Enums;
using SkinHolderDesktop.Models;
using SkinHolderDesktop.Services;
using SkinHolderDesktop.ViewModels.Shared;
using SkinHolderDesktop.Views.Dialogs;
using SkinHolderDesktop.Views.Shared;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace SkinHolderDesktop.ViewModels;

public partial class RegistrosViewModel(IRegistroService registroService, IUserItemService userItemService, ISteamRequestService steamRequestService,
    IExtSitesRequestService extSitesRequestService, ILoggerService loggerService, IAuthSession authSession, IMessenger messenger,
    Func<RegistroDetailsViewModel> detailsViewModelFactory, Func<RegistroDetails> detailsWindowFactory, Func<RegistroListViewModel> listViewModelFactory, Func<RegistroList> listWindowFactory) : ObservableObject, IDisposable
{
    private const int MaxPosicionesPorRegistro = 250;

    private readonly CancellationTokenSource _cts = new();

    private List<UserItem> _userItems = [];

    private Registro? _registro;

    private List<NuevoRegistroPrecio> _precios = [];

    private bool _disposed;

    [ObservableProperty] public partial decimal? TotalSteam { get; set; }
    [ObservableProperty] public partial decimal? TotalCSFloat { get; set; }
    [ObservableProperty] public partial decimal? TotalBuff { get; set; }
    [ObservableProperty] public partial int ProgresoSteam { get; set; } = 0;
    [ObservableProperty] public partial int ProgresoCSFloat { get; set; } = 0;
    [ObservableProperty] public partial int ProgresoBuff { get; set; } = 0;
    [ObservableProperty] public partial int TotalItems { get; set; } = 0;
    [ObservableProperty] public partial int ItemsWarningSteam { get; set; } = 0;
    [ObservableProperty] public partial int ItemsErrorSteam { get; set; } = 0;

    [ObservableProperty] public partial bool DetallesSteamEnabled { get; set; } = false;
    [ObservableProperty] public partial bool DetallesCSFloatEnabled { get; set; } = false;
    [ObservableProperty] public partial bool DetallesBuffEnabled { get; set; } = false;
    [ObservableProperty] public partial bool BotonesHabilitados { get; set; } = true;

    [RelayCommand]
    private async Task ConsultarAsync() => await EjecutarConsulta(async ct =>
                                                {
                                                    await ObtenerUserItems(ct);

                                                    if (_userItems.Count == 0) return false;

                                                    if (_userItems.Count > MaxPosicionesPorRegistro)
                                                    {
                                                        CustomMessageBox.Show("Error", $"Máximo {MaxPosicionesPorRegistro} posiciones por registro.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Error);
                                                        return false;
                                                    }

                                                    TotalItems = _userItems.Count;

                                                    await ObtenerPrecios(ct);
                                                    return true;
                                                });

    private async Task EjecutarConsulta(Func<CancellationToken, Task<bool>> accion)
    {
        if (_disposed) return;

        var ct = _cts.Token;
        var sessionUserId = authSession.UserId;

        messenger.Send(new ConsultaEnCursoMessage(this, true));
        BotonesHabilitados = false;
        DetallesSteamEnabled = false;
        DetallesCSFloatEnabled = false;
        DetallesBuffEnabled = false;

        try
        {
            ct.ThrowIfCancellationRequested();
            Reset();
            if (!await accion(ct)) return;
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
            messenger.Send(new ConsultaEnCursoMessage(this, false));

            if (!_disposed)
            {
                BotonesHabilitados = true;
                DetallesSteamEnabled = TotalSteam is not null;
                DetallesCSFloatEnabled = TotalCSFloat is not null;
                DetallesBuffEnabled = TotalBuff is not null;
            }
        }
    }

    private void Reset()
    {
        TotalSteam = null;
        TotalCSFloat = null;
        TotalBuff = null;
        ProgresoSteam = 0;
        ProgresoCSFloat = 0;
        ProgresoBuff = 0;
        TotalItems = 0;
        ItemsWarningSteam = 0;
        ItemsErrorSteam = 0;
        _precios = [];
        _registro = null;
    }

    private async Task ObtenerUserItems(CancellationToken ct) => _userItems = await userItemService.GetUserItemsAsync(ct) ?? [];

    private async Task ObtenerPrecios(CancellationToken ct)
    {
        var marketPrices = await extSitesRequestService.GetMarketPricesAsync(ct);

        ct.ThrowIfCancellationRequested();

        foreach (var userItem in _userItems)
        {
            ct.ThrowIfCancellationRequested();

            var steamResponse = await steamRequestService.MakeRequestAsync(userItem.MarketHashName, cancellationToken: ct);

            ct.ThrowIfCancellationRequested();

            if (steamResponse.IsWarning) ItemsWarningSteam++;

            if (steamResponse.IsError) ItemsErrorSteam++;

            _precios.Add(new NuevoRegistroPrecio
            {
                ItemId = userItem.ItemId,
                PrecioSteam = MarketPrices.Normalize(steamResponse.Price),
                PrecioCsFloat = marketPrices.CSFloatPrice(userItem.MarketHashName),
                PrecioBuff = marketPrices.BuffPrice(userItem.MarketHashName)
            });

            ProgresoSteam++;
            ProgresoCSFloat++;
            ProgresoBuff++;
        }
    }

    private async Task GuardarRegistro(int sessionUserId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!authSession.IsAuthenticated || authSession.UserId != sessionUserId) return;

        var registro = await registroService.CreateRegistroAsync(_precios, ct);

        ct.ThrowIfCancellationRequested();
        if (!authSession.IsAuthenticated || authSession.UserId != sessionUserId) return;

        if (registro is null)
        {
            CustomMessageBox.Show("Error", "No se ha podido guardar el registro.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Error);
            return;
        }

        _registro = registro;
        TotalSteam = registro.TotalSteam;
        TotalCSFloat = registro.TotalCsFloat;
        TotalBuff = registro.TotalBuff;

        messenger.Send(new RefreshLastRegistroMessage());
    }

    [RelayCommand]
    private void MostrarDetalles()
    {
        if (_registro is null) return;

        var viewModel = detailsViewModelFactory();
        _ = viewModel.InitializeAsync(_registro, "Detalles");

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
        var ct = _cts.Token;
        List<Registro>? registros;

        try
        {
            registros = await registroService.GetRegistrosAsync(ct);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (ct.IsCancellationRequested) return;

        if (registros is null)
        {
            CustomMessageBox.Show("Error", "No se han podido cargar los registros.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Error);
            return;
        }

        var saveFileDialog = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"registros_{authSession.CurrentUsername}_{DateTime.Now:yyyy-MM-dd}.json",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*"
        };

        if (saveFileDialog.ShowDialog() != true) return;

        var filePath = saveFileDialog.FileName;

        try
        {
            await Task.Run(() => File.WriteAllText(filePath, JsonSerializer.Serialize(registros, new JsonSerializerOptions { WriteIndented = true })));
        }
        catch (Exception)
        {
            CustomMessageBox.Show("Error", "No se ha podido guardar el archivo.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Error);
            return;
        }

        var folderPath = Path.GetDirectoryName(filePath);
        if (folderPath == null) return;

        try
        {
            await Task.Run(() => Process.Start("explorer.exe", folderPath));
        }
        catch (Exception)
        {
            CustomMessageBox.Show("Información", "El archivo se ha guardado, pero no se ha podido abrir la carpeta.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Information);
        }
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
