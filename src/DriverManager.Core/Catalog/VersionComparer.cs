namespace DriverManager.Core.Catalog;

/// <summary>
/// Compares Windows driver version strings (e.g. "32.0.16.2140") and release dates.
/// </summary>
public static class VersionComparer
{
    /// <summary>
    /// Executes the compare versions operation.
    /// </summary>
    public static int CompareVersions(string? left, string? right)
    {
        bool leftEmpty = string.IsNullOrWhiteSpace(left);
        bool rightEmpty = string.IsNullOrWhiteSpace(right);

        if (leftEmpty || rightEmpty)
        {
            return leftEmpty == rightEmpty ? 0 : (leftEmpty ? -1 : 1);
        }

        ulong[] leftParts = ParseSegments(left!);
        ulong[] rightParts = ParseSegments(right!);

        int max = Math.Max(leftParts.Length, rightParts.Length);
        for (int i = 0; i < max; i++)
        {
            int cmp = SegmentAt(leftParts, i).CompareTo(SegmentAt(rightParts, i));
            if (cmp != 0)
            {
                return cmp;
            }
        }

        return StringComparer.OrdinalIgnoreCase.Compare(left!.Trim(), right!.Trim());
    }

    /// <summary>
    /// Executes the is newer operation.
    /// </summary>
    public static bool IsNewer(
        string? candidateVersion,
        DateOnly? candidateDate,
        string? installedVersion,
        DateOnly? installedDate)
    {
        bool hasCandidateVersion = !string.IsNullOrWhiteSpace(candidateVersion);
        bool hasInstalledVersion = !string.IsNullOrWhiteSpace(installedVersion);

        if (hasCandidateVersion && hasInstalledVersion)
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

        return hasCandidateVersion && !hasInstalledVersion;
    }

    private static ulong SegmentAt(ulong[] parts, int index)
    {
        return index < parts.Length ? parts[index] : 0;
    }

    private static ulong[] ParseSegments(string version)
    {
        string cleaned = version.Trim().TrimStart('v', 'V');
        string[] rawTokens = cleaned.Split(['.', '-', '_', ' '], StringSplitOptions.RemoveEmptyEntries);

        return [.. rawTokens.Select(ParseToken)];
    }

    private static ulong ParseToken(string token)
    {
        if (ulong.TryParse(token, out ulong numeric))
        {
            return numeric;
        }

        string digitsOnly = new(token.TakeWhile(char.IsDigit).ToArray());
        return ulong.TryParse(digitsOnly, out ulong partial) ? partial : 0;
    }
}
