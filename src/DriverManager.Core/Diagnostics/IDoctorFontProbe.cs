namespace DriverManager.Core.Diagnostics;

/// <summary>Verifica disponibilidade das fontes de interface/fallback.</summary>
public interface IDoctorFontProbe
{
    /// <summary>
    /// Executes the check operation.
    /// </summary>
    DoctorCheckResult Check();
}
