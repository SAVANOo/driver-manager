using System.Globalization;
using System.Management;
using DriverManager.Core.Observability;
using DriverManager.Core.Results;

namespace DriverManager.Core.Backup;

/// <summary>
/// Creates a Windows System Restore point via WMI root\default:SystemRestore.
/// </summary>
public sealed class WmiRestorePointService : IRestorePointService
{
    private const int DeviceDriverInstallType = 10;
    private const int BeginSystemChangeEvent = 100;

    /// <summary>
    /// Executes the create restore point operation asynchronously.
    /// </summary>
    public async Task<RestorePointResult> CreateRestorePointAsync(
        string description,
        CancellationToken cancellationToken = default)
    {
        RestorePointResult result = await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var scope = new ManagementScope(@"\\localhost\root\default");
                scope.Connect();

                using var restoreClass = new ManagementClass(scope, new ManagementPath("SystemRestore"), null);
                using ManagementBaseObject inParams = restoreClass.GetMethodParameters("CreateRestorePoint");
                inParams["Description"] = string.IsNullOrWhiteSpace(description)
                    ? "DriverManager Pre-Update Restore Point"
                    : description;
                inParams["RestorePointType"] = DeviceDriverInstallType;
                inParams["EventType"] = BeginSystemChangeEvent;

                using ManagementBaseObject outParams = restoreClass.InvokeMethod("CreateRestorePoint", inParams, null);
                uint returnValue = Convert.ToUInt32(outParams["ReturnValue"], CultureInfo.InvariantCulture);

                if (returnValue == 0)
                {
                    return new RestorePointResult(RestorePointOutcome.Created, "Ponto de restauraÃ§Ã£o criado com sucesso.");
                }

                // Error 1058 / 1260 / cooldown throttling can occur when System Restore is disabled or recently created.
                return new RestorePointResult(
                    RestorePointOutcome.SkippedCooldownOrDisabled,
                    $"SystemRestore retornou cÃ³digo {returnValue} (proteÃ§Ã£o desabilitada ou cooldown de 24h ativo).",
                    ErrorCode.RestorePointSkipped);
            }
            catch (Exception ex)
            {
                return new RestorePointResult(
                    RestorePointOutcome.Failed,
                    $"Falha ao criar ponto de restauraÃ§Ã£o: {ex.Message}",
                    ErrorCode.RestorePointFailed);
            }
        }, cancellationToken);

        OperationAudit.Record(
            "restorepoint.create",
            result.Outcome.ToString().ToLowerInvariant(),
            new Dictionary<string, object?> { ["outcome"] = result.Outcome.ToString() });
        return result;
    }
}
