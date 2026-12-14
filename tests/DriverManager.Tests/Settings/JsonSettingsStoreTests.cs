using DriverManager.Core.Settings;

namespace DriverManager.Tests.Settings;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _settingsPath;

    public JsonSettingsStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"dm-cfg-{Guid.NewGuid():N}");
        _settingsPath = Path.Combine(_tempDir, "settings.json");
    }

    [Fact]
    public async Task LoadAndSave_ReturnsDefaultsWhenMissing_AndPersistsChanges()
    {
        var store = new JsonSettingsStore(_settingsPath);

        AppSettings initial = await store.LoadAsync();
        Assert.Equal("dark", initial.Theme);
        Assert.True(initial.AutoScanOnStartup);
        Assert.False(initial.StartWithWindows);
        Assert.Equal(30, initial.CacheRetentionDays);
        Assert.Equal(30, initial.TemporaryDownloadRetentionDays);
        Assert.Equal(200, initial.MaxBackups);

        AppSettings updated = initial with
        {
            Theme = "light",
            StartWithWindows = true,
            IncludeOptionalInUpdateAll = true,
            CacheRetentionDays = 7,
            TemporaryDownloadRetentionDays = 14,
            MaxBackups = 25
        };
        await store.SaveAsync(updated);

        AppSettings reloaded = await store.LoadAsync();
        Assert.Equal("light", reloaded.Theme);
        Assert.True(reloaded.StartWithWindows);
        Assert.True(reloaded.IncludeOptionalInUpdateAll);
        Assert.Equal(7, reloaded.CacheRetentionDays);
        Assert.Equal(14, reloaded.TemporaryDownloadRetentionDays);
        Assert.Equal(25, reloaded.MaxBackups);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
