using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkinHolderDesktop.Models;
using SkinHolderDesktop.Services;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;

namespace SkinHolderDesktop.ViewModels.Shared;

public class ItemDetalle
{
    public string ItemName { get; set; } = string.Empty;
    public int Cantidad { get; set; }
    public decimal? PrecioMedioCompra { get; set; }
    public decimal? PrecioSteam { get; set; }
    public decimal? PrecioCSFloat { get; set; }
    public decimal? PrecioBuff { get; set; }
    public decimal? TotalSteam => PrecioSteam * Cantidad;
    public decimal? TotalCSFloat => PrecioCSFloat * Cantidad;
    public decimal? TotalBuff => PrecioBuff * Cantidad;
}

public enum SortColumn
{
    None,
    ItemName,
    Cantidad,
    PrecioSteam,
    PrecioCSFloat,
    PrecioBuff
}

public partial class RegistroDetailsViewModel(IRegistroService registroService) : ObservableObject, IDisposable
{
    private readonly CancellationTokenSource _cts = new();

    private bool _disposed;

    [ObservableProperty] public partial Registro Registro { get; set; } = new();
    [ObservableProperty] public partial ObservableCollection<ItemDetalle> ItemsDetalle { get; set; } = [];
    [ObservableProperty] public partial string Title { get; set; } = "Detalles";
    [ObservableProperty] public partial string FechaRegistro { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsLoading { get; set; } = false;

    [ObservableProperty] public partial SortColumn CurrentSortColumn { get; set; } = SortColumn.None;
    [ObservableProperty] public partial ListSortDirection CurrentSortDirection { get; set; } = ListSortDirection.Ascending;

    [ObservableProperty] public partial string NombreSortIndicator { get; set; } = "";
    [ObservableProperty] public partial string CantidadSortIndicator { get; set; } = "";
    [ObservableProperty] public partial string SteamSortIndicator { get; set; } = "";
    [ObservableProperty] public partial string CsFloatSortIndicator { get; set; } = "";
    [ObservableProperty] public partial string BuffSortIndicator { get; set; } = "";

    private ICollectionView? _itemsView;

    public async Task InitializeAsync(Registro registro, string title)
    {
        Registro = registro;
        Title = title;
        FechaRegistro = registro.FechaHora.ToString("dd/MM/yyyy HH:mm");
        IsLoading = true;

        try
        {
            var precios = await registroService.GetRegistroPreciosAsync(registro.RegistroId, _cts.Token);
            if (_disposed) return;

            ItemsDetalle = new ObservableCollection<ItemDetalle>(precios.Select(precio => new ItemDetalle
            {
                ItemName = precio.MarketHashName,
                Cantidad = precio.Cantidad,
                PrecioMedioCompra = precio.PrecioMedioCompra,
                PrecioSteam = precio.PrecioSteam,
                PrecioCSFloat = precio.PrecioCsFloat,
                PrecioBuff = precio.PrecioBuff
            }));

            _itemsView = CollectionViewSource.GetDefaultView(ItemsDetalle);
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
    private void SortByNombre() => SortByColumn(SortColumn.ItemName, nameof(ItemDetalle.ItemName));

    [RelayCommand]
    private void SortByCantidad() => SortByColumn(SortColumn.Cantidad, nameof(ItemDetalle.Cantidad));

    [RelayCommand]
    private void SortBySteam() => SortByColumn(SortColumn.PrecioSteam, nameof(ItemDetalle.PrecioSteam));

    [RelayCommand]
    private void SortByCSFloat() => SortByColumn(SortColumn.PrecioCSFloat, nameof(ItemDetalle.PrecioCSFloat));

    [RelayCommand]
    private void SortByBuff() => SortByColumn(SortColumn.PrecioBuff, nameof(ItemDetalle.PrecioBuff));

    private void SortByColumn(SortColumn column, string propertyName)
    {
        if (_itemsView == null) return;

        var newDirection = ListSortDirection.Ascending;

        if (CurrentSortColumn == column && CurrentSortDirection == ListSortDirection.Ascending) newDirection = ListSortDirection.Descending;

        CurrentSortColumn = column;
        CurrentSortDirection = newDirection;

        _itemsView.SortDescriptions.Clear();

        _itemsView.SortDescriptions.Add(new SortDescription(propertyName, newDirection));

        UpdateSortIndicators();
    }

    private void UpdateSortIndicators()
    {
        NombreSortIndicator = "";
        CantidadSortIndicator = "";
        SteamSortIndicator = "";
        CsFloatSortIndicator = "";
        BuffSortIndicator = "";

        var indicator = CurrentSortDirection == ListSortDirection.Ascending ? "▲" : "▼";

        switch (CurrentSortColumn)
        {
            case SortColumn.ItemName:
                NombreSortIndicator = indicator;
                break;
            case SortColumn.Cantidad:
                CantidadSortIndicator = indicator;
                break;
            case SortColumn.PrecioSteam:
                SteamSortIndicator = indicator;
                break;
            case SortColumn.PrecioCSFloat:
                CsFloatSortIndicator = indicator;
                break;
            case SortColumn.PrecioBuff:
                BuffSortIndicator = indicator;
                break;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        _cts.Cancel();
        _cts.Dispose();
        ItemsDetalle.Clear();
        GC.SuppressFinalize(this);
    }
}
