using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkinHolderDesktop.Models;
using SkinHolderDesktop.Services;
using SkinHolderDesktop.Utils;
using SkinHolderDesktop.Views.Dialogs;
using System.Collections.ObjectModel;

namespace SkinHolderDesktop.ViewModels;

public partial class UserItemsViewModel : ObservableObject, IDisposable
{
    private const int SkeletonDelayMs = 150;

    private readonly IUserItemService _userItemService;
    private readonly IItemsService _itemsService;
    private readonly CancellationTokenSource _cts = new();
    private CancellationTokenSource? _filterCts;
    private bool _disposed;

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    partial void OnSearchTextChanged(string value) => _ = FilterItemsAsync();

    public ObservableCollection<UserItemViewModel> FilteredUserItems { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSkeletons))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSkeletons))]
    public partial bool IsSearching { get; set; }

    public bool ShowSkeletons => IsLoading || IsSearching;

    [ObservableProperty]
    public partial string? LoadErrorMessage { get; set; }

    [ObservableProperty]
    public partial ObservableCollection<UserItemViewModel> UserItems { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Item> FilteredItems { get; set; } = [];

    [ObservableProperty]
    public partial string NewItemNum { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewPrecioMedioCompra { get; set; } = string.Empty;

    [ObservableProperty]
    public partial Item? SelectedFilteredItem { get; set; }

    private IReadOnlyList<(Item Item, string SearchName)> _items = [];

    private List<UserItem> _rawUserItems = [];

    public IAsyncRelayCommand AddItemCommand { get; }

    public UserItemsViewModel(IUserItemService userItemService, IItemsService itemsService)
    {
        _userItemService = userItemService;
        _itemsService = itemsService;

        AddItemCommand = new AsyncRelayCommand(AddItem);

        _ = LoadItems();
    }

    [RelayCommand]
    public async Task LoadItems()
    {
        if (_disposed) return;
        var cancellationToken = _cts.Token;
        IsLoading = true;
        LoadErrorMessage = null;
        try
        {
            var rawUserItems = await _userItemService.GetUserItemsAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            if (rawUserItems is null)
            {
                LoadErrorMessage = "No se han podido cargar tus items.";
                return;
            }

            _rawUserItems = rawUserItems;
            UserItems = new ObservableCollection<UserItemViewModel>(_rawUserItems.Select(u => new UserItemViewModel(u, _userItemService, LoadItems)));

            var catalog = await _itemsService.GetItemsAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            if (catalog is null)
                LoadErrorMessage = "No se ha podido cargar el catálogo de items.";
            else
            {
                var items = await Task.Run(() => catalog.Select(item => (item, ItemSearch.Compact(item.MarketHashName))).ToList(), cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                _items = items;
            }

            await FilterItemsAsync();
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (!_disposed) IsLoading = false;
        }
    }

    private async Task FilterItemsAsync()
    {
        if (_disposed) return;

        _filterCts?.Cancel();
        _filterCts?.Dispose();
        _filterCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
        var filterToken = _filterCts.Token;

        var items = _items;
        var ownedItemIds = _rawUserItems.Select(ui => ui.ItemId).ToHashSet();
        UserItemViewModel[] userItems = [.. UserItems];
        var searchText = SearchText;

        try
        {
            var search = Task.Run(() =>
            {
                var terms = ItemSearch.Terms(searchText);
                return (FilterItems(items, ownedItemIds, terms, filterToken), userItems.Where(ui => ItemSearch.Matches(ui.SearchName, terms)).ToList());
            }, filterToken);

            await Task.WhenAny(search, Task.Delay(SkeletonDelayMs, filterToken));
            if (!filterToken.IsCancellationRequested) IsSearching = !search.IsCompleted;

            var (filteredItems, filteredUserItems) = await search;
            filterToken.ThrowIfCancellationRequested();

            SyncFilteredUserItems(filteredUserItems);
            FilteredItems = filteredItems;
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (!filterToken.IsCancellationRequested) IsSearching = false;
        }
    }

    private void SyncFilteredUserItems(List<UserItemViewModel> matches)
    {
        foreach (var userItem in FilteredUserItems.Except(matches).ToList()) FilteredUserItems.Remove(userItem);

        for (var i = 0; i < matches.Count; i++)
            if (i == FilteredUserItems.Count || FilteredUserItems[i] != matches[i]) FilteredUserItems.Insert(i, matches[i]);
    }

    private static List<Item> FilterItems(IReadOnlyList<(Item Item, string SearchName)> items, HashSet<int> ownedItemIds, string[] terms, CancellationToken cancellationToken)
    {
        List<Item> filteredItems = [];

        foreach (var (item, searchName) in items)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!ownedItemIds.Contains(item.ItemId) && ItemSearch.Matches(searchName, terms))
                filteredItems.Add(item);
        }

        return filteredItems;
    }

    [RelayCommand]
    private async Task EliminarUserItemAsync(UserItemViewModel userItem)
    {
        var confirm = CustomMessageBox.Show(
            "Eliminar item",
            $"¿Quieres eliminar {userItem.Nombre} de tu inventario? Los registros anteriores se conservan.",
            CustomMessageBoxButton.YesNo,
            CustomMessageBoxIcon.Error);

        if (confirm != true) return;

        var (success, _, errorMessage) = await _userItemService.DeleteUserItemAsync(userItem.UserItemId);

        if (!success)
        {
            CustomMessageBox.Show("Error", errorMessage ?? "Error al borrar el item.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Error);
            await LoadItems();
            return;
        }

        if (_disposed) return;

        if (UserItems.FirstOrDefault(ui => ui.UserItemId == userItem.UserItemId) is { } current) UserItems.Remove(current);
        _rawUserItems.RemoveAll(ui => ui.UserItemId == userItem.UserItemId);
        await FilterItemsAsync();
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        _cts.Cancel();
        _cts.Dispose();
        _filterCts?.Dispose();

        foreach (var vm in UserItems) (vm as IDisposable)?.Dispose();

        UserItems.Clear();
        FilteredUserItems.Clear();
        FilteredItems = [];
        _items = [];

        GC.SuppressFinalize(this);
    }

    private async Task AddItem()
    {
        if (_items.Count == 0)
        {
            CustomMessageBox.Show("Error", "No hay items disponibles para agregar.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Error);
            return;
        }

        var selectedItem = SelectedFilteredItem;

        if (selectedItem == null)
        {
            CustomMessageBox.Show("Error", "Es necesario seleccionar un item.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Error);
            return;
        }

        var existingUserItem = _rawUserItems.FirstOrDefault(ui => ui.ItemId == selectedItem.ItemId);

        if (existingUserItem != null)
        {
            CustomMessageBox.Show("Información", "Ya tienes stock de este item.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Information);
            return;
        }

        if (UserItemInput.Validate(NewItemNum, NewPrecioMedioCompra, out var cantidad, out var precioMedioCompra) is { } validationError)
        {
            CustomMessageBox.Show("Error", validationError, CustomMessageBoxButton.OK, CustomMessageBoxIcon.Error);
            return;
        }

        var (success, _, errorMessage) = await _userItemService.AddUserItemAsync(selectedItem.ItemId, cantidad, precioMedioCompra);

        if (!success)
        {
            CustomMessageBox.Show("Error", errorMessage ?? "Error al agregar el item.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Error);
            return;
        }

        if (_disposed) return;

        SearchText = string.Empty;

        NewItemNum = string.Empty;

        NewPrecioMedioCompra = string.Empty;

        _ = LoadItems();
    }
}
