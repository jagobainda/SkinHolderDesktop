using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using SkinHolderDesktop.Services;
using SkinHolderDesktop.ViewModels;
using SkinHolderDesktop.ViewModels.Shared;
using SkinHolderDesktop.Views;
using SkinHolderDesktop.Views.Partials;
using SkinHolderDesktop.Views.Shared;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace SkinHolderDesktop.Core;

public static class DependencyInjection
{
    public static IServiceProvider Configure()
    {
        var services = new ServiceCollection();

        services.AddSingleton<GlobalViewModel>();
        services.AddSingleton<IAuthSession>(provider => provider.GetRequiredService<GlobalViewModel>());
        services.AddTransient<LoginViewModel>();
        services.AddTransient<MainViewModel>();
        services.AddTransient<RegistrosViewModel>();
        services.AddTransient<UserItemsViewModel>();
        services.AddTransient<UserSettingsViewModel>();

        services.AddTransient<RegistroDetailsViewModel>();
        services.AddTransient<RegistroListViewModel>();

        services.AddTransient<UserItemViewModel>();

        services.AddSingleton<ISessionStorage, SessionStorage>();
        services.AddSingleton<IWindowService, WindowService>();
        services.AddSingleton<ILoginService, LoginService>();
        services.AddSingleton<ILoggerService, LoggerService>();
        services.AddSingleton<ISteamRequestService, SteamRequestService>();
        services.AddSingleton<IExtSitesRequestService, ExtSitesRequestService>();
        services.AddSingleton<IRegistroService, RegistroService>();
        services.AddSingleton<IItemsService, ItemsService>();
        services.AddSingleton<IUserItemService, UserItemService>();
        services.AddSingleton<IUserSettingsService, UserSettingsService>();

        services.AddTransient<LoginWindow>();
        services.AddTransient<MainWindow>();
        services.AddTransient<RegistroDetails>();
        services.AddTransient<RegistroList>();

        services.AddTransient<Bienvenida>();
        services.AddTransient<Registros>();
        services.AddTransient<UserItems>();
        services.AddTransient<UserSettings>();

        services.AddSingleton<Func<Bienvenida>>(p => () => p.GetRequiredService<Bienvenida>());
        services.AddSingleton<Func<Registros>>(p => () => p.GetRequiredService<Registros>());
        services.AddSingleton<Func<UserItems>>(p => () => p.GetRequiredService<UserItems>());
        services.AddSingleton<Func<UserSettings>>(p => () => p.GetRequiredService<UserSettings>());
        services.AddSingleton<Func<RegistroDetailsViewModel>>(p => () => p.GetRequiredService<RegistroDetailsViewModel>());
        services.AddSingleton<Func<RegistroDetails>>(p => () => p.GetRequiredService<RegistroDetails>());
        services.AddSingleton<Func<RegistroListViewModel>>(p => () => p.GetRequiredService<RegistroListViewModel>());
        services.AddSingleton<Func<RegistroList>>(p => () => p.GetRequiredService<RegistroList>());

        services.AddSingleton<IMessenger, WeakReferenceMessenger>();

        services.AddSingleton(new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        var apiBaseAddress = new Uri("https://shapi.jagoba.dev");

        services.AddKeyedSingleton("auth", (_, _) => new HttpClient
        {
            BaseAddress = apiBaseAddress,
            Timeout = TimeSpan.FromSeconds(15)
        });

        services.AddSingleton<AuthHandler>();

        services.AddSingleton(provider =>
        {
            var authHandler = provider.GetRequiredService<AuthHandler>();
            authHandler.InnerHandler = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All };

            return new HttpClient(authHandler) { BaseAddress = apiBaseAddress };
        });

        services.AddKeyedSingleton("steam", (_, _) => new HttpClient { Timeout = TimeSpan.FromSeconds(15) });
        services.AddKeyedSingleton("csfloat", (_, _) => CreateMarketClient());
        services.AddKeyedSingleton("buff", (_, _) => CreateMarketClient());

        return services.BuildServiceProvider();
    }

    private static HttpClient CreateMarketClient() => new(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(30) };
}
