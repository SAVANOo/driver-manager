using DriverManager.Core.Models;

namespace DriverManager.Core.Privacy;

/// <summary>
/// Pacote versionado de dados pessoais exportados para atender ao direito de portabilidade (LGPD).
/// </summary>
/// <param name="SchemaVersion">The schema version value.</param>
/// <param name="ExportedAt">The exported at value.</param>
/// <param name="History">The history value.</param>
/// <param name="IgnoredUpdates">The ignored updates value.</param>
/// <param name="Backups">The backups value.</param>
public sealed record PrivacyExport(
    int SchemaVersion,
    DateTimeOffset ExportedAt,
    IReadOnlyList<UpdateHistoryEntry> History,
    IReadOnlyList<IgnoredUpdate> IgnoredUpdates,
    IReadOnlyList<BackupRecord> Backups);
