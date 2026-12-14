using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;
using Microsoft.Data.Sqlite;

namespace DriverManager.Core.Privacy;

/// <summary>
/// Implementação local de privacidade: exporta histórico, ignorados e metadados de backup
/// em JSON e remove banco, logs e, sob confirmação explícita, pastas de backup gerenciadas.
/// </summary>
public sealed class PrivacyService : IPrivacyService
{
    private const int ExportSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IStateRepository _repository;
    private readonly string _dataRoot;
    private readonly string _databasePath;
    private readonly string _logsDirectory;
    private readonly string _backupsRoot;

    /// <summary>
    /// Initializes a new instance of <see cref="PrivacyService"/>.
    /// </summary>
    public PrivacyService(IStateRepository repository, string? dataRoot = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _dataRoot = string.IsNullOrWhiteSpace(dataRoot) ? GetDefaultDataRoot() : dataRoot;
        _databasePath = Path.Combine(_dataRoot, "state.db");
        _logsDirectory = Path.Combine(_dataRoot, "logs");
        _backupsRoot = Path.Combine(_dataRoot, "backups");
    }

    /// <summary>
    /// Executes the get default data root operation.
    /// </summary>
    public static string GetDefaultDataRoot()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "DriverManager");
    }

    /// <summary>
    /// Executes the get default export path operation.
    /// </summary>
    public static string GetDefaultExportPath(string? dataRoot = null, DateTimeOffset? now = null)
    {
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string baseDirectory = string.IsNullOrWhiteSpace(documents)
            ? (string.IsNullOrWhiteSpace(dataRoot) ? GetDefaultDataRoot() : dataRoot)
            : documents;
        string directory = Path.Combine(baseDirectory, "DriverManager");
        string timestamp = (now ?? DateTimeOffset.Now).ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return Path.Combine(directory, $"privacy-export-{timestamp}.json");
    }

    /// <summary>
    /// Executes the export operation asynchronously.
    /// </summary>
    public async Task<string> ExportAsync(string? outputPath = null, CancellationToken cancellationToken = default)
    {
        string targetPath = string.IsNullOrWhiteSpace(outputPath)
            ? GetDefaultExportPath(_dataRoot)
            : outputPath;

        IReadOnlyList<UpdateHistoryEntry> history = await _repository.GetHistoryAsync(int.MaxValue, cancellationToken);
        IReadOnlyList<IgnoredUpdate> ignored = await _repository.GetIgnoredAsync(cancellationToken);
        IReadOnlyList<BackupRecord> backups = await _repository.GetBackupsAsync(null, int.MaxValue, cancellationToken);

        var export = new PrivacyExport(
            SchemaVersion: ExportSchemaVersion,
            ExportedAt: DateTimeOffset.UtcNow,
            History: history,
            IgnoredUpdates: ignored,
            Backups: backups);

        string? directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(export, JsonOptions);
        await File.WriteAllTextAsync(targetPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken);
        return targetPath;
    }

    /// <summary>
    /// Executes the erase operation asynchronously.
    /// </summary>
    public async Task<PrivacyEraseResult> EraseAsync(bool includeBackups, CancellationToken cancellationToken = default)
    {
        var errors = new List<string>();
        var sqliteRepository = _repository as SqliteStateRepository;
        sqliteRepository?.ResetAfterErase();

        int databaseFilesRemoved = DeleteDatabaseFiles(errors);
        int logFilesRemoved = DeleteLogFiles(errors);
        int backupDirectoriesRemoved = includeBackups ? DeleteManagedBackupDirectories(errors) : 0;

        if (sqliteRepository is not null)
        {
            try
            {
                await sqliteRepository.InitializeAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException)
            {
                errors.Add($"{_databasePath}: {ex.Message}");
            }
        }

        return new PrivacyEraseResult(
            Succeeded: errors.Count == 0,
            DatabaseFilesRemoved: databaseFilesRemoved,
            LogFilesRemoved: logFilesRemoved,
            BackupDirectoriesRemoved: backupDirectoriesRemoved,
            Errors: errors);
    }

    private int DeleteDatabaseFiles(List<string> errors)
    {
        var candidates = new List<string>
        {
            _databasePath,
            $"{_databasePath}-wal",
            $"{_databasePath}-shm",
            $"{_databasePath}-journal"
        };

        if (Directory.Exists(_dataRoot))
        {
            string pattern = $"{Path.GetFileName(_databasePath)}.*.bak";
            candidates.AddRange(Directory.EnumerateFiles(_dataRoot, pattern));
        }

        return candidates.Distinct(StringComparer.OrdinalIgnoreCase).Count(path => TryDeleteFile(path, errors));
    }

    private int DeleteLogFiles(List<string> errors)
    {
        if (!Directory.Exists(_logsDirectory))
        {
            return 0;
        }

        int removed = 0;
        foreach (string file in Directory.EnumerateFiles(_logsDirectory))
        {
            if (TryDeleteFile(file, errors))
            {
                removed++;
            }
        }

        return removed;
    }

    private int DeleteManagedBackupDirectories(List<string> errors)
    {
        if (!Directory.Exists(_backupsRoot))
        {
            return 0;
        }

        int removed = 0;
        foreach (string directory in Directory.EnumerateDirectories(_backupsRoot))
        {
            try
            {
                Directory.Delete(directory, recursive: true);
                removed++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add($"{directory}: {ex.Message}");
            }
        }

        return removed;
    }

    private static bool TryDeleteFile(string path, List<string> errors)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add($"{path}: {ex.Message}");
            return false;
        }
    }
}
