using DriverManager.Core.Elevation;
using DriverManager.Core.Results;

namespace DriverManager.Desktop;

/// <summary>
/// Traduz <see cref="ErrorCode"/> em mensagem de UI (Rule UI-03 / ARCH-07).
/// A ViewModel nunca compara nem exibe mensagens internas do Core por substring.
/// </summary>
internal static class OperationErrorPresenter
{
    public static string ToMessage(ElevationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.ErrorCode == ErrorCode.None ? result.Message : Map(result.ErrorCode);
    }

    public static string Map(ErrorCode errorCode) => errorCode switch
    {
        ErrorCode.None => string.Empty,
        ErrorCode.NotAdministrator => Strings.Get("ErrorNotAdministrator"),
        ErrorCode.HistoryNotFound => Strings.Get("ErrorHistoryNotFound"),
        ErrorCode.RollbackBackupUnavailable => Strings.Get("ErrorRollbackBackupUnavailable"),
        ErrorCode.LocalFileNotFound => Strings.Get("ErrorLocalFileNotFound"),
        ErrorCode.LocalInfUnsigned => Strings.Get("ErrorLocalInfUnsigned"),
        ErrorCode.InvalidSignature => Strings.Get("ErrorInvalidSignature"),
        ErrorCode.NoInfFound => Strings.Get("ErrorNoInfFound"),
        ErrorCode.UnsupportedPackage => Strings.Get("ErrorUnsupportedPackage"),
        ErrorCode.InstallFailed or ErrorCode.InstallerInfNotFound or ErrorCode.InstallerCommandEmpty
            or ErrorCode.InstallerBackupDirectoryNotFound or ErrorCode.InstallerBackupNoInf
            or ErrorCode.InstallCommandRejected => Strings.Get("ErrorInstallFailed"),
        ErrorCode.RollbackFailed => Strings.Get("ErrorRollbackFailed"),
        ErrorCode.BackupFailed or ErrorCode.BackupMissingInf or ErrorCode.BackupExportFailed
            => Strings.Get("ErrorBackupFailed"),
        ErrorCode.RestorePointFailed => Strings.Get("ErrorRestorePointFailed"),
        ErrorCode.RestorePointSkipped => Strings.Get("ErrorRestorePointSkipped"),
        ErrorCode.WuaUpdateIdInvalid or ErrorCode.WuaComUnavailable or ErrorCode.WuaUpdateNotFound
            or ErrorCode.WuaDownloadFailed or ErrorCode.WuaInstallFailed or ErrorCode.WuaComFailure
            or ErrorCode.WuaComTimeout
            => Strings.Get("ErrorWuaFailed"),
        ErrorCode.ElevationCancelled => Strings.Get("ErrorElevationCancelled"),
        ErrorCode.ElevationNoResult => Strings.Get("ErrorElevationNoResult"),
        ErrorCode.ElevationInvalidResult => Strings.Get("ErrorElevationInvalidResult"),
        ErrorCode.ElevationExecutableNotFound or ErrorCode.ElevationUnknownOperation
            or ErrorCode.ElevationInvalidRequest or ErrorCode.ElevationDeviceNotFound
            => Strings.Get("ErrorElevationUnavailable"),
        ErrorCode.ElevationFailed => Strings.Get("ErrorElevationFailed"),
        ErrorCode.DownloadInvalidUrl or ErrorCode.DownloadSizeLimitExceeded
            or ErrorCode.DownloadUnexpectedContentType or ErrorCode.DownloadChecksumMismatch
            or ErrorCode.DownloadRedirectInvalid or ErrorCode.DownloadRedirectLimit
            or ErrorCode.DownloadHttpsRequired or ErrorCode.DownloadHostNotAllowed
            => Strings.Get("ErrorDownloadFailed"),
        ErrorCode.ExtractionPathTraversal or ErrorCode.ExtractionTooManyEntries
            or ErrorCode.ExtractionTooManyInfFiles or ErrorCode.ExtractionSizeLimitExceeded
            or ErrorCode.ExtractionCompressionRatioExceeded or ErrorCode.ExtractionFailed
            => Strings.Get("ErrorExtractionFailed"),
        ErrorCode.DatabaseNewerVersion => Strings.Get("ErrorDatabaseNewerVersion"),
        _ => Strings.Get("ErrorUnknown")
    };
}
