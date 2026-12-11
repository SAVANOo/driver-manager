namespace DriverManager.Core.Models;

/// <summary>
/// Outcome of a driver update, installation, or rollback operation.
/// </summary>
public enum OperationStatus
{
    Success,
    Failed,
    RolledBack,
    DryRun
}
