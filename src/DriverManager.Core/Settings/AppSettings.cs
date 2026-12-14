namespace DriverManager.Core.Settings;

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
    int MaxBackups = 200);
