using System.Globalization;
using DriverManager.Core.Models;

namespace DriverManager.Core.Presentation;

/// <summary>
/// Represents the scan candidate row record.
/// </summary>
/// <param name="Candidate">The candidate value.</param>
/// <param name="PackageId">The package id value.</param>
/// <param name="Title">The title value.</param>
/// <param name="SourceLabel">The source label value.</param>
/// <param name="CurrentVersion">The current version value.</param>
/// <param name="TargetVersion">The target version value.</param>
/// <param name="IsWhql">The is whql value.</param>
/// <param name="IsOptional">The is optional value.</param>
/// <param name="IsGameRuntime">The is game runtime value.</param>
/// <param name="ActionLabel">The action label value.</param>
/// <summary>
/// Represents the scan candidate row record.
/// </summary>
public sealed record ScanCandidateRow(
    DriverCandidate Candidate,
    string PackageId,
    string Title,
    string SourceLabel,
    string CurrentVersion,
    string TargetVersion,
    bool IsWhql,
    bool IsOptional,
    bool IsGameRuntime,
    string ActionLabel)
{
    /// <summary>
    /// Gets or sets the priority label.
    /// </summary>
    public string PriorityLabel => IsOptional ? "Opcional" : "Essencial";

    /// <summary>
    /// Gets or sets the kind group.
    /// </summary>
    public string KindGroup => IsGameRuntime ? "game" : "driver";

    /// <summary>
    /// Executes the from candidate operation.
    /// </summary>
    public static ScanCandidateRow FromCandidate(DriverCandidate candidate)
    {
        bool isGame = candidate.Package.Source == ProviderSource.GameRuntime;
        string title = candidate.InventoryItem?.Device.Name ?? candidate.Package.Title;
        string source = candidate.Package.Source switch
        {
            ProviderSource.WindowsUpdate => "Windows Update",
            ProviderSource.MicrosoftUpdateCatalog => "Update Catalog",
            ProviderSource.GameRuntime => "Componente de Jogo · Winget",
            _ => "Local"
        };

        string currentVer = candidate.InventoryItem?.InstalledDriver?.DriverVersion
            ?? (isGame ? "-" : "Ausente");

        string action = candidate.Classification == UpdateClassification.Missing ||
                        (candidate.Package.Version?.Contains("Not Installed", StringComparison.OrdinalIgnoreCase) ?? false)
            ? "Instalar"
            : "Atualizar";

        return new ScanCandidateRow(
            Candidate: candidate,
            PackageId: candidate.Package.PackageId,
            Title: title,
            SourceLabel: source,
            CurrentVersion: currentVer,
            TargetVersion: candidate.Package.Version ?? "-",
            IsWhql: candidate.Package.IsWhql,
            IsOptional: candidate.Package.IsOptional,
            IsGameRuntime: isGame,
            ActionLabel: action);
    }
}
