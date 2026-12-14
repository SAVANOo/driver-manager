using DriverManager.Core.Results;

namespace DriverManager.Core.Backup;

/// <summary>
/// Enumerates restore point outcome values.
/// </summary>
public enum RestorePointOutcome
{
    /// <summary>
    /// Represents the created value.
    /// </summary>
    Created,
    /// <summary>
    /// Represents the skipped cooldown or disabled value.
    /// </summary>
    SkippedCooldownOrDisabled,
    /// <summary>
    /// Represents the failed value.
    /// </summary>
    Failed
}
