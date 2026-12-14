using DriverManager.Core.Results;

namespace DriverManager.Core.Backup;

/// <summary>
/// Creates Windows System Restore points prior to driver modifications.
/// </summary>
public interface IRestorePointService
{
    /// <summary>
    /// Executes the create restore point operation asynchronously.
    /// </summary>
    Task<RestorePointResult> CreateRestorePointAsync(
        string description,
        CancellationToken cancellationToken = default);
}
