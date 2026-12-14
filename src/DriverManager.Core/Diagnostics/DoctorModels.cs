namespace DriverManager.Core.Diagnostics;

/// <summary>Status de uma checagem do comando <c>doctor</c>.</summary>
public enum DoctorStatus
{
    Ok,
    Warning,
    Error
}

/// <summary>Resultado de uma checagem simples de diagnóstico.</summary>
public sealed record DoctorCheckResult(
    DoctorStatus Status,
    string Summary,
    IReadOnlyDictionary<string, string>? Details = null);

/// <summary>Resultado da checagem somente leitura do banco SQLite local.</summary>
public sealed record DoctorDatabaseResult(
    bool Exists,
    int? SchemaVersion,
    int ExpectedSchemaVersion,
    bool? IntegrityOk,
    DoctorStatus Status,
    string Summary);

/// <summary>Relatório completo emitido pelo comando <c>driver-manager doctor</c>.</summary>
public sealed record DoctorReport(
    string Version,
    bool IsAdministrator,
    DoctorCheckResult Pnp,
    DoctorDatabaseResult Database,
    DoctorCheckResult Fonts,
    DoctorCheckResult Network,
    DoctorCheckResult Autostart,
    bool Healthy);
