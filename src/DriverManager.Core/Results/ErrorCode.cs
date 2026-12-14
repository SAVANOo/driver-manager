namespace DriverManager.Core.Results;

/// <summary>
/// Códigos enumerados de falha para operações do Core. A UI e a CLI devem
/// decidir comportamento por código, nunca por comparação de substring de mensagem.
/// </summary>
public enum ErrorCode
{
    None = 0,
    Unknown,

    NotAdministrator,
    HistoryNotFound,
    RollbackBackupUnavailable,
    LocalFileNotFound,
    LocalInfUnsigned,
    InvalidSignature,
    NoInfFound,
    UnsupportedPackage,
    InstallFailed,
    RollbackFailed,

    BackupFailed,
    BackupMissingInf,
    BackupExportFailed,
    RestorePointFailed,
    RestorePointSkipped,

    InstallCommandRejected,
    InstallerInfNotFound,
    InstallerCommandEmpty,
    InstallerBackupDirectoryNotFound,
    InstallerBackupNoInf,

    WuaUpdateIdInvalid,
    WuaComUnavailable,
    WuaUpdateNotFound,
    WuaDownloadFailed,
    WuaInstallFailed,
    WuaComFailure,
    WuaComTimeout,

    ElevationExecutableNotFound,
    ElevationCancelled,
    ElevationNoResult,
    ElevationInvalidResult,
    ElevationUnknownOperation,
    ElevationInvalidRequest,
    ElevationDeviceNotFound,
    ElevationFailed,

    DownloadInvalidUrl,
    DownloadSizeLimitExceeded,
    DownloadUnexpectedContentType,
    DownloadChecksumMismatch,
    DownloadRedirectInvalid,
    DownloadRedirectLimit,
    DownloadHttpsRequired,
    DownloadHostNotAllowed,

    ExtractionPathTraversal,
    ExtractionTooManyEntries,
    ExtractionTooManyInfFiles,
    ExtractionSizeLimitExceeded,
    ExtractionCompressionRatioExceeded,
    ExtractionFailed,

    DatabaseNewerVersion,

    CliUnknownOption,
    CliMissingValue
}
