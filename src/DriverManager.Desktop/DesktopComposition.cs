using DriverManager.Core.Composition;
using DriverManager.Core.Settings;
using DriverManager.Core.System;
using DriverManager.Desktop.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace DriverManager.Desktop;

/// <summary>
/// Registra o grafo de serviços do app desktop no container de DI, resolvido
/// uma única vez em <see cref="App.OnStartup"/> (ARCH-06).
/// </summary>
internal static class DesktopComposition
{
    public static IServiceCollection CreateServices(
        JsonSettingsStore settingsStore,
        AppSettings settings,
        Action<Action>? dispatch = null)
    {
        ArgumentNullException.ThrowIfNull(settingsStore);
        ArgumentNullException.ThrowIfNull(settings);

        var services = new ServiceCollection();
        services.AddSingleton(settingsStore);
        services.AddSingleton(settings);
        services.AddSingleton<IStartupManager, WindowsRegistryStartupManager>();
        services.AddSingleton(_ => AppServiceGraph.Create());
        services.AddSingleton(sp => new MainViewModel(
            sp.GetRequiredService<AppServiceGraph>(),
            sp.GetRequiredService<JsonSettingsStore>(),
            sp.GetRequiredService<IStartupManager>(),
            sp.GetRequiredService<AppSettings>(),
            dispatch));
        services.AddSingleton<MainWindow>();
        return services;
    }
}
