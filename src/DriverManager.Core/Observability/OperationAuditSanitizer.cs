namespace DriverManager.Core.Observability;

/// <summary>
/// Remove metadados sensíveis dos campos extras da trilha de auditoria.
/// </summary>
public static class OperationAuditSanitizer
{
    private static readonly string[] SensitiveKeyFragments =
    [
        "secret",
        "token",
        "password",
        "passwd",
        "pwd",
        "credential",
        "apikey",
        "api_key",
        "authorization",
        "privatekey",
        "private_key"
    ];

    private static readonly string[] PathKeyFragments =
    [
        "path",
        "directory",
        "dir",
        "folder",
        "file",
        "location"
    ];

    /// <summary>
    /// Executes the sanitize operation.
    /// </summary>
    public static IReadOnlyDictionary<string, object?>? Sanitize(IReadOnlyDictionary<string, object?>? data)
    {
        if (data is null)
        {
            return null;
        }

        var sanitized = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, object?> pair in data)
        {
            if (IsSensitiveKey(pair.Key))
            {
                sanitized[pair.Key] = "[REDACTED]";
                continue;
            }

            sanitized[pair.Key] = SanitizeValue(pair.Key, pair.Value);
        }

        return sanitized;
    }

    private static object? SanitizeValue(string key, object? value)
    {
        if (value is null)
        {
            return null;
        }

        if (value is IReadOnlyDictionary<string, object?> nested)
        {
            return Sanitize(nested);
        }

        if (value is string text)
        {
            return IsPathKey(key) ? "[REDACTED]" : ScrubAbsolutePath(text);
        }

        return value;
    }

    private static bool IsSensitiveKey(string key) =>
        ContainsAny(key, SensitiveKeyFragments);

    private static bool IsPathKey(string key) =>
        ContainsAny(key, PathKeyFragments);

    private static bool ContainsAny(string key, string[] fragments)
    {
        string normalized = key.Replace("_", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
        foreach (string fragment in fragments)
        {
            if (normalized.Contains(fragment.Replace("_", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string ScrubAbsolutePath(string value)
    {
        bool looksAbsolute =
            value.Length >= 3 &&
            char.IsLetter(value[0]) &&
            value[1] == ':' &&
            (value[2] == '\\' || value[2] == '/');

        if (!looksAbsolute && !value.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return value;
        }

        string leaf = LeafName(value);
        return string.IsNullOrWhiteSpace(leaf) ? "[REDACTED]" : leaf;
    }

    private static string LeafName(string value)
    {
        string trimmed = value.Trim().TrimEnd('\\', '/');
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return string.Empty;
        }

        int separator = trimmed.LastIndexOfAny(['\\', '/']);
        return separator >= 0 ? trimmed[(separator + 1)..] : trimmed;
    }
}
