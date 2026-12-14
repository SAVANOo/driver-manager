using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Represents the catalog search row record.
/// </summary>
/// <param name="UpdateId">The update id value.</param>
/// <param name="Title">The title value.</param>
/// <param name="Products">The products value.</param>
/// <param name="Classification">The classification value.</param>
/// <param name="LastUpdated">The last updated value.</param>
/// <param name="Version">The version value.</param>
/// <summary>
/// Represents the catalog search row record.
/// </summary>
public sealed record CatalogSearchRow(
    string UpdateId,
    string Title,
    string? Products,
    string? Classification,
    DateOnly? LastUpdated,
    string? Version);

/// <summary>
/// Parses HTML responses from Microsoft Update Catalog Search and DownloadDialog pages.
/// </summary>
public static partial class UpdateCatalogHtmlParser
{
    /// <summary>
    /// Executes the parse search results operation.
    /// </summary>
    public static IReadOnlyList<CatalogSearchRow> ParseSearchResults(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return Array.Empty<CatalogSearchRow>();
        }

        var rows = new List<CatalogSearchRow>();
        foreach (Match rowMatch in RowRegex().Matches(html))
        {
            string updateId = rowMatch.Groups["id"].Value.Trim();
            string rowHtml = rowMatch.Value;

            List<string> cells = CellRegex()
                .Matches(rowHtml)
                .Select(static m => CleanHtml(m.Groups["cell"].Value))
                .ToList();

            // Typical Microsoft Update Catalog columns:
            // [0]=Checkbox/empty, [1]=Title, [2]=Products, [3]=Classification, [4]=Last Updated, [5]=Version, [6]=Size
            if (cells.Count < 6)
            {
                continue;
            }

            string title = cells[1];
            if (string.IsNullOrWhiteSpace(title))
            {
                continue;
            }

            string? products = NullIfEmpty(cells[2]);
            string? classification = NullIfEmpty(cells[3]);
            DateOnly? lastUpdated = TryParseCatalogDate(cells[4]);
            string? version = NullIfEmpty(cells[5]);

            rows.Add(new CatalogSearchRow(
                UpdateId: updateId,
                Title: title,
                Products: products,
                Classification: classification,
                LastUpdated: lastUpdated,
                Version: version));
        }

        return rows;
    }

    /// <summary>
    /// Executes the parse download url operation.
    /// </summary>
    public static string? ParseDownloadUrl(string dialogHtml)
    {
        if (string.IsNullOrWhiteSpace(dialogHtml))
        {
            return null;
        }

        Match match = CabUrlRegex().Match(dialogHtml);
        return match.Success ? match.Value : null;
    }

    private static DateOnly? TryParseCatalogDate(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        string[] formats = ["M/d/yyyy", "MM/dd/yyyy", "yyyy-MM-dd", "dd/MM/yyyy"];
        if (DateOnly.TryParseExact(raw.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly d))
        {
            return d;
        }

        return DateOnly.TryParse(raw.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : null;
    }

    private static string CleanHtml(string html)
    {
        string noTags = TagRegex().Replace(html, " ");
        string decoded = WebUtility.HtmlDecode(noTags);
        return WhitespaceRegex().Replace(decoded, " ").Trim();
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("n/a", StringComparison.OrdinalIgnoreCase)
            ? null
            : value;

    [GeneratedRegex(@"<tr[^>]*id=""(?<id>[0-9a-fA-F\-]{36})_R\d+""[^>]*>.*?</tr>", RegexOptions.Singleline)]
    private static partial Regex RowRegex();

    [GeneratedRegex(@"<td[^>]*>(?<cell>.*?)</td>", RegexOptions.Singleline)]
    private static partial Regex CellRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"https?://[^\s'""<>]+\.(?:cab|exe|msi|zip)", RegexOptions.IgnoreCase)]
    private static partial Regex CabUrlRegex();
}
