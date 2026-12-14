using DriverManager.Core.Composition;
using DriverManager.Core.Settings;
using DriverManager.Core.System;
using DriverManager.Desktop;
using DriverManager.Desktop.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace DriverManager.Tests.Desktop;

public sealed class DesktopCompositionTests
{
    [Fact]
    public void CreateServices_RegistersWindowAndTheServicesItResolves()
    {
        var store = new JsonSettingsStore(Path.Combine(Path.GetTempPath(), $"dm-{Guid.NewGuid():N}.json"));
        IServiceCollection services = DesktopComposition.CreateServices(store, new AppSettings());

        Type[] registered = services.Select(static d => d.ServiceType).ToArray();

        Assert.Contains(typeof(JsonSettingsStore), registered);
        Assert.Contains(typeof(AppSettings), registered);
        Assert.Contains(typeof(IStartupManager), registered);
        Assert.Contains(typeof(AppServiceGraph), registered);
        Assert.Contains(typeof(MainViewModel), registered);
        Assert.Contains(typeof(MainWindow), registered);
    }

    [Fact]
    public void MainWindow_CodeBehindDoesNotInstantiateServices()
    {
        string codeBehind = File.ReadAllText(DesktopFile("MainWindow.xaml.cs"));
        string form = File.ReadAllText(DesktopFile("MainWindow.Form.cs"));

        Assert.DoesNotContain("AppServiceGraph.Create", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("new MainViewModel", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("new WindowsRegistryStartupManager", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("new WindowsRegistryStartupManager", form, StringComparison.Ordinal);
    }

    private static string DesktopFile(string fileName)
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "DriverManager.sln")))
            {
                return Path.Combine(current.FullName, "src", "DriverManager.Desktop", fileName);
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Raiz do repositório não encontrada.");
    }
}
