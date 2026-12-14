using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Installation;
using DriverManager.Core.Results;

namespace DriverManager.Core.Elevation;

/// <summary>
/// Enumerates elevated operation kind values.
/// </summary>
public enum ElevatedOperationKind
{
    /// <summary>
    /// Represents the apply candidate value.
    /// </summary>
    ApplyCandidate,
    /// <summary>
    /// Represents the apply candidates value.
    /// </summary>
    ApplyCandidates,
    /// <summary>
    /// Represents the backup device value.
    /// </summary>
    BackupDevice,
    /// <summary>
    /// Represents the backup all value.
    /// </summary>
    BackupAll,
    /// <summary>
    /// Represents the create restore point value.
    /// </summary>
    CreateRestorePoint,
    /// <summary>
    /// Represents the rollback value.
    /// </summary>
    Rollback
}
