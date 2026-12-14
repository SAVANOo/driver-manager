namespace DriverManager.Core.Diagnostics;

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
