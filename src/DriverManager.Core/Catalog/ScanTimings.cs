using System.Diagnostics;
using DriverManager.Core.Models;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Timings de um scan completo: enumeração de hardware, cada provedor e o total.
/// </summary>
/// <param name="HardwareMs">The hardware ms value.</param>
/// <param name="Providers">The providers value.</param>
/// <param name="TotalMs">The total ms value.</param>
public sealed record ScanTimings(
    long HardwareMs,
    IReadOnlyList<ProviderScanTiming> Providers,
    long TotalMs)
{
    private static readonly string[] KnownProviders = ["wua", "catalog", "winget"];

    /// <summary>
    /// Executes the provider key operation.
    /// </summary>
    public static string ProviderKey(ProviderSource source) => source switch
    {
        ProviderSource.WindowsUpdate => "wua",
        ProviderSource.MicrosoftUpdateCatalog => "catalog",
        ProviderSource.GameRuntime => "winget",
        ProviderSource.LocalPackage => "local",
        _ => source.ToString().ToLowerInvariant()
    };

    /// <summary>
    /// Executes the find provider operation.
    /// </summary>
    public ProviderScanTiming? FindProvider(string provider) =>
        Providers.FirstOrDefault(p => string.Equals(p.Provider, provider, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Executes the to log fields operation.
    /// </summary>
    public IReadOnlyDictionary<string, object?> ToLogFields()
    {
        var fields = new Dictionary<string, object?>
        {
            ["hardwareMs"] = HardwareMs,
            ["totalMs"] = TotalMs
        };

        foreach (string key in KnownProviders)
        {
            fields[$"{key}Ms"] = FindProvider(key)?.DurationMs ?? -1;
        }

        return fields;
    }

    /// <summary>
    /// Executes the format inline operation.
    /// </summary>
    public string FormatInline()
    {
        var parts = new List<string> { $"hardware={HardwareMs}ms" };

        foreach (string key in KnownProviders)
        {
            ProviderScanTiming? timing = FindProvider(key);
            parts.Add(timing is null ? $"{key}=n/a" : $"{key}={timing.DurationMs}ms");
        }

        parts.Add($"total={TotalMs}ms");
        return "Timings: " + string.Join(' ', parts);
    }
}
