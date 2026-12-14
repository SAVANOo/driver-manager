using DriverManager.Core.Catalog;

namespace DriverManager.Tests.Catalog;

public sealed class UpdateCatalogFixtureTests
{
    private static readonly string FixtureRoot = Path.Combine(
        AppContext.BaseDirectory,
        "Fixtures",
        "catalog");

    public static TheoryData<string, string, string, string, DateOnly> SearchFixtureCases => new()
    {
        {
            "search-nvidia-display.html",
            "e327bcdb-6b90-45f5-9c97-76143c58bb66",
            "NVIDIA Display Driver Update (32.0.16.1687)",
            "32.0.16.1687",
            new DateOnly(2026, 9, 1)
        },
        {
            "search-intel-graphics.html",
            "b19d4755-65e1-49f2-89d0-ee9f5466b6c9",
            "Intel Corporation Display Driver Update (32.0.101.7088)",
            "32.0.101.7088",
            new DateOnly(2026, 6, 16)
        },
        {
            "search-realtek-network.html",
            "55e4c288-1590-4fed-b4c1-248ebd64da45",
            "Realtek Driver Update (10.79.50.1003)",
            "10.79.50.1003",
            new DateOnly(2025, 10, 2)
        },
        {
            "search-amd-display.html",
            "993ee784-b08a-49a8-a0f9-fc0ee1535d51",
            "Advanced Micro Devices, Inc. Display Driver Update (32.0.21044.64)",
            "32.0.21044.64",
            new DateOnly(2026, 11, 9)
        },
        {
            "search-intel-system.html",
            "97f02f8b-8903-4b12-99fe-0b6e2ddae63a",
            "Intel(R) Corporation System Driver Update (10.29.0.12635)",
            "10.29.0.12635",
            new DateOnly(2026, 2, 17)
        },
    };

    [Fact]
    public void FixtureDirectory_ContainsAtLeastFiveSnapshots()
    {
        string[] snapshots = Directory.GetFiles(FixtureRoot, "*.html");

        Assert.True(snapshots.Length >= 5, $"Esperado 5+ snapshots em {FixtureRoot}, encontrado {snapshots.Length}.");
    }

    [Theory]
    [MemberData(nameof(SearchFixtureCases))]
    public void ParseSearchResults_RealCatalogFixture_ExtractsExpectedFirstRow(
        string fileName,
        string expectedUpdateId,
        string expectedTitle,
        string expectedVersion,
        DateOnly expectedLastUpdated)
    {
        string html = ReadFixture(fileName);

        IReadOnlyList<CatalogSearchRow> rows = UpdateCatalogHtmlParser.ParseSearchResults(html);

        Assert.NotEmpty(rows);
        CatalogSearchRow row = rows[0];
        Assert.Equal(expectedUpdateId, row.UpdateId);
        Assert.Equal(expectedTitle, row.Title);
        Assert.Equal(expectedVersion, row.Version);
        Assert.Equal(expectedLastUpdated, row.LastUpdated);
        Assert.False(string.IsNullOrWhiteSpace(row.Products));
        Assert.False(string.IsNullOrWhiteSpace(row.Classification));
    }

    [Fact]
    public void ParseSearchResults_AllSearchFixtures_ParseEveryResultRow()
    {
        string[] searchFixtures = Directory.GetFiles(FixtureRoot, "search-*.html");

        Assert.True(searchFixtures.Length >= 5);
        foreach (string fixturePath in searchFixtures)
        {
            string html = File.ReadAllText(fixturePath);
            IReadOnlyList<CatalogSearchRow> rows = UpdateCatalogHtmlParser.ParseSearchResults(html);

            Assert.NotEmpty(rows);
            Assert.All(rows, row =>
            {
                Assert.True(Guid.TryParse(row.UpdateId, out _), $"UpdateId inválido em {fixturePath}: {row.UpdateId}");
                Assert.False(string.IsNullOrWhiteSpace(row.Title));
            });
        }
    }

    [Fact]
    public void ParseDownloadUrl_RealDownloadDialogFixture_ExtractsCabUrl()
    {
        string html = ReadFixture("download-dialog-nvidia.html");

        string? url = UpdateCatalogHtmlParser.ParseDownloadUrl(html);

        Assert.Equal(
            "https://catalog.s.download.windowsupdate.com/d/msdownload/update/driver/drvs/2026/11/31a6378c-cfc5-451a-9510-cb986b6b776f_9ec11d609b2f5b2c8a9b417cb58b6f922a980f7b.cab",
            url);
    }

    private static string ReadFixture(string fileName) =>
        File.ReadAllText(Path.Combine(FixtureRoot, fileName));
}
