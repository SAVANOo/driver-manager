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
