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

/// <summary>
/// Progresso reportado pelo orquestrador a cada fase de um item de atualização.
/// </summary>
/// <param name="Phase">The phase value.</param>
/// <param name="Message">The message value.</param>
/// <param name="ItemIndex">The item index value.</param>
/// <param name="TotalItems">The total items value.</param>
public sealed record InstallProgress(
    InstallPhase Phase,
    string Message,
    int ItemIndex = 1,
    int TotalItems = 1)
{
    /// <summary>
    /// Gets or sets the phase percent.
    /// </summary>
    public int PhasePercent => Phase switch
    {
        InstallPhase.Backup => 15,
        InstallPhase.Download => 45,
        InstallPhase.Validation => 70,
        InstallPhase.Installation => 90,
        _ => 0
    };

    /// <summary>
    /// Gets or sets the percentage.
    /// </summary>
    public int Percentage
    {
        get
        {
            int total = Math.Max(1, TotalItems);
            int index = Math.Clamp(ItemIndex, 1, total);
            return ((index - 1) * 100 + PhasePercent) / total;
        }
    }
}
