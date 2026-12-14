using System.Globalization;
using DriverManager.Core.Models;

namespace DriverManager.Core.Presentation;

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
    public string PriorityLabel => IsOptional ? "Opcional" : "Essencial";

    public string KindGroup => IsGameRuntime ? "game" : "driver";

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

public sealed record InventoryRow(
    DeviceInventoryItem Item,
    string Name,
    string DeviceClass,
    string Version,
    string InfName,
    string StatusText,
    bool IsHealthy)
{
    public string Subtitle => $"{DeviceClass} · {Version} · {InfName}";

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

public sealed record IgnoredUpdateRow(
    IgnoredUpdate Item,
    string TargetKey,
    string ReasonText,
    string CreatedAtText)
{
    public static IgnoredUpdateRow FromIgnored(IgnoredUpdate item) =>
        new(
            Item: item,
            TargetKey: item.TargetKey,
            ReasonText: string.IsNullOrWhiteSpace(item.Reason) ? "-" : item.Reason,
            CreatedAtText: item.CreatedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture));
}

public sealed record HistoryRow(
    UpdateHistoryEntry Entry,
    string DateText,
    string PreviousVersionText,
    string NewVersionText)
{
    public static HistoryRow FromEntry(UpdateHistoryEntry entry) =>
        new(
            Entry: entry,
            DateText: entry.OperationDate.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture),
            PreviousVersionText: entry.PreviousVersion ?? "-",
            NewVersionText: entry.NewVersion ?? "-");
}
