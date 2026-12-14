namespace DriverManager.Core.Diagnostics;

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
