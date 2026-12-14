using DriverManager.Core.Settings;

namespace DriverManager.Core.Retention;

/// <summary>
/// Configuração de retenção para cache expirado, downloads temporários e backups antigos.
/// </summary>
/// <param name="CacheRetentionDays">The cache retention days value.</param>
/// <param name="TemporaryDownloadRetentionDays">The temporary download retention days value.</param>
/// <param name="MaxBackups">The max backups value.</param>
public sealed record RetentionPolicy(
    int CacheRetentionDays = 30,
    int TemporaryDownloadRetentionDays = 30,
    int MaxBackups = 200)
{
    /// <summary>
    /// Gets or sets the default.
    /// </summary>
    public static RetentionPolicy Default { get; } = new();

    /// <summary>
    /// Executes the from settings operation.
    /// </summary>
    public static RetentionPolicy FromSettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new RetentionPolicy(
            settings.CacheRetentionDays,
            settings.TemporaryDownloadRetentionDays,
            settings.MaxBackups);
    }

    /// <summary>
    /// Executes the normalize operation.
    /// </summary>
    public RetentionPolicy Normalize() => new(
        CacheRetentionDays: Math.Max(1, CacheRetentionDays),
        TemporaryDownloadRetentionDays: Math.Max(1, TemporaryDownloadRetentionDays),
        MaxBackups: Math.Max(1, MaxBackups));
}
