namespace DriverManager.Core.Installation;

/// <summary>
/// Fases observáveis da atualização de um item (backup → download → validação → instalação).
/// </summary>
public enum InstallPhase
{
    /// <summary>
    /// Represents the backup value.
    /// </summary>
    Backup,
    /// <summary>
    /// Represents the download value.
    /// </summary>
    Download,
    /// <summary>
    /// Represents the validation value.
    /// </summary>
    Validation,
    /// <summary>
    /// Represents the installation value.
    /// </summary>
    Installation
}
