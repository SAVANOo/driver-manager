namespace DriverManager.Core.Installation;

/// <summary>
/// Extracts driver archives (.zip, .cab) and locates .inf files for Driver Store installation.
/// </summary>
public interface IPackageExtractor
{
    /// <summary>
    /// Executes the extract and find inf files operation asynchronously.
    /// </summary>
    Task<IReadOnlyList<string>> ExtractAndFindInfFilesAsync(
        string packagePath,
        string extractDirectory,
        CancellationToken cancellationToken = default);
}
