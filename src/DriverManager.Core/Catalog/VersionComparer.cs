namespace DriverManager.Core.Catalog;

/// <summary>
/// Compares Windows driver version strings (e.g. "32.0.16.2140") and release dates.
/// </summary>
public static class VersionComparer
{
    public static int CompareVersions(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) && string.IsNullOrWhiteSpace(right))
        {
            return 0;
        }

        if (string.IsNullOrWhiteSpace(left))
        {
            return -1;
        }

        if (string.IsNullOrWhiteSpace(right))
        {
            return 1;
        }

        ulong[] leftParts = ParseSegments(left);
        ulong[] rightParts = ParseSegments(right);

        int max = Math.Max(leftParts.Length, rightParts.Length);
        for (int i = 0; i < max; i++)
        {
            ulong l = i < leftParts.Length ? leftParts[i] : 0;
            ulong r = i < rightParts.Length ? rightParts[i] : 0;
            int cmp = l.CompareTo(r);
            if (cmp != 0)
            {
                return cmp;
            }
        }

        return StringComparer.OrdinalIgnoreCase.Compare(left.Trim(), right.Trim());
    }

    public static bool IsNewer(
        string? candidateVersion,
        DateOnly? candidateDate,
        string? installedVersion,
        DateOnly? installedDate)
    {
        if (!string.IsNullOrWhiteSpace(candidateVersion) && !string.IsNullOrWhiteSpace(installedVersion))
        {
            int versionCmp = CompareVersions(candidateVersion, installedVersion);
            if (versionCmp != 0)
            {
                return versionCmp > 0;
            }
        }

        if (candidateDate.HasValue && installedDate.HasValue)
        {
            return candidateDate.Value > installedDate.Value;
        }

        return !string.IsNullOrWhiteSpace(candidateVersion) && string.IsNullOrWhiteSpace(installedVersion);
    }

    private static ulong[] ParseSegments(string version)
    {
        string cleaned = version.Trim().TrimStart('v', 'V');
        string[] rawTokens = cleaned.Split(['.', '-', '_', ' '], StringSplitOptions.RemoveEmptyEntries);
        var result = new List<ulong>(rawTokens.Length);

        foreach (string token in rawTokens)
        {
            if (ulong.TryParse(token, out ulong numeric))
            {
                result.Add(numeric);
            }
            else
            {
                string digitsOnly = new(token.TakeWhile(char.IsDigit).ToArray());
                result.Add(ulong.TryParse(digitsOnly, out ulong partial) ? partial : 0);
            }
        }

        return [.. result];
    }
}
