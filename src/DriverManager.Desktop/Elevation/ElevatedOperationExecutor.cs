using DriverManager.Core.Composition;
using DriverManager.Core.Elevation;
using System.Text.Json;
using DriverManager.Core.Backup;
using DriverManager.Core.Installation;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Results;

namespace DriverManager.Desktop.Elevation;

/// <summary>
/// Executa operações de escrita (já com privilégios) usadas tanto pelo processo
/// principal quanto pela instância elevada.
/// </summary>
public sealed class ElevatedOperationExecutor(AppServiceGraph services) : IElevatedOperationExecutor
{
    private static readonly JsonSerializerOptions CandidateJsonOptions = ElevationJson.Options;

    public Task<ElevationResult> ExecuteAsync(
        ElevatedOperationRequest request,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(request, progress: null, cancellationToken);

    public async Task<ElevationResult> ExecuteAsync(
        ElevatedOperationRequest request,
        IProgress<InstallProgress>? progress,
        CancellationToken cancellationToken = default)
    {
        OperationAudit.BeginCorrelation(request.CorrelationId);
        AppLog.Info("elevation.execute", "Executando operacao elevada.", new Dictionary<string, object?> { ["kind"] = request.Kind.ToString() });

        ElevationResult result = request.Kind switch
        {
            ElevatedOperationKind.ApplyCandidate => await ApplyCandidateAsync(request, progress, cancellationToken),
            ElevatedOperationKind.ApplyCandidates => await ApplyCandidatesAsync(request, progress, cancellationToken),
            ElevatedOperationKind.BackupDevice => await BackupDeviceAsync(request, cancellationToken),
            ElevatedOperationKind.BackupAll => await BackupAllAsync(request, cancellationToken),
            ElevatedOperationKind.CreateRestorePoint => await CreateRestorePointAsync(request, cancellationToken),
            ElevatedOperationKind.Rollback => await RollbackAsync(request, cancellationToken),
            _ => ElevationResult.Failure(ErrorCode.ElevationUnknownOperation, $"Operação elevada desconhecida: {request.Kind}.")
        };

        OperationAudit.Record(
            "elevated." + request.Kind.ToString().ToLowerInvariant(),
            result.Succeeded ? (request.DryRun ? "dry-run" : "success") : "failed",
            new Dictionary<string, object?>
            {
                ["dryRun"] = request.DryRun,
                ["historyId"] = result.HistoryId,
                ["rebootRequired"] = result.RebootRequired
            });
        return result;
    }

    private async Task<ElevationResult> ApplyCandidateAsync(
        ElevatedOperationRequest request,
        IProgress<InstallProgress>? progress,
        CancellationToken cancellationToken)
    {
        DriverCandidate? candidate = DeserializeCandidate(request.CandidateJson);
        if (candidate is null)
        {
            return ElevationResult.Failure(ErrorCode.ElevationInvalidRequest, "Pedido de instalação inválido (candidato ausente).");
        }

        OrchestrationResult result = await services.Orchestrator.ApplyCandidateAsync(
            candidate,
            request.DryRun,
            request.CreateRestorePoint,
            progress,
            cancellationToken);

        return new ElevationResult(result.Succeeded, result.RebootRequired, result.HistoryId, result.Message, result.ErrorCode);
    }

    private async Task<ElevationResult> ApplyCandidatesAsync(
        ElevatedOperationRequest request,
        IProgress<InstallProgress>? progress,
        CancellationToken cancellationToken)
    {
        List<DriverCandidate>? candidates = DeserializeCandidates(request.CandidatesJson);
        if (candidates is null || candidates.Count == 0)
        {
            return ElevationResult.Failure(ErrorCode.ElevationInvalidRequest, "Pedido de atualização em lote inválido (nenhum candidato).");
        }

        bool allSucceeded = true;
        bool anyReboot = false;
        long? lastHistoryId = null;
        int completed = 0;
        bool createRestorePoint = request.CreateRestorePoint;

        for (int index = 0; index < candidates.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DriverCandidate candidate = candidates[index];
            int itemIndex = index + 1;
            int totalItems = candidates.Count;
            IProgress<InstallProgress>? itemProgress = progress is null
                ? null
                : new ItemProgress(progress, itemIndex, totalItems);

            OrchestrationResult result = await services.Orchestrator.ApplyCandidateAsync(
                candidate,
                request.DryRun,
                createRestorePoint,
                itemProgress,
                cancellationToken);

            // Um único ponto de restauração cobre o lote inteiro.
            createRestorePoint = false;

            allSucceeded &= result.Succeeded;
            anyReboot |= result.RebootRequired;
            lastHistoryId = result.HistoryId ?? lastHistoryId;
            completed++;

            if (!result.Succeeded)
            {
                return new ElevationResult(
                    false,
                    anyReboot,
                    lastHistoryId,
                    $"Lote interrompido em {completed}/{candidates.Count}: {result.Message}",
                    result.ErrorCode);
            }
        }

        return new ElevationResult(
            allSucceeded,
            anyReboot,
            lastHistoryId,
            $"{completed} item(ns) atualizado(s) com sucesso.");
    }

    private async Task<ElevationResult> BackupDeviceAsync(
        ElevatedOperationRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.DeviceId))
        {
            return ElevationResult.Failure(ErrorCode.ElevationInvalidRequest, "Pedido de backup inválido (dispositivo ausente).");
        }

        IReadOnlyList<DeviceInventoryItem> inventory = await services.Scanner.ScanAsync(cancellationToken);
        DeviceInventoryItem? item = inventory.FirstOrDefault(i =>
            i.Device.DeviceId.Equals(request.DeviceId, StringComparison.OrdinalIgnoreCase));

        if (item is null)
        {
            return ElevationResult.Failure(ErrorCode.ElevationDeviceNotFound, $"Dispositivo '{request.DeviceId}' não encontrado no inventário atual.");
        }

        BackupExecutionResult result = await services.BackupService.BackupDeviceAsync(
            item,
            outputDirectory: null,
            request.CreateRestorePoint,
            cancellationToken);

        return new ElevationResult(result.Succeeded, false, null, result.Message, result.ErrorCode);
    }

    private async Task<ElevationResult> BackupAllAsync(
        ElevatedOperationRequest request,
        CancellationToken cancellationToken)
    {
        BackupExecutionResult result = await services.BackupService.BackupAllAsync(
            null,
            request.CreateRestorePoint,
            cancellationToken);

        return new ElevationResult(result.Succeeded, false, null, result.Message, result.ErrorCode);
    }

    private async Task<ElevationResult> CreateRestorePointAsync(
        ElevatedOperationRequest request,
        CancellationToken cancellationToken)
    {
        string description = string.IsNullOrWhiteSpace(request.Description)
            ? "DriverManager Manual Restore Point"
            : request.Description;

        RestorePointResult result = await services.RestorePointService.CreateRestorePointAsync(description, cancellationToken);
        bool succeeded = result.Outcome == RestorePointOutcome.Created;

        return new ElevationResult(succeeded, false, null, result.Message, result.ErrorCode);
    }

    private async Task<ElevationResult> RollbackAsync(
        ElevatedOperationRequest request,
        CancellationToken cancellationToken)
    {
        if (request.HistoryId is null)
        {
            return ElevationResult.Failure(ErrorCode.ElevationInvalidRequest, "Pedido de rollback inválido (histórico ausente).");
        }

        OrchestrationResult result = await services.Orchestrator.RollbackAsync(
            request.HistoryId.Value,
            request.DryRun,
            cancellationToken);

        return new ElevationResult(result.Succeeded, result.RebootRequired, result.HistoryId, result.Message, result.ErrorCode);
    }

    private sealed class ItemProgress(IProgress<InstallProgress> inner, int itemIndex, int totalItems)
        : IProgress<InstallProgress>
    {
        public void Report(InstallProgress value) =>
            inner.Report(value with { ItemIndex = itemIndex, TotalItems = totalItems });
    }

    private static DriverCandidate? DeserializeCandidate(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? null
            : JsonSerializer.Deserialize<DriverCandidate>(json, CandidateJsonOptions);

    private static List<DriverCandidate>? DeserializeCandidates(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? null
            : JsonSerializer.Deserialize<List<DriverCandidate>>(json, CandidateJsonOptions);
}
