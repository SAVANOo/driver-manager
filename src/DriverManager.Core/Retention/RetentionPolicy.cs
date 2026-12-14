using DriverManager.Core.Settings;

namespace DriverManager.Core.Retention;

/// <summary>
/// Configuração de retenção para cache expirado, downloads temporários e backups antigos.
/// </summary>
public sealed record RetentionPolicy(
    int CacheRetentionDays = 30,
    int TemporaryDownloadRetentionDays = 30,
    int MaxBackups = 200)
{
    public static RetentionPolicy Default { get; } = new();

    public static RetentionPolicy FromSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new RetentionPolicy(
            settings.CacheRetentionDays,
            settings.TemporaryDownloadRetentionDays,
            settings.MaxBackups);
    }

    public RetentionPolicy Normalize() => new(
        CacheRetentionDays: Math.Max(1, CacheRetentionDays),
        TemporaryDownloadRetentionDays: Math.Max(1, TemporaryDownloadRetentionDays),
        MaxBackups: Math.Max(1, MaxBackups));
}
