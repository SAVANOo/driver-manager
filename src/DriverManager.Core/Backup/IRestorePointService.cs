namespace DriverManager.Core.Backup;

public enum RestorePointOutcome
{
    Created,
    SkippedCooldownOrDisabled,
    Failed
}

public sealed record RestorePointResult(
    RestorePointOutcome Outcome,
    string Message);

/// <summary>
/// Creates Windows System Restore points prior to driver modifications.
/// </summary>
public interface IRestorePointService
{
    Task<RestorePointResult> CreateRestorePointAsync(
        string description,
        CancellationToken cancellationToken = default);
}
