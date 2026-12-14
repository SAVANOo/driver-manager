using DriverManager.Core.Models;

namespace DriverManager.Core.Privacy;

/// <summary>
/// Pacote versionado de dados pessoais exportados para atender ao direito de portabilidade (LGPD).
/// </summary>
public sealed record PrivacyExport(
    int SchemaVersion,
    DateTimeOffset ExportedAt,
    IReadOnlyList<UpdateHistoryEntry> History,
    IReadOnlyList<IgnoredUpdate> IgnoredUpdates,
    IReadOnlyList<BackupRecord> Backups);
