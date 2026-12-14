using System.Globalization;

namespace DriverManager.Core.Hardware;

/// <summary>
/// Parses WMI DMTF datetime strings (e.g. "20060621000000.000000-000") into <see cref="DateOnly"/>.
/// </summary>
public static class WmiDateParser
{
    /// <summary>
    /// Executes the parse date only operation.
    /// </summary>
    public static DateOnly? ParseDateOnly(string? dmtfDate)
    {
        if (string.IsNullOrWhiteSpace(dmtfDate))
        {
            return null;
        }

        string trimmed = dmtfDate.Trim();
        if (trimmed.Length >= 8 &&
            DateOnly.TryParseExact(
                trimmed[..8],
                "yyyyMMdd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly parsed))
        {
            return parsed;
        }

        return null;
    }
}
