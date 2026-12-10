using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using SkinHolderDesktop.Models;
using SkinHolderDesktop.Services;
using SkinHolderDesktop.Views.Dialogs;
using SkinHolderDesktop.Views.Shared;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;

namespace SkinHolderDesktop.ViewModels.Shared;

public class RegistroItem
{
    public long RegistroId { get; set; }
    public DateTimeOffset FechaHora { get; set; }
    public decimal? TotalSteam { get; set; }
    public decimal? TotalCsFloat { get; set; }
    public decimal? TotalBuff { get; set; }

    public string FechaFormatted => FechaHora.ToString("dd/MM/yyyy HH:mm");
}

public enum RegistroSortColumn
{
    Fecha,
    Steam,
    CSFloat,
    Buff
}

public partial class RegistroListViewModel : ObservableObject, IDisposable
{
    private readonly IRegistroService _registroService;
    private readonly IMessenger _messenger;
    private readonly Func<RegistroDetailsViewModel> _detailsViewModelFactory;
    private readonly Func<RegistroDetails> _detailsWindowFactory;
    private readonly CancellationTokenSource _cts = new();

    private static Window? OwnerWindow => Application.Current?.Windows.OfType<RegistroList>().FirstOrDefault(w => w.IsLoaded)
        ?? Application.Current?.MainWindow;

    private bool _disposed;

    [ObservableProperty] public partial ObservableCollection<RegistroItem> Registros { get; set; }
    [ObservableProperty] public partial string Title { get; set; } = "Historial de Registros";
    [ObservableProperty] public partial bool IsLoading { get; set; } = false;
    [ObservableProperty] public partial string? LoadErrorMessage { get; set; }

    [ObservableProperty] public partial RegistroSortColumn CurrentSortColumn { get; set; } = RegistroSortColumn.Fecha;
    [ObservableProperty] public partial ListSortDirection CurrentSortDirection { get; set; } = ListSortDirection.Descending;

    [ObservableProperty] public partial string FechaSortIndicator { get; set; } = "▼";
    [ObservableProperty] public partial string SteamSortIndicator { get; set; } = "";
    [ObservableProperty] public partial string CsFloatSortIndicator { get; set; } = "";
    [ObservableProperty] public partial string BuffSortIndicator { get; set; } = "";

    private string _sortProperty = nameof(RegistroItem.FechaHora);
    private List<Registro> _fullRegistros = [];

    public RegistroListViewModel(IRegistroService registroService, IMessenger messenger, Func<RegistroDetailsViewModel> detailsViewModelFactory, Func<RegistroDetails> detailsWindowFactory)
    {
        _registroService = registroService;
        _messenger = messenger;
        _detailsViewModelFactory = detailsViewModelFactory;
        _detailsWindowFactory = detailsWindowFactory;

        Registros = [];
    }

    [RelayCommand]
    public async Task InitializeAsync()
    {
        IsLoading = true;
        LoadErrorMessage = null;

        try
        {
            var registros = await _registroService.GetRegistrosAsync(_cts.Token);
            if (_disposed) return;

            if (registros is null)
            {
                LoadErrorMessage = "No se ha podido cargar el historial.";
                return;
            }

            _fullRegistros = registros;

            var registroItems = _fullRegistros.Select(r => new RegistroItem
            {
                RegistroId = r.RegistroId,
                FechaHora = r.FechaHora,
                TotalSteam = r.TotalSteam,
                TotalCsFloat = r.TotalCsFloat,
                TotalBuff = r.TotalBuff
            }).ToList();

            Registros = new ObservableCollection<RegistroItem>(registroItems);

            ApplySort();
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (!_disposed) IsLoading = false;
        }
    }

    [RelayCommand]
    private void SortByFecha() => SortByColumn(RegistroSortColumn.Fecha, nameof(RegistroItem.FechaHora));

    [RelayCommand]
    private void SortBySteam() => SortByColumn(RegistroSortColumn.Steam, nameof(RegistroItem.TotalSteam));

    [RelayCommand]
    private void SortByCSFloat() => SortByColumn(RegistroSortColumn.CSFloat, nameof(RegistroItem.TotalCsFloat));

    [RelayCommand]
    private void SortByBuff() => SortByColumn(RegistroSortColumn.Buff, nameof(RegistroItem.TotalBuff));

    private void SortByColumn(RegistroSortColumn column, string propertyName)
    {
        var newDirection = ListSortDirection.Ascending;

        if (CurrentSortColumn == column && CurrentSortDirection == ListSortDirection.Ascending)
            newDirection = ListSortDirection.Descending;

        CurrentSortColumn = column;
        CurrentSortDirection = newDirection;
        _sortProperty = propertyName;

        ApplySort();
    }

    private void ApplySort()
    {
        var sortDescriptions = CollectionViewSource.GetDefaultView(Registros).SortDescriptions;
        sortDescriptions.Clear();
        sortDescriptions.Add(new SortDescription(_sortProperty, CurrentSortDirection));

        UpdateSortIndicators();
    }

    private void UpdateSortIndicators()
    {
        FechaSortIndicator = "";
        SteamSortIndicator = "";
        CsFloatSortIndicator = "";
        BuffSortIndicator = "";

        var indicator = CurrentSortDirection == ListSortDirection.Ascending ? "▲" : "▼";

        switch (CurrentSortColumn)
        {
            case RegistroSortColumn.Fecha:
                FechaSortIndicator = indicator;
                break;
            case RegistroSortColumn.Steam:
                SteamSortIndicator = indicator;
                break;
            case RegistroSortColumn.CSFloat:
                CsFloatSortIndicator = indicator;
                break;
            case RegistroSortColumn.Buff:
                BuffSortIndicator = indicator;
                break;
        }
    }

    [RelayCommand]
    private void VerDetalles(long registroId)
    {
        var registro = _fullRegistros.FirstOrDefault(r => r.RegistroId == registroId);
        if (registro == null) return;

        var viewModel = _detailsViewModelFactory();
        _ = viewModel.InitializeAsync(registro, $"Detalles - {registro.FechaHora:dd/MM/yyyy HH:mm}");

        var detailsWindow = _detailsWindowFactory();
        detailsWindow.DataContext = viewModel;

        if (OwnerWindow is { IsLoaded: true } owner)
            detailsWindow.Owner = owner;

        detailsWindow.Show();
    }

    [RelayCommand]
    private async Task EliminarRegistroAsync(long registroId)
    {
        var registro = Registros.FirstOrDefault(r => r.RegistroId == registroId);
        if (registro == null) return;

        var confirm = CustomMessageBox.Show(
            "Eliminar registro",
            $"¿Quieres eliminar el registro del {registro.FechaFormatted}? Esta acción no se puede deshacer.",
            CustomMessageBoxButton.YesNo,
            CustomMessageBoxIcon.Error,
            OwnerWindow);

        if (confirm != true || _disposed) return;

        IsLoading = true;

        try
        {
            if (await _registroService.DeleteRegistroAsync(registroId))
            {
                Registros.Remove(registro);
                _fullRegistros.RemoveAll(r => r.RegistroId == registroId);
                _messenger.Send(new RefreshLastRegistroMessage());
            }

            if (!_disposed) await InitializeAsync();
        }
        finally
        {
            if (!_disposed) IsLoading = false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        _cts.Cancel();
        _cts.Dispose();
        Registros.Clear();
        _fullRegistros.Clear();
        GC.SuppressFinalize(this);
    }
}
