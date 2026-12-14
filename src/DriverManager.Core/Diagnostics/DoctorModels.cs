namespace DriverManager.Core.Diagnostics;

/// <summary>Status de uma checagem do comando <c>doctor</c>.</summary>
public enum DoctorStatus
{
    /// <summary>
    /// Represents the ok value.
    /// </summary>
    Ok,
    /// <summary>
    /// Represents the warning value.
    /// </summary>
    Warning,
    /// <summary>
    /// Represents the error value.
    /// </summary>
    Error
}

/// <summary>Resultado de uma checagem simples de diagnóstico.</summary>
/// <param name="Status">The status value.</param>
/// <param name="Summary">The summary value.</param>
/// <param name="Details">The details value.</param>
public sealed record DoctorCheckResult(
    DoctorStatus Status,
    string Summary,
    IReadOnlyDictionary<string, string>? Details = null);

/// <summary>Resultado da checagem somente leitura do banco SQLite local.</summary>
/// <param name="Exists">The exists value.</param>
/// <param name="SchemaVersion">The schema version value.</param>
/// <param name="ExpectedSchemaVersion">The expected schema version value.</param>
/// <param name="IntegrityOk">The integrity ok value.</param>
/// <param name="Status">The status value.</param>
/// <param name="Summary">The summary value.</param>
public sealed record DoctorDatabaseResult(
    bool Exists,
    int? SchemaVersion,
    int ExpectedSchemaVersion,
    bool? IntegrityOk,
    DoctorStatus Status,
    string Summary);

/// <summary>Resultado da verificação do próprio executável (SHA-256 e Authenticode).</summary>
/// <param name="Path">The path value.</param>
/// <param name="Sha256">The sha256 value.</param>
/// <param name="AuthenticodeStatus">The authenticode status value.</param>
/// <param name="Status">The status value.</param>
/// <param name="Summary">The summary value.</param>
public sealed record DoctorBinaryResult(
    string Path,
    string Sha256,
    string AuthenticodeStatus,
    DoctorStatus Status,
    string Summary);

/// <summary>Relatório completo emitido pelo comando <c>driver-manager doctor</c>.</summary>
/// <param name="Version">The version value.</param>
/// <param name="IsAdministrator">The is administrator value.</param>
/// <param name="Pnp">The pnp value.</param>
/// <param name="Database">The database value.</param>
/// <param name="Fonts">The fonts value.</param>
/// <param name="Network">The network value.</param>
/// <param name="Autostart">The autostart value.</param>
/// <param name="Binary">The binary value.</param>
/// <param name="Healthy">The healthy value.</param>
public sealed record DoctorReport(
    string Version,
    bool IsAdministrator,
    DoctorCheckResult Pnp,
    DoctorDatabaseResult Database,
    DoctorCheckResult Fonts,
    DoctorCheckResult Network,
    DoctorCheckResult Autostart,
    DoctorBinaryResult Binary,
    bool Healthy);
