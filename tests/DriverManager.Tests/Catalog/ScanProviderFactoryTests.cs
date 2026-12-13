using DriverManager.Core.Catalog;
using DriverManager.Core.Persistence;

namespace DriverManager.Tests.Catalog;

public sealed class ScanProviderFactoryTests : IDisposable
{
    private readonly HttpClient _httpClient = new();
    private readonly SqliteStateRepository _repository =
        new(Path.Combine(Path.GetTempPath(), $"dm-scan-{Guid.NewGuid():N}.db"));

    [Fact]
    public void Create_DefaultsToOfflineWuaAndGameRuntimes()
    {
        IReadOnlyList<IDriverCatalogProvider> providers = ScanProviderFactory.Create(
            new ScanSourceOptions(),
            _httpClient,
            _repository);

        Assert.Equal(2, providers.Count);

        var wua = Assert.IsType<WuaCatalogProvider>(providers[0]);
        Assert.False(wua.IsOnline);

        Assert.IsType<WingetGameRuntimeProvider>(providers[1]);
    }

    [Fact]
    public void Create_WithOnlineWua_FlagsProvider()
    {
        IReadOnlyList<IDriverCatalogProvider> providers = ScanProviderFactory.Create(
            new ScanSourceOptions(OnlineWua: true),
            _httpClient,
            _repository);

        var wua = Assert.IsType<WuaCatalogProvider>(providers[0]);
        Assert.True(wua.IsOnline);
    }

    [Fact]
    public void Create_WithCatalog_AddsMicrosoftUpdateCatalogBeforeGames()
    {
        IReadOnlyList<IDriverCatalogProvider> providers = ScanProviderFactory.Create(
            new ScanSourceOptions(IncludeCatalog: true),
            _httpClient,
            _repository);

        Assert.Equal(3, providers.Count);
        Assert.IsType<WuaCatalogProvider>(providers[0]);
        Assert.IsType<MicrosoftUpdateCatalogProvider>(providers[1]);
        Assert.IsType<WingetGameRuntimeProvider>(providers[2]);
    }

    [Fact]
    public void Create_WithoutGames_ReturnsOnlyWua()
    {
        IReadOnlyList<IDriverCatalogProvider> providers = ScanProviderFactory.Create(
            new ScanSourceOptions(IncludeGames: false),
            _httpClient,
            _repository);

        Assert.Single(providers);
        Assert.IsType<WuaCatalogProvider>(providers[0]);
    }

    [Fact]
    public void Create_AllOptionsEnabled_ReturnsWuaCatalogAndGames()
    {
        IReadOnlyList<IDriverCatalogProvider> providers = ScanProviderFactory.Create(
            new ScanSourceOptions(OnlineWua: true, IncludeCatalog: true, IncludeGames: true),
            _httpClient,
            _repository);

        Assert.Equal(3, providers.Count);
        Assert.True(((WuaCatalogProvider)providers[0]).IsOnline);
        Assert.Single(providers.OfType<MicrosoftUpdateCatalogProvider>());
        Assert.Single(providers.OfType<WingetGameRuntimeProvider>());
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        string dbPath = _repository.DatabasePath;
        if (File.Exists(dbPath))
        {
            File.Delete(dbPath);
        }
    }
}
