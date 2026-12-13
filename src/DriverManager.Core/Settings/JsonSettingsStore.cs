using System.Text.Json;
using DriverManager.Core.Observability;

namespace DriverManager.Core.Settings;

/// <summary>
/// Persists desktop application preferences in %LOCALAPPDATA%\DriverManager\settings.json.
/// </summary>
public sealed class JsonSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _settingsPath;

    public JsonSettingsStore()
        : this(GetDefaultPath())
    {
    }

    public JsonSettingsStore(string settingsPath)
    {
        _settingsPath = settingsPath ?? throw new ArgumentNullException(nameof(settingsPath));
    }

    public static string GetDefaultPath()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "DriverManager", "settings.json");
    }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_settingsPath))
        {
            return new AppSettings();
        }

        try
        {
            await using FileStream stream = File.OpenRead(_settingsPath);
            AppSettings? loaded = await JsonSerializer.DeserializeAsync<AppSettings>(stream, JsonOptions, cancellationToken);
            return loaded ?? new AppSettings();
        }
        catch (Exception ex)
        {
            AppLog.Current.Log(
                LogLevel.Warning,
                "settings.load",
                "Falha ao ler configuracoes; usando padroes.",
                new Dictionary<string, object?> { ["path"] = _settingsPath },
                ex);
            return new AppSettings();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        string? dir = Path.GetDirectoryName(_settingsPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        await using FileStream stream = File.Create(_settingsPath);
        await JsonSerializer.SerializeAsync(stream, settings, JsonOptions, cancellationToken);
    }
}
