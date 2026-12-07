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
    private readonly IUserItemService _userItemService;
    private readonly IItemsService _itemsService;
    private readonly CancellationTokenSource _cts = new();
    private CancellationTokenSource? _filterCts;
    private bool _disposed;

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                _ = FilterItemsAsync();
                OnPropertyChanged(nameof(FilteredUserItems));
            }
        }
    }

    public IEnumerable<UserItemViewModel> FilteredUserItems
    {
        get
        {
            var searchText = SearchText.Trim();
            if (searchText.Length == 0) return UserItems;

            return UserItems.Where(ui => ui.Nombre?.Contains(searchText, StringComparison.OrdinalIgnoreCase) == true);
        }
    }

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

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

    private IReadOnlyList<Item> _items = [];

    private List<UserItem> _rawUserItems = [];

    public IAsyncRelayCommand AddItemCommand { get; }

    public UserItemsViewModel(IUserItemService userItemService, IItemsService itemsService)
    {
        _userItemService = userItemService;
        _itemsService = itemsService;

        AddItemCommand = new AsyncRelayCommand(AddItem);

        _ = LoadItems();
    }

    public async Task LoadItems()
    {
        if (_disposed) return;
        IsLoading = true;
        try
        {
            _rawUserItems = await _userItemService.GetUserItemsAsync(_cts.Token);

            UserItems = new ObservableCollection<UserItemViewModel>(_rawUserItems.Select(u => new UserItemViewModel(u, _userItemService, LoadItems)));

            _items = await _itemsService.GetItemsAsync(_cts.Token);

            await FilterItemsAsync();
            OnPropertyChanged(nameof(FilteredUserItems));
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            IsLoading = false;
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
        var searchText = SearchText.Trim();

        try
        {
            var filteredItems = await Task.Run(() => FilterItems(items, ownedItemIds, searchText, filterToken), filterToken);

            if (!filterToken.IsCancellationRequested) FilteredItems = filteredItems;
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static List<Item> FilterItems(IReadOnlyList<Item> items, HashSet<int> ownedItemIds, string searchText, CancellationToken cancellationToken)
    {
        var hasSearch = searchText.Length > 0;
        List<Item> filteredItems = [];

        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!ownedItemIds.Contains(item.ItemId) && (!hasSearch || item.MarketHashName.Contains(searchText, StringComparison.OrdinalIgnoreCase)))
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

        UserItems.Remove(userItem);
        _rawUserItems.RemoveAll(ui => ui.UserItemId == userItem.UserItemId);
        OnPropertyChanged(nameof(FilteredUserItems));
        await FilterItemsAsync();
    }

    public void Dispose()
    {
        if (_disposed) return;

        _cts.Cancel();
        _cts.Dispose();
        _filterCts?.Dispose();

        foreach (var vm in UserItems) (vm as IDisposable)?.Dispose();

        UserItems.Clear();

        _disposed = true;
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

        SearchText = string.Empty;

        NewItemNum = string.Empty;

        NewPrecioMedioCompra = string.Empty;

        _ = LoadItems();
    }
}
