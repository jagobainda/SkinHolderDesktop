using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
using SkinHolderDesktop.Services;
using SkinHolderDesktop.Utils;
using SkinHolderDesktop.Views.Partials;
using System.Windows;
using System.Windows.Media;

namespace SkinHolderDesktop.ViewModels;

public class RefreshLastRegistroMessage { }

public class ConsultaEnCursoMessage(object origen, bool value) : ValueChangedMessage<bool>(value)
{
    public object Origen { get; } = origen;
}

public partial class MainViewModel : ObservableObject, IRecipient<RefreshLastRegistroMessage>, IRecipient<ConsultaEnCursoMessage>, IDisposable
{
    [ObservableProperty] public partial string SteamPing { get; set; } = "-";
    [ObservableProperty] public partial string BuffPing { get; set; } = "-";
    [ObservableProperty] public partial string SkinHolderDbPing { get; set; } = "-";
    [ObservableProperty] public partial string EstadoSkinHolderDb { get; set; } = "-";
    [ObservableProperty] public partial decimal? SteamLast { get; set; }
    [ObservableProperty] public partial decimal? CsFloatLast { get; set; }
    [ObservableProperty] public partial decimal? BuffLast { get; set; }

    [ObservableProperty] public partial Brush SteamPingBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial Brush BuffPingBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial Brush SkinHolderDbPingBrush { get; set; } = Brushes.White;
    [ObservableProperty] public partial Brush EstadoSkinHolderDbBrush { get; set; } = Brushes.White;

    [ObservableProperty] public partial object? CurrentContent { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CargarRegistrosCommand))]
    [NotifyCanExecuteChangedFor(nameof(CargarItemsCommand))]
    [NotifyCanExecuteChangedFor(nameof(CargarPerfilCommand))]
    [NotifyCanExecuteChangedFor(nameof(CerrarSesionCommand))]
    public partial bool IsConsultaEnCurso { get; set; }

    private bool CanNavegar => !IsConsultaEnCurso;

    private readonly HashSet<object> _consultasActivas = [];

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
        _messenger.RegisterAll(this);
    }

    public async Task InitializeAsync()
    {
        _ = GetPingsAsync(_cts.Token);
        await GetLatestRegistroPrecioTotalAsync();
    }

    private async Task GetPingsAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var pings = await Task.WhenAll(
                    ConnectionPing.GetPingTimeAsync("steamcommunity.com"),
                    ConnectionPing.GetPingTimeAsync("prices.csgotrader.app"),
                    ConnectionPing.GetPingTimeAsync("shapi.jagoba.dev"));
                cancellationToken.ThrowIfCancellationRequested();

                var (steam, buff, db) = (pings[0], pings[1], pings[2]);

                SteamPing = steam.ToString();
                BuffPing = buff.ToString();
                SkinHolderDbPing = db.ToString();
                EstadoSkinHolderDb = db > -1 ? "ACTIVO" : "INACTIVO";

                SteamPingBrush = steam > -1 ? _primaryBrush : _failBrush;
                BuffPingBrush = buff > -1 ? _primaryBrush : _failBrush;
                SkinHolderDbPingBrush = _primaryBrush;
                EstadoSkinHolderDbBrush = db > -1 ? _primaryBrush : _failBrush;

                await Task.Delay(1000, cancellationToken);

                SteamPingBrush = Brushes.White;
                BuffPingBrush = Brushes.White;
                SkinHolderDbPingBrush = Brushes.White;
                EstadoSkinHolderDbBrush = Brushes.White;

                await Task.Delay(9000, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task GetLatestRegistroPrecioTotalAsync()
    {
        var lastRegistro = await _registroService.GetLatestRegistroAsync();
        if (_cts.IsCancellationRequested) return;

        SteamLast = lastRegistro?.TotalSteam;
        CsFloatLast = lastRegistro?.TotalCsFloat;
        BuffLast = lastRegistro?.TotalBuff;
    }

    public void Receive(RefreshLastRegistroMessage message) => _ = GetLatestRegistroPrecioTotalAsync();

    public void Receive(ConsultaEnCursoMessage message)
    {
        if (message.Value) _consultasActivas.Add(message.Origen);
        else _consultasActivas.Remove(message.Origen);

        IsConsultaEnCurso = _consultasActivas.Count > 0;
    }

    private void CargarVista<T>(Func<T> factory) where T : class
    {
        var sameView = CurrentContent is T;
        DisposeTrackedContent();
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

    [RelayCommand(CanExecute = nameof(CanNavegar))]
    private void CargarRegistros() => CargarVista(_registrosFactory);

    [RelayCommand(CanExecute = nameof(CanNavegar))]
    private void CargarItems() => CargarVista(_userItemsFactory);

    [RelayCommand(CanExecute = nameof(CanNavegar))]
    private void CargarPerfil() => CargarVista(_userSettingsFactory);

    [RelayCommand(CanExecute = nameof(CanNavegar))]
    private async Task CerrarSesionAsync()
    {
        DisposeTrackedContent();
        var logout = _loginService.LogoutAsync();
        _windowService.ShowLoginWindow();
        await logout;
    }

    public void Dispose()
    {
        _messenger.UnregisterAll(this);
        _cts.Cancel();
        _cts.Dispose();
        DisposeTrackedContent();
    }
}
