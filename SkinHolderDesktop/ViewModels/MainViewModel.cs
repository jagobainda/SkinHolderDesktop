using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using SkinHolderDesktop.Services;
using SkinHolderDesktop.Utils;
using SkinHolderDesktop.Views.Partials;
using System.Windows;
using System.Windows.Media;

namespace SkinHolderDesktop.ViewModels;

public class RefreshLastRegistroMessage { }

public partial class MainViewModel : ObservableObject, IRecipient<RefreshLastRegistroMessage>, IDisposable
{
    [ObservableProperty] public partial string SteamPing { get; set; } = "-";
    [ObservableProperty] public partial string GamerPayPing { get; set; } = "-";
    [ObservableProperty] public partial string SkinHolderDbPing { get; set; } = "-";
    [ObservableProperty] public partial string EstadoSkinHolderDb { get; set; } = "-";
    [ObservableProperty] public partial string SteamLast { get; set; } = "0.00";
    [ObservableProperty] public partial string GamerPayLast { get; set; } = "0.00";
    [ObservableProperty] public partial string CsFloatLast { get; set; } = "0.00";

    [ObservableProperty] public partial Brush SteamPingBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial Brush GamerPayPingBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial Brush SkinHolderDbPingBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial Brush EstadoSkinHolderDbBrush { get; set; } = Brushes.White;

    [ObservableProperty] public partial object? CurrentContent { get; set; }
    private readonly IMessenger _messenger;

    private readonly Brush _failBrush = new SolidColorBrush(Colors.DarkRed);
    private readonly Brush _primaryBrush;

    private readonly IRegistroService _registroService;
    private readonly ILoginService _loginService;
    private readonly IWindowService _windowService;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<WeakReference<IDisposable>> _activeDisposables = [];
    private readonly Func<Bienvenida> _bienvenidaFactory;
    private readonly Func<Registros> _registrosFactory;
    private readonly Func<UserItems> _userItemsFactory;
    private readonly Func<UserSettings> _userSettingsFactory;

    public MainViewModel(ILoginService loginService, IWindowService windowService, IRegistroService registroService, IMessenger messenger,
        Func<Bienvenida> bienvenidaFactory, Func<Registros> registrosFactory, Func<UserItems> userItemsFactory, Func<UserSettings> userSettingsFactory)
    {
        _registroService = registroService;
        _loginService = loginService;
        _windowService = windowService;
        _bienvenidaFactory = bienvenidaFactory;
        _registrosFactory = registrosFactory;
        _userItemsFactory = userItemsFactory;
        _userSettingsFactory = userSettingsFactory;

        _primaryBrush = (Brush)Application.Current.Resources["PrimaryBrush"]!;

        SetCurrentContent(_bienvenidaFactory());
        _messenger = messenger;
        _messenger.Register(this);
    }

    public async Task InitializeAsync()
    {
        _ = Task.Run(() => GetPingsAsync(_cts.Token), _cts.Token);
        await GetLastRegistroPrecioTotalAsync();
    }

    private async Task GetPingsAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var steam = ConnectionPing.GetPingTime("steamcommunity.com");
                var gamer = ConnectionPing.GetPingTime("gamerpay.gg");
                var db = ConnectionPing.GetPingTime("shapi.jagoba.dev");

                SteamPing = steam.ToString();
                GamerPayPing = gamer.ToString();
                SkinHolderDbPing = db.ToString();
                EstadoSkinHolderDb = db > -1 ? "ACTIVO" : "INACTIVO";

                SteamPingBrush = steam > -1 ? _primaryBrush : _failBrush;
                GamerPayPingBrush = gamer > -1 ? _primaryBrush : _failBrush;
                SkinHolderDbPingBrush = _primaryBrush;
                EstadoSkinHolderDbBrush = db > -1 ? _primaryBrush : _failBrush;

                await Task.Delay(1000, cancellationToken);

                SteamPingBrush = Brushes.White;
                GamerPayPingBrush = Brushes.White;
                SkinHolderDbPingBrush = Brushes.White;
                EstadoSkinHolderDbBrush = Brushes.White;

                await Task.Delay(9000, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task GetLastRegistroPrecioTotalAsync()
    {
        var lastRegistro = await _registroService.GetLastRegistroAsync();

        SteamLast = lastRegistro.Totalsteam.ToString();
        GamerPayLast = lastRegistro.Totalgamerpay.ToString();
        CsFloatLast = lastRegistro.Totalcsfloat.ToString();
    }

    public void Receive(RefreshLastRegistroMessage message) => _ = Task.Run(GetLastRegistroPrecioTotalAsync, _cts.Token);

    private void CargarVista<T>(Func<T> factory) where T : class
    {
        var sameView = CurrentContent is T;
        CurrentContent = null;
        SetCurrentContent(sameView ? _bienvenidaFactory() : factory());
    }

    private void SetCurrentContent(object content)
    {
        TrackDisposables(content);
        CurrentContent = content;
    }

    private void TrackDisposables(object content)
    {
        _activeDisposables.RemoveAll(wr => !wr.TryGetTarget(out _));

        if (content is IDisposable disposable)
            _activeDisposables.Add(new WeakReference<IDisposable>(disposable));

        if (content is FrameworkElement { DataContext: IDisposable viewModel } && !ReferenceEquals(viewModel, content))
            _activeDisposables.Add(new WeakReference<IDisposable>(viewModel));
    }

    private void DisposeTrackedContent()
    {
        foreach (var weakRef in _activeDisposables)
            if (weakRef.TryGetTarget(out var disposable))
                disposable.Dispose();

        _activeDisposables.Clear();
        CurrentContent = null;
    }

    [RelayCommand]
    private void CargarRegistros() => CargarVista(_registrosFactory);

    [RelayCommand]
    private void CargarItems() => CargarVista(_userItemsFactory);

    [RelayCommand]
    private void CargarPerfil() => CargarVista(_userSettingsFactory);

    [RelayCommand]
    private async Task CerrarSesionAsync()
    {
        DisposeTrackedContent();
        await _loginService.LogoutAsync();
        _windowService.ShowLoginWindow();
    }

    public void Dispose()
    {
        _messenger.UnregisterAll(this);
        _cts.Cancel();
        _cts.Dispose();
        DisposeTrackedContent();
    }
}
