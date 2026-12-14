namespace DriverManager.Core.Installation;

/// <summary>
/// Fases observáveis da atualização de um item (backup → download → validação → instalação).
/// </summary>
public enum InstallPhase
{
    Backup,
    Download,
    Validation,
    Installation
}

/// <summary>
/// Progresso reportado pelo orquestrador a cada fase de um item de atualização.
/// </summary>
public sealed record InstallProgress(
    InstallPhase Phase,
    string Message,
    int ItemIndex = 1,
    int TotalItems = 1)
{
    public int PhasePercent => Phase switch
    {
        InstallPhase.Backup => 15,
        InstallPhase.Download => 45,
        InstallPhase.Validation => 70,
        InstallPhase.Installation => 90,
        _ => 0
    };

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
