namespace DriverManager.Core.Diagnostics;

/// <summary>Resultado de uma checagem simples de diagnóstico.</summary>
/// <param name="Status">The status value.</param>
/// <param name="Summary">The summary value.</param>
/// <param name="Details">The details value.</param>
public sealed record DoctorCheckResult(
    DoctorStatus Status,
    string Summary,
    IReadOnlyDictionary<string, string>? Details = null);
