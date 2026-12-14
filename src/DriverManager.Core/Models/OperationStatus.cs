namespace DriverManager.Core.Models;

/// <summary>
/// Outcome of a driver update, installation, or rollback operation.
/// </summary>
public enum OperationStatus
{
    /// <summary>
    /// Represents the success value.
    /// </summary>
    Success,
    /// <summary>
    /// Represents the failed value.
    /// </summary>
    Failed,
    /// <summary>
    /// Represents the rolled back value.
    /// </summary>
    RolledBack,
    /// <summary>
    /// Represents the dry run value.
    /// </summary>
    DryRun
}
