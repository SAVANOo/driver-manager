using DriverManager.Core.Catalog;
using DriverManager.Core.Results;

namespace DriverManager.Core.Installation;

/// <summary>
/// Uses Windows Update Agent COM (IUpdateDownloader + IUpdateInstaller) to install pending WUA driver updates.
/// Toda chamada COM roda isolada em thread STA dedicada com timeout e erro tipado.
/// </summary>
public sealed class ComWuaInstaller : IWuaInstaller
{
    private const int OrcSucceeded = 2;
    private const int OrcSucceededWithErrors = 3;

    private readonly TimeSpan _comTimeout;

    /// <summary>
    /// Initializes a new instance of <see cref="ComWuaInstaller"/>.
    /// </summary>
    public ComWuaInstaller(TimeSpan? comTimeout = null)
    {
        _comTimeout = comTimeout ?? WuaComRunner.DefaultTimeout;
        if (_comTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(comTimeout), "O timeout da chamada WUA deve ser positivo.");
        }
    }

    /// <summary>
    /// Executes the install by update id operation asynchronously.
    /// </summary>
    public async Task<InstallExecutionResult> InstallByUpdateIdAsync(
        string updateId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(updateId))
        {
            return new InstallExecutionResult(false, false, "UpdateID do Windows Update inválido.", ErrorCode.WuaUpdateIdInvalid);
        }

        try
        {
            return await WuaComRunner.RunAsync(
                () => InstallOnComThread(updateId),
                _comTimeout,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (WuaComException ex)
        {
            return new InstallExecutionResult(false, false, $"Erro WUA COM: {ex.Message}", ex.ErrorCode);
        }
    }

    private static InstallExecutionResult InstallOnComThread(string updateId)
    {
        Type? sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session");
        Type? collType = Type.GetTypeFromProgID("Microsoft.Update.UpdateColl");
        if (sessionType is null || collType is null)
        {
            return new InstallExecutionResult(false, false, "Windows Update Agent COM indisponível neste sistema.", ErrorCode.WuaComUnavailable);
        }

        try
        {
            dynamic session = Activator.CreateInstance(sessionType)!;
            dynamic searcher = session.CreateUpdateSearcher();
            searcher.Online = false;

            dynamic searchResult = searcher.Search("IsInstalled=0 and Type='Driver'");
            dynamic updates = searchResult.Updates;
            int count = (int)updates.Count;

            dynamic? targetUpdate = null;
            for (int i = 0; i < count; i++)
            {
                dynamic candidate = updates.Item(i);
                string? candidateId = candidate.Identity?.UpdateID as string;
                if (!string.IsNullOrWhiteSpace(candidateId) &&
                    candidateId.Equals(updateId, StringComparison.OrdinalIgnoreCase))
                {
                    targetUpdate = candidate;
                    break;
                }
            }

            if (targetUpdate is null)
            {
                return new InstallExecutionResult(
                    false,
                    false,
                    $"Atualização WUA '{updateId}' não encontrada entre os drivers pendentes.",
                    ErrorCode.WuaUpdateNotFound);
            }

            dynamic coll = Activator.CreateInstance(collType)!;
            coll.Add(targetUpdate);

            if (!(bool)targetUpdate.IsDownloaded)
            {
                dynamic downloader = session.CreateUpdateDownloader();
                downloader.Updates = coll;
                dynamic downloadResult = downloader.Download();
                int dlCode = (int)downloadResult.ResultCode;
                if (dlCode is not (OrcSucceeded or OrcSucceededWithErrors))
                {
                    return new InstallExecutionResult(
                        false,
                        false,
                        $"Falha ao baixar driver via WUA (ResultCode={dlCode}).",
                        ErrorCode.WuaDownloadFailed);
                }
            }

            dynamic installer = session.CreateUpdateInstaller();
            installer.Updates = coll;
            dynamic installResult = installer.Install();
            int instCode = (int)installResult.ResultCode;
            bool rebootRequired = (bool)installResult.RebootRequired;
            bool succeeded = instCode is OrcSucceeded or OrcSucceededWithErrors;

            return new InstallExecutionResult(
                Succeeded: succeeded,
                RebootRequired: rebootRequired,
                Output: $"WUA Install ResultCode={instCode}, RebootRequired={rebootRequired}",
                ErrorCode: succeeded ? ErrorCode.None : ErrorCode.WuaInstallFailed);
        }
        catch (Exception ex)
        {
            return new InstallExecutionResult(false, false, $"Erro WUA COM: {ex.Message}", ErrorCode.WuaComFailure);
        }
    }
}
