using DriverManager.Core.Catalog;

namespace DriverManager.Tests.Catalog;

public sealed class UpdateCatalogHtmlParserTests
{
    [Fact]
    public void ParseSearchResults_ExtractsRowsAndVersionMetadata()
    {
        const string sampleHtml = """
            <table>
              <tr id="11111111-2222-3333-4444-555555555555_R0" class="results">
                <td><input type="checkbox" /></td>
                <td><a href="#">NVIDIA - Display - 32.0.16.2500</a></td>
                <td>Windows 11</td>
                <td>Drivers (Display)</td>
                <td>12/01/2026</td>
                <td>32.0.16.2500</td>
                <td>450.2 MB</td>
              </tr>
            </table>
            """;

        IReadOnlyList<CatalogSearchRow> rows = UpdateCatalogHtmlParser.ParseSearchResults(sampleHtml);

        CatalogSearchRow row = Assert.Single(rows);
        Assert.Equal("11111111-2222-3333-4444-555555555555", row.UpdateId);
        Assert.Equal("NVIDIA - Display - 32.0.16.2500", row.Title);
        Assert.Equal("32.0.16.2500", row.Version);
        Assert.Equal(new DateOnly(2026, 12, 1), row.LastUpdated);
    }

    [Fact]
    public void ParseDownloadUrl_ExtractsCabLinkFromDialogScript()
    {
        const string dialogHtml = """
            <script>
              downloadInformation[0].files[0].url = 'https://catalog.s.download.windowsupdate.com/d/msdownload/update/driver/2026/12/sample_12345.cab';
            </script>
            """;

        string? url = UpdateCatalogHtmlParser.ParseDownloadUrl(dialogHtml);

        Assert.Equal(
            "https://catalog.s.download.windowsupdate.com/d/msdownload/update/driver/2026/12/sample_12345.cab",
            url);
    }
}
