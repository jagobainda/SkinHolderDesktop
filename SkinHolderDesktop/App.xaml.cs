using Microsoft.Extensions.DependencyInjection;
using SkinHolderDesktop.Core;
using SkinHolderDesktop.Services;
using SkinHolderDesktop.Views.Dialogs;
using System.Diagnostics;
using System.Windows;
using Velopack;

namespace SkinHolderDesktop;

public partial class App : Application
{
    public static IServiceProvider? Services { get; private set; }

    private const string SingleInstanceMutexName = @"Local\SkinHolderDesktop";
    private readonly string feedUrl = "https://cdn.jagoba.dev/downloads/skinholder-desktop-latest";
    private Mutex? _singleInstanceMutex;

    protected override async void OnStartup(StartupEventArgs e)
    {
        VelopackApp.Build().Run();

        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(initiallyOwned: true, name: SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            CustomMessageBox.Show("SkinHolder", "SkinHolder ya está en ejecución.", CustomMessageBoxButton.OK, CustomMessageBoxIcon.Information);
            if (!Dispatcher.HasShutdownStarted)
                Shutdown();
            return;
        }

        try
        {
            Services = DependencyInjection.Configure();

            var sessionStorage = Services.GetRequiredService<ISessionStorage>();
            sessionStorage.DeleteLegacyCredentialsFile();

            var loginService = Services.GetRequiredService<ILoginService>();
            var windowService = Services.GetRequiredService<IWindowService>();

            var restored = false;
            string? restoreError = null;
            try
            {
                (restored, restoreError) = await loginService.TryRestoreSessionAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error restoring session: {ex.Message}");
                restoreError = "No se pudo conectar con el servidor para restaurar la sesión.";
            }

            if (restored)
                windowService.ShowMainWindow();
            else
                windowService.ShowLoginWindow(restoreError);

            if (Windows.Count == 0 && !Dispatcher.HasShutdownStarted)
            {
                Shutdown();
                return;
            }

            _ = Task.Run(CheckForUpdatesAsync);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error fatal al iniciar la aplicación: {ex.Message}");
            if (!Dispatcher.HasShutdownStarted)
                Shutdown();
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            var mgr = new UpdateManager(feedUrl);

            var updateInfo = await mgr.CheckForUpdatesAsync();

            if (updateInfo == null) return;

            await mgr.DownloadUpdatesAsync(updateInfo);

            await Dispatcher.InvokeAsync(() =>
            {
                var result = CustomMessageBox.Show("Actualización disponible", $"Nueva versión {updateInfo.TargetFullRelease.Version} disponible. ¿Reiniciar para actualizar?", CustomMessageBoxButton.YesNo, CustomMessageBoxIcon.Update);

                if (result == true) mgr.ApplyUpdatesAndRestart(updateInfo.TargetFullRelease);
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error checking for updates: {ex.Message}");
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (Services is not null)
        {
            var authSession = Services.GetRequiredService<IAuthSession>();
            if (authSession.IsAuthenticated && !authSession.KeepSignedIn && !string.IsNullOrWhiteSpace(authSession.RefreshToken))
            {
                var loginService = Services.GetRequiredService<ILoginService>();
                try
                {
                    Task.Run(() => loginService.LogoutAsync(TimeSpan.FromSeconds(2))).Wait(TimeSpan.FromSeconds(2));
                }
                catch
                {
                }
            }
        }

        if (_singleInstanceMutex is not null)
        {
            try
            {
                _singleInstanceMutex.ReleaseMutex();
            }
            catch
            {
            }

            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
        }

        base.OnExit(e);
    }
}
