namespace DriverManager.Core.Retention;

/// <summary>
/// Aplica a política de retenção sobre cache, downloads temporários e backups gerenciados.
/// </summary>
public interface IRetentionCleanupService
{
    Task<RetentionCleanupResult> CleanupAsync(
        RetentionPolicy policy,
        CancellationToken cancellationToken = default);
}
