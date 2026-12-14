namespace DriverManager.Core.Results;

/// <summary>
/// Códigos enumerados de falha para operações do Core. A UI e a CLI devem
/// decidir comportamento por código, nunca por comparação de substring de mensagem.
/// </summary>
public enum ErrorCode
{
    /// <summary>
    /// Represents the none value.
    /// </summary>
    None = 0,
    /// <summary>
    /// Represents the unknown value.
    /// </summary>
    Unknown,

    /// <summary>
    /// Represents the not administrator value.
    /// </summary>
    NotAdministrator,
    /// <summary>
    /// Represents the history not found value.
    /// </summary>
    HistoryNotFound,
    /// <summary>
    /// Represents the rollback backup unavailable value.
    /// </summary>
    RollbackBackupUnavailable,
    /// <summary>
    /// Represents the local file not found value.
    /// </summary>
    LocalFileNotFound,
    /// <summary>
    /// Represents the local inf unsigned value.
    /// </summary>
    LocalInfUnsigned,
    /// <summary>
    /// Represents the invalid signature value.
    /// </summary>
    InvalidSignature,
    /// <summary>
    /// Represents the no inf found value.
    /// </summary>
    NoInfFound,
    /// <summary>
    /// Represents the unsupported package value.
    /// </summary>
    UnsupportedPackage,
    /// <summary>
    /// Represents the install failed value.
    /// </summary>
    InstallFailed,
    /// <summary>
    /// Represents the rollback failed value.
    /// </summary>
    RollbackFailed,

    /// <summary>
    /// Represents the backup failed value.
    /// </summary>
    BackupFailed,
    /// <summary>
    /// Represents the backup missing inf value.
    /// </summary>
    BackupMissingInf,
    /// <summary>
    /// Represents the backup export failed value.
    /// </summary>
    BackupExportFailed,
    /// <summary>
    /// Represents the restore point failed value.
    /// </summary>
    RestorePointFailed,
    /// <summary>
    /// Represents the restore point skipped value.
    /// </summary>
    RestorePointSkipped,

    /// <summary>
    /// Represents the install command rejected value.
    /// </summary>
    InstallCommandRejected,
    /// <summary>
    /// Represents the installer inf not found value.
    /// </summary>
    InstallerInfNotFound,
    /// <summary>
    /// Represents the installer command empty value.
    /// </summary>
    InstallerCommandEmpty,
    /// <summary>
    /// Represents the installer backup directory not found value.
    /// </summary>
    InstallerBackupDirectoryNotFound,
    /// <summary>
    /// Represents the installer backup no inf value.
    /// </summary>
    InstallerBackupNoInf,

    /// <summary>
    /// Represents the wua update id invalid value.
    /// </summary>
    WuaUpdateIdInvalid,
    /// <summary>
    /// Represents the wua com unavailable value.
    /// </summary>
    WuaComUnavailable,
    /// <summary>
    /// Represents the wua update not found value.
    /// </summary>
    WuaUpdateNotFound,
    /// <summary>
    /// Represents the wua download failed value.
    /// </summary>
    WuaDownloadFailed,
    /// <summary>
    /// Represents the wua install failed value.
    /// </summary>
    WuaInstallFailed,
    /// <summary>
    /// Represents the wua com failure value.
    /// </summary>
    WuaComFailure,
    /// <summary>
    /// Represents the wua com timeout value.
    /// </summary>
    WuaComTimeout,

    /// <summary>
    /// Represents the elevation executable not found value.
    /// </summary>
    ElevationExecutableNotFound,
    /// <summary>
    /// Represents the elevation cancelled value.
    /// </summary>
    ElevationCancelled,
    /// <summary>
    /// Represents the elevation no result value.
    /// </summary>
    ElevationNoResult,
    /// <summary>
    /// Represents the elevation invalid result value.
    /// </summary>
    ElevationInvalidResult,
    /// <summary>
    /// Represents the elevation unknown operation value.
    /// </summary>
    ElevationUnknownOperation,
    /// <summary>
    /// Represents the elevation invalid request value.
    /// </summary>
    ElevationInvalidRequest,
    /// <summary>
    /// Represents the elevation device not found value.
    /// </summary>
    ElevationDeviceNotFound,
    /// <summary>
    /// Represents the elevation failed value.
    /// </summary>
    ElevationFailed,

    /// <summary>
    /// Represents the download invalid url value.
    /// </summary>
    DownloadInvalidUrl,
    /// <summary>
    /// Represents the download size limit exceeded value.
    /// </summary>
    DownloadSizeLimitExceeded,
    /// <summary>
    /// Represents the download unexpected content type value.
    /// </summary>
    DownloadUnexpectedContentType,
    /// <summary>
    /// Represents the download checksum mismatch value.
    /// </summary>
    DownloadChecksumMismatch,
    /// <summary>
    /// Represents the download redirect invalid value.
    /// </summary>
    DownloadRedirectInvalid,
    /// <summary>
    /// Represents the download redirect limit value.
    /// </summary>
    DownloadRedirectLimit,
    /// <summary>
    /// Represents the download https required value.
    /// </summary>
    DownloadHttpsRequired,
    /// <summary>
    /// Represents the download host not allowed value.
    /// </summary>
    DownloadHostNotAllowed,

    /// <summary>
    /// Represents the extraction path traversal value.
    /// </summary>
    ExtractionPathTraversal,
    /// <summary>
    /// Represents the extraction too many entries value.
    /// </summary>
    ExtractionTooManyEntries,
    /// <summary>
    /// Represents the extraction too many inf files value.
    /// </summary>
    ExtractionTooManyInfFiles,
    /// <summary>
    /// Represents the extraction size limit exceeded value.
    /// </summary>
    ExtractionSizeLimitExceeded,
    /// <summary>
    /// Represents the extraction compression ratio exceeded value.
    /// </summary>
    ExtractionCompressionRatioExceeded,
    /// <summary>
    /// Represents the extraction failed value.
    /// </summary>
    ExtractionFailed,

    /// <summary>
    /// Represents the database newer version value.
    /// </summary>
    DatabaseNewerVersion,

    /// <summary>
    /// Representa um arquivo de estado com versão de schema desconhecida.
    /// </summary>
    StateExportUnsupportedVersion,

    /// <summary>
    /// Represents the cli unknown option value.
    /// </summary>
    CliUnknownOption,
    /// <summary>
    /// Represents the cli missing value value.
    /// </summary>
    CliMissingValue
}
