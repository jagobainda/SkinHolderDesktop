using Microsoft.Extensions.DependencyInjection;
using SkinHolderDesktop.ViewModels;
using SkinHolderDesktop.Views;
using System.Diagnostics;
using System.Windows;

namespace SkinHolderDesktop.Services;

public interface IWindowService
{
    public void ShowMainWindow();
    public void ShowLoginWindow(string? errorMessage = null);
}

public class WindowService(IServiceProvider serviceProvider) : IWindowService
{
    public void ShowMainWindow() => RunOnUiThread(() =>
    {
        var app = Application.Current;
        if (app is null || app.Dispatcher.HasShutdownStarted) return;

        var existingLoginWindows = app.Windows.OfType<LoginWindow>().ToList();

        var mainWindow = serviceProvider.GetRequiredService<MainWindow>();
        app.MainWindow = mainWindow;
        mainWindow.Show();

        foreach (var loginWindow in existingLoginWindows)
            loginWindow.Close();
    });

    public void ShowLoginWindow(string? errorMessage = null) => RunOnUiThread(() =>
    {
        var app = Application.Current;
        if (app is null || app.Dispatcher.HasShutdownStarted) return;

        var existingLogin = app.Windows.OfType<LoginWindow>().FirstOrDefault();
        LoginWindow loginWindow;

        if (existingLogin is not null)
        {
            loginWindow = existingLogin;
            if (!string.IsNullOrWhiteSpace(errorMessage) && loginWindow.DataContext is LoginViewModel existingVm)
                existingVm.ErrorText = errorMessage;

            app.MainWindow = loginWindow;
            loginWindow.Activate();
        }
        else
        {
            loginWindow = serviceProvider.GetRequiredService<LoginWindow>();
            if (!string.IsNullOrWhiteSpace(errorMessage) && loginWindow.DataContext is LoginViewModel vm)
                vm.ErrorText = errorMessage;

            app.MainWindow = loginWindow;
            loginWindow.Show();
        }

        var windowsToClose = app.Windows.Cast<Window>().Where(w => w != loginWindow).ToList();
        foreach (var window in windowsToClose)
            window.Close();
    });

    private static void RunOnUiThread(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted) return;

        void Execute()
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error gestionando ventanas: {ex.Message}");
                if (Application.Current is { Windows.Count: 0 } app && !app.Dispatcher.HasShutdownStarted)
                    app.Shutdown();
            }
        }

        if (dispatcher.CheckAccess())
            Execute();
        else
            _ = dispatcher.InvokeAsync(Execute);
    }
}
