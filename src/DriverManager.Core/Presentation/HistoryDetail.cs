using System.Globalization;
using DriverManager.Core.Models;

namespace DriverManager.Core.Presentation;

/// <summary>
/// Dados de detalhe de uma operação do histórico. Nunca expõe caminhos
/// internos crus (ex.: pasta de backup do usuário); apenas o resumo seguro.
/// </summary>
public sealed record HistoryDetail(
    string DeviceName,
    string StatusText,
    string DateText,
    string PreviousVersionText,
    string NewVersionText,
    string BackupText,
    string RollbackText,
    string NotesText)
{
    /// <summary>
    /// Versão anterior e nova formatadas em uma linha.
    /// </summary>
    public string VersionsText => $"{PreviousVersionText} → {NewVersionText}";

    /// <summary>
    /// Converte o status da operação em rótulo legível.
    /// </summary>
    public static string StatusLabel(OperationStatus status) =>
        status switch
        {
            OperationStatus.Success => "Sucesso",
            OperationStatus.Failed => "Falha",
            OperationStatus.RolledBack => "Rollback",
            OperationStatus.DryRun => "Simulação",
            _ => status.ToString()
        };

    /// <summary>
    /// Monta o detalhe seguro a partir do registro persistido.
    /// </summary>
    public static HistoryDetail FromEntry(UpdateHistoryEntry entry) =>
        new(
            DeviceName: entry.DeviceName,
            StatusText: StatusLabel(entry.Status),
            DateText: entry.OperationDate.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture),
            PreviousVersionText: entry.PreviousVersion ?? "-",
            NewVersionText: entry.NewVersion ?? "-",
            BackupText: string.IsNullOrWhiteSpace(entry.BackupPath)
                ? "Sem backup registrado"
                : "Backup disponível (registro local)",
            RollbackText: entry.RollbackAvailable ? "Disponível" : "Indisponível",
            NotesText: string.IsNullOrWhiteSpace(entry.Notes) ? "-" : entry.Notes.Trim());
}
