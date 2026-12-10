using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkinHolderDesktop.Models;
using SkinHolderDesktop.Services;
using SkinHolderDesktop.Utils;
using SkinHolderDesktop.Views.Dialogs;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace SkinHolderDesktop.ViewModels;

public partial class UserItemViewModel : ObservableObject
{
    [ObservableProperty] public partial string Nombre { get; set; }
    [ObservableProperty] public partial string Cantidad { get; set; }
    [ObservableProperty] public partial string PrecioMedioCompra { get; set; }

    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial Brush NombreForeground { get; set; } = Brushes.WhiteSmoke;

    private readonly IUserItemService _userItemService;

    public long UserItemId { get; }
    public string SearchName => field ??= ItemSearch.Compact(Nombre);

    public IRelayCommand IncrementarCommand { get; }
    public IRelayCommand DecrementarCommand { get; }
    public IAsyncRelayCommand GuardarCommand { get; }

    public UserItemViewModel(UserItem model, IUserItemService userItemService, Func<Task> reloadUserItems)
    {
        UserItemId = model.UserItemId;
        Nombre = model.MarketHashName;
        Cantidad = model.Cantidad.ToString(CultureInfo.CurrentCulture);
        PrecioMedioCompra = UserItemInput.FormatPrecioMedioCompra(model.PrecioMedioCompra);
        _userItemService = userItemService;

        IncrementarCommand = new RelayCommand(() => ChangeCantidad(1), () => !IsBusy);
        DecrementarCommand = new RelayCommand(() => ChangeCantidad(-1), () => !IsBusy);

        GuardarCommand = new AsyncRelayCommand(async () =>
        {
            if (UserItemInput.Validate(Cantidad, PrecioMedioCompra, out var cantidad, out var precioMedioCompra) is { } validationError)
            {
                CustomMessageBox.Show("Error", validationError, CustomMessageBoxButton.OK, CustomMessageBoxIcon.Error);
                return;
            }

            IsBusy = true;
            RaiseCanExecuteChanged();

            var originalBrush = NombreForeground;

            try
            {
                var (success, notFound, errorMessage) = await _userItemService.UpdateUserItemAsync(UserItemId, cantidad, precioMedioCompra);

                var primaryBrush = Application.Current.TryFindResource("PrimaryBrush") as Brush ?? Brushes.WhiteSmoke;
                NombreForeground = success ? primaryBrush : Brushes.Red;

                if (!success) CustomMessageBox.Show("Error", errorMessage ?? "Error al actualizar el item.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Error);

                if (notFound)
                {
                    await reloadUserItems();
                    return;
                }

                await Task.Delay(1000);
            }
            catch
            {
                NombreForeground = Brushes.Red;
                await Task.Delay(1000);
            }
            finally
            {
                NombreForeground = originalBrush;

                IsBusy = false;
                RaiseCanExecuteChanged();
            }
        });

    }

    private void ChangeCantidad(int delta)
    {
        if (UserItemInput.TryParseCantidad(Cantidad, CultureInfo.CurrentCulture, out var cantidad) && cantidad + delta is >= 1 and <= UserItemInput.MaxCantidad)
            Cantidad = (cantidad + delta).ToString(CultureInfo.CurrentCulture);
    }

    private void RaiseCanExecuteChanged()
    {
        (IncrementarCommand as RelayCommand)?.NotifyCanExecuteChanged();
        (DecrementarCommand as RelayCommand)?.NotifyCanExecuteChanged();
        (GuardarCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
    }
}
