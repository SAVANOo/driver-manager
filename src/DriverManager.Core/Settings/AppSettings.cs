namespace DriverManager.Core.Settings;

/// <summary>
/// Represents the app settings record.
/// </summary>
/// <param name="Theme">The theme value.</param>
/// <param name="StartWithWindows">The start with windows value.</param>
/// <param name="AutoScanOnStartup">The auto scan on startup value.</param>
/// <param name="CreateRestorePoint">The create restore point value.</param>
/// <param name="AutoBackupBeforeUpdate">The auto backup before update value.</param>
/// <param name="RankingPolicy">The ranking policy value.</param>
/// <param name="IncludeOptionalInUpdateAll">The include optional in update all value.</param>
/// <param name="OnlineWua">The online wua value.</param>
/// <param name="IncludeCatalog">The include catalog value.</param>
/// <param name="CacheRetentionDays">The cache retention days value.</param>
/// <param name="TemporaryDownloadRetentionDays">The temporary download retention days value.</param>
/// <param name="MaxBackups">The max backups value.</param>
/// <param name="ScheduledScanEnabled">Whether the opt-in periodic scan task is enabled.</param>
/// <summary>
/// Represents the app settings record.
/// </summary>
public sealed record AppSettings(
    string Theme = "dark",
    bool StartWithWindows = false,
    bool AutoScanOnStartup = true,
    bool CreateRestorePoint = true,
    bool AutoBackupBeforeUpdate = true,
    string RankingPolicy = "StabilityFirst",
    bool IncludeOptionalInUpdateAll = false,
    bool OnlineWua = false,
    bool IncludeCatalog = false,
    int CacheRetentionDays = 30,
    int TemporaryDownloadRetentionDays = 30,
    int MaxBackups = 200,
    bool ScheduledScanEnabled = false);
