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

/// <summary>
/// Represents the inventory row record.
/// </summary>
/// <param name="Item">The item value.</param>
/// <param name="Name">The name value.</param>
/// <param name="DeviceClass">The device class value.</param>
/// <param name="Version">The version value.</param>
/// <param name="InfName">The inf name value.</param>
/// <param name="StatusText">The status text value.</param>
/// <param name="IsHealthy">The is healthy value.</param>
/// <summary>
/// Represents the inventory row record.
/// </summary>
public sealed record InventoryRow(
    DeviceInventoryItem Item,
    string Name,
    string DeviceClass,
    string Version,
    string InfName,
    string StatusText,
    bool IsHealthy)
{
    /// <summary>
    /// Gets or sets the subtitle.
    /// </summary>
    public string Subtitle => $"{DeviceClass} · {Version} · {InfName}";

    /// <summary>
    /// Executes the from item operation.
    /// </summary>
    public static InventoryRow FromItem(DeviceInventoryItem item)
    {
        return new InventoryRow(
            Item: item,
            Name: item.Device.Name,
            DeviceClass: item.Device.DeviceClass ?? "-",
            Version: item.InstalledDriver?.DriverVersion ?? "-",
            InfName: item.InstalledDriver?.InfName ?? "-",
            StatusText: item.Device.Status.ToString(),
            IsHealthy: item.Device.Status == DeviceStatus.Ok);
    }
}

/// <summary>
/// Represents the ignored update row record.
/// </summary>
/// <param name="Item">The item value.</param>
/// <param name="TargetKey">The target key value.</param>
/// <param name="ReasonText">The reason text value.</param>
/// <param name="CreatedAtText">The created at text value.</param>
/// <summary>
/// Represents the ignored update row record.
/// </summary>
public sealed record IgnoredUpdateRow(
    IgnoredUpdate Item,
    string TargetKey,
    string ReasonText,
    string CreatedAtText)
{
    /// <summary>
    /// Executes the from ignored operation.
    /// </summary>
    public static IgnoredUpdateRow FromIgnored(IgnoredUpdate item) =>
        new(
            Item: item,
            TargetKey: item.TargetKey,
            ReasonText: string.IsNullOrWhiteSpace(item.Reason) ? "-" : item.Reason,
            CreatedAtText: item.CreatedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture));
}

/// <summary>
/// Represents the history row record.
/// </summary>
/// <param name="Entry">The entry value.</param>
/// <param name="DateText">The date text value.</param>
/// <param name="PreviousVersionText">The previous version text value.</param>
/// <param name="NewVersionText">The new version text value.</param>
/// <summary>
/// Represents the history row record.
/// </summary>
public sealed record HistoryRow(
    UpdateHistoryEntry Entry,
    string DateText,
    string PreviousVersionText,
    string NewVersionText)
{
    /// <summary>
    /// Executes the from entry operation.
    /// </summary>
    public static HistoryRow FromEntry(UpdateHistoryEntry entry) =>
        new(
            Entry: entry,
            DateText: entry.OperationDate.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture),
            PreviousVersionText: entry.PreviousVersion ?? "-",
            NewVersionText: entry.NewVersion ?? "-");
}
