using System.Globalization;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using Microsoft.Data.Sqlite;

namespace DriverManager.Core.Persistence;

/// <summary>
/// SQLite-backed implementation of <see cref="IStateRepository"/>.
/// </summary>
public sealed class SqliteStateRepository : IStateRepository
{
    private readonly string _connectionString;
    private readonly string _databasePath;
    private bool _initialized;

    /// <summary>
    /// Initializes a new instance of <see cref="SqliteStateRepository"/>.
    /// </summary>
    public SqliteStateRepository()
        : this(GetDefaultDatabasePath())
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="SqliteStateRepository"/>.
    /// </summary>
    public SqliteStateRepository(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new ArgumentException("Database path cannot be empty.", nameof(databasePath));
        }

        _databasePath = databasePath;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = true
        }.ToString();
    }

    /// <summary>
    /// Gets or sets the database path.
    /// </summary>
    public string DatabasePath => _databasePath;

    /// <summary>
    /// Executes the get default database path operation.
    /// </summary>
    public static string GetDefaultDatabasePath()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "DriverManager", "state.db");
    }

    /// <summary>
    /// Descarta conexões em pool e permite reinicializar o schema após a exclusão do arquivo do banco.
    /// </summary>
    public void ResetAfterErase()
    {
        SqliteConnection.ClearAllPools();
        _initialized = false;
    }

    /// <summary>
    /// Executes the initialize operation asynchronously.
    /// </summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
        {
            return;
        }

        string? directory = Path.GetDirectoryName(_databasePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await BackupBeforeUpgradeAsync(cancellationToken);

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await ConfigureConnectionAsync(connection, cancellationToken);
        await SqliteSchema.ApplyAsync(connection, cancellationToken);

        _initialized = true;
    }

    /// <summary>
    /// Versão atual do schema no banco (após garantir que foi inicializado).
    /// </summary>
    public async Task<int> GetSchemaVersionAsync(CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await SqliteSchema.GetVersionAsync(connection, cancellationToken);
    }

    private async Task BackupBeforeUpgradeAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_databasePath))
        {
            return;
        }

        int existingVersion;
        await using (var probe = new SqliteConnection(_connectionString))
        {
            await probe.OpenAsync(cancellationToken);
            existingVersion = await SqliteSchema.GetVersionAsync(probe, cancellationToken);
        }

        if (existingVersion <= 0 || existingVersion >= SqliteSchema.CurrentVersion)
        {
            return;
        }

        string backupPath = $"{_databasePath}.v{existingVersion}.{DateTime.UtcNow:yyyyMMddHHmmss}.bak";
        File.Copy(_databasePath, backupPath, overwrite: false);
    }

    /// <summary>
    /// Executes the add history operation asynchronously.
    /// </summary>
    public async Task<long> AddHistoryAsync(UpdateHistoryEntry entry, CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO update_history
                (device_id, device_name, previous_version, new_version, backup_path, operation_date, status, rollback_available, notes)
            VALUES
                ($deviceId, $deviceName, $prevVer, $newVer, $backupPath, $opDate, $status, $rollbackAvailable, $notes);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$deviceId", entry.DeviceId);
        command.Parameters.AddWithValue("$deviceName", entry.DeviceName);
        command.Parameters.AddWithValue("$prevVer", (object?)entry.PreviousVersion ?? DBNull.Value);
        command.Parameters.AddWithValue("$newVer", (object?)entry.NewVersion ?? DBNull.Value);
        command.Parameters.AddWithValue("$backupPath", (object?)entry.BackupPath ?? DBNull.Value);
        command.Parameters.AddWithValue("$opDate", entry.OperationDate.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$status", entry.Status.ToString());
        command.Parameters.AddWithValue("$rollbackAvailable", entry.RollbackAvailable ? 1 : 0);
        command.Parameters.AddWithValue("$notes", (object?)entry.Notes ?? DBNull.Value);

        object? result = await command.ExecuteScalarAsync(cancellationToken);
        long id = Convert.ToInt64(result, CultureInfo.InvariantCulture);
        OperationAudit.Record(
            "history.add",
            "success",
            new Dictionary<string, object?>
            {
                ["historyId"] = id,
                ["deviceId"] = entry.DeviceId,
                ["status"] = entry.Status.ToString()
            });
        return id;
    }

    /// <summary>
    /// Executes the get history operation asynchronously.
    /// </summary>
    public async Task<IReadOnlyList<UpdateHistoryEntry>> GetHistoryAsync(
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, device_id, device_name, previous_version, new_version, backup_path,
                   operation_date, status, rollback_available, notes
            FROM update_history
            ORDER BY id DESC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", limit <= 0 ? 50 : limit);

        var items = new List<UpdateHistoryEntry>();
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadHistoryEntry(reader));
        }

        return items;
    }

    /// <summary>
    /// Executes the get history by id operation asynchronously.
    /// </summary>
    public async Task<UpdateHistoryEntry?> GetHistoryByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, device_id, device_name, previous_version, new_version, backup_path,
                   operation_date, status, rollback_available, notes
            FROM update_history
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);

        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadHistoryEntry(reader) : null;
    }

    /// <summary>
    /// Executes the update history status operation asynchronously.
    /// </summary>
    public async Task UpdateHistoryStatusAsync(
        long id,
        OperationStatus status,
        bool rollbackAvailable,
        string? notes = null,
        CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE update_history
            SET status = $status,
                rollback_available = $rollbackAvailable,
                notes = COALESCE($notes, notes)
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$status", status.ToString());
        command.Parameters.AddWithValue("$rollbackAvailable", rollbackAvailable ? 1 : 0);
        command.Parameters.AddWithValue("$notes", (object?)notes ?? DBNull.Value);

        await command.ExecuteNonQueryAsync(cancellationToken);
        OperationAudit.Record(
            "history.update",
            "success",
            new Dictionary<string, object?>
            {
                ["historyId"] = id,
                ["status"] = status.ToString(),
                ["rollbackAvailable"] = rollbackAvailable
            });
    }

    /// <summary>
    /// Executes the add ignore operation asynchronously.
    /// </summary>
    public async Task AddIgnoreAsync(
        string targetKey,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            throw new ArgumentException("Target key cannot be empty.", nameof(targetKey));
        }

        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO ignored_updates (target_key, reason, created_at)
            VALUES ($key, $reason, $createdAt)
            ON CONFLICT(target_key) DO UPDATE SET
                reason = excluded.reason,
                created_at = excluded.created_at;
            """;
        command.Parameters.AddWithValue("$key", targetKey.Trim());
        command.Parameters.AddWithValue("$reason", (object?)reason ?? DBNull.Value);
        command.Parameters.AddWithValue("$createdAt", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));

        await command.ExecuteNonQueryAsync(cancellationToken);
        OperationAudit.Record(
            "ignore.add",
            "success",
            new Dictionary<string, object?> { ["targetKey"] = targetKey.Trim() });
    }

    /// <summary>
    /// Executes the remove ignore operation asynchronously.
    /// </summary>
    public async Task<bool> RemoveIgnoreAsync(string targetKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            return false;
        }

        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM ignored_updates WHERE target_key = $key;";
        command.Parameters.AddWithValue("$key", targetKey.Trim());

        int affected = await command.ExecuteNonQueryAsync(cancellationToken);
        bool removed = affected > 0;
        OperationAudit.Record(
            "ignore.remove",
            removed ? "success" : "not-found",
            new Dictionary<string, object?> { ["targetKey"] = targetKey.Trim() });
        return removed;
    }

    /// <summary>
    /// Executes the get ignored operation asynchronously.
    /// </summary>
    public async Task<IReadOnlyList<IgnoredUpdate>> GetIgnoredAsync(CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, target_key, reason, created_at
            FROM ignored_updates
            ORDER BY created_at DESC, id DESC;
            """;

        var items = new List<IgnoredUpdate>();
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new IgnoredUpdate(
                Id: reader.GetInt64(0),
                TargetKey: reader.GetString(1),
                Reason: reader.IsDBNull(2) ? null : reader.GetString(2),
                CreatedAt: DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture)));
        }

        return items;
    }

    /// <summary>
    /// Executes the is ignored operation asynchronously.
    /// </summary>
    public async Task<bool> IsIgnoredAsync(IEnumerable<string> keys, CancellationToken cancellationToken = default)
    {
        List<string> candidateKeys = keys
            .Where(static k => !string.IsNullOrWhiteSpace(k))
            .Select(static k => k.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (candidateKeys.Count == 0)
        {
            return false;
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();

        var parameterNames = new List<string>(candidateKeys.Count);
        for (int i = 0; i < candidateKeys.Count; i++)
        {
            string parameterName = $"$key{i}";
            parameterNames.Add(parameterName);
            command.Parameters.AddWithValue(parameterName, candidateKeys[i]);
        }

        command.CommandText = $"""
            SELECT EXISTS(
                SELECT 1 FROM ignored_updates
                WHERE target_key IN ({string.Join(", ", parameterNames)})
            );
            """;

        object? result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(result, global::System.Globalization.CultureInfo.InvariantCulture) != 0;
    }

    /// <summary>
    /// Executes the add backup operation asynchronously.
    /// </summary>
    public async Task<long> AddBackupAsync(BackupRecord record, CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO backup_records
                (device_id, device_name, inf_name, driver_version, backup_directory, created_at)
            VALUES
                ($deviceId, $deviceName, $infName, $driverVersion, $backupDirectory, $createdAt);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$deviceId", record.DeviceId);
        command.Parameters.AddWithValue("$deviceName", record.DeviceName);
        command.Parameters.AddWithValue("$infName", record.InfName);
        command.Parameters.AddWithValue("$driverVersion", (object?)record.DriverVersion ?? DBNull.Value);
        command.Parameters.AddWithValue("$backupDirectory", record.BackupDirectory);
        command.Parameters.AddWithValue("$createdAt", record.CreatedAt.ToString("O", CultureInfo.InvariantCulture));

        object? result = await command.ExecuteScalarAsync(cancellationToken);
        long id = Convert.ToInt64(result, CultureInfo.InvariantCulture);
        OperationAudit.Record(
            "backup.record",
            "success",
            new Dictionary<string, object?>
            {
                ["backupId"] = id,
                ["deviceId"] = record.DeviceId,
                ["infName"] = record.InfName
            });
        return id;
    }

    /// <summary>
    /// Executes the get backups operation asynchronously.
    /// </summary>
    public async Task<IReadOnlyList<BackupRecord>> GetBackupsAsync(
        string? deviceId = null,
        int limit = 200,
        CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            command.CommandText = """
                SELECT id, device_id, device_name, inf_name, driver_version, backup_directory, created_at
                FROM backup_records
                ORDER BY id DESC
                LIMIT $limit;
                """;
        }
        else
        {
            command.CommandText = """
                SELECT id, device_id, device_name, inf_name, driver_version, backup_directory, created_at
                FROM backup_records
                WHERE device_id = $deviceId COLLATE NOCASE
                ORDER BY id DESC
                LIMIT $limit;
                """;
            command.Parameters.AddWithValue("$deviceId", deviceId);
        }

        command.Parameters.AddWithValue("$limit", limit <= 0 ? 200 : limit);

        var records = new List<BackupRecord>();
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            records.Add(ReadBackupRecord(reader));
        }

        return records;
    }

    /// <summary>
    /// Executes the get latest backup for device operation asynchronously.
    /// </summary>
    public async Task<BackupRecord?> GetLatestBackupForDeviceAsync(
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<BackupRecord> records = await GetBackupsAsync(deviceId, 1, cancellationToken);
        return records.Count > 0 ? records[0] : null;
    }

    /// <summary>
    /// Executes the delete backup operation asynchronously.
    /// </summary>
    public async Task<bool> DeleteBackupAsync(long id, CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM backup_records WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        int affected = await command.ExecuteNonQueryAsync(cancellationToken);
        bool removed = affected > 0;
        OperationAudit.Record(
            "backup.remove",
            removed ? "success" : "not-found",
            new Dictionary<string, object?> { ["backupId"] = id });
        return removed;
    }

    /// <summary>
    /// Importa registros de histórico, ignorados e backups preservando ids e datas em transação.
    /// </summary>
    public async Task ImportStateAsync(
        IReadOnlyList<UpdateHistoryEntry> history,
        IReadOnlyList<IgnoredUpdate> ignored,
        IReadOnlyList<BackupRecord> backups,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(ignored);
        ArgumentNullException.ThrowIfNull(backups);

        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        foreach (UpdateHistoryEntry entry in history)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = (SqliteTransaction)transaction;
            command.CommandText = """
                INSERT OR REPLACE INTO update_history
                    (id, device_id, device_name, previous_version, new_version, backup_path, operation_date, status, rollback_available, notes)
                VALUES
                    ($id, $deviceId, $deviceName, $prevVer, $newVer, $backupPath, $opDate, $status, $rollbackAvailable, $notes);
                """;
            command.Parameters.AddWithValue("$id", entry.Id);
            command.Parameters.AddWithValue("$deviceId", entry.DeviceId);
            command.Parameters.AddWithValue("$deviceName", entry.DeviceName);
            command.Parameters.AddWithValue("$prevVer", (object?)entry.PreviousVersion ?? DBNull.Value);
            command.Parameters.AddWithValue("$newVer", (object?)entry.NewVersion ?? DBNull.Value);
            command.Parameters.AddWithValue("$backupPath", (object?)entry.BackupPath ?? DBNull.Value);
            command.Parameters.AddWithValue("$opDate", entry.OperationDate.ToString("O", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$status", entry.Status.ToString());
            command.Parameters.AddWithValue("$rollbackAvailable", entry.RollbackAvailable ? 1 : 0);
            command.Parameters.AddWithValue("$notes", (object?)entry.Notes ?? DBNull.Value);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (IgnoredUpdate entry in ignored)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = (SqliteTransaction)transaction;
            command.CommandText = """
                INSERT OR REPLACE INTO ignored_updates
                    (id, target_key, reason, created_at)
                VALUES
                    ($id, $key, $reason, $createdAt);
                """;
            command.Parameters.AddWithValue("$id", entry.Id);
            command.Parameters.AddWithValue("$key", entry.TargetKey);
            command.Parameters.AddWithValue("$reason", (object?)entry.Reason ?? DBNull.Value);
            command.Parameters.AddWithValue("$createdAt", entry.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (BackupRecord record in backups)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = (SqliteTransaction)transaction;
            command.CommandText = """
                INSERT OR REPLACE INTO backup_records
                    (id, device_id, device_name, inf_name, driver_version, backup_directory, created_at)
                VALUES
                    ($id, $deviceId, $deviceName, $infName, $driverVersion, $backupDirectory, $createdAt);
                """;
            command.Parameters.AddWithValue("$id", record.Id);
            command.Parameters.AddWithValue("$deviceId", record.DeviceId);
            command.Parameters.AddWithValue("$deviceName", record.DeviceName);
            command.Parameters.AddWithValue("$infName", record.InfName);
            command.Parameters.AddWithValue("$driverVersion", (object?)record.DriverVersion ?? DBNull.Value);
            command.Parameters.AddWithValue("$backupDirectory", record.BackupDirectory);
            command.Parameters.AddWithValue("$createdAt", record.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        OperationAudit.Record(
            "state.import",
            "success",
            new Dictionary<string, object?>
            {
                ["historyCount"] = history.Count,
                ["ignoredCount"] = ignored.Count,
                ["backupCount"] = backups.Count
            });
    }

    /// <summary>
    /// Executes the set cache operation asynchronously.
    /// </summary>
    public async Task SetCacheAsync(CatalogCacheEntry entry, CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO catalog_cache (cache_key, provider_source, payload_json, cached_at, expires_at)
            VALUES ($key, $source, $payload, $cachedAt, $expiresAt)
            ON CONFLICT(cache_key) DO UPDATE SET
                provider_source = excluded.provider_source,
                payload_json = excluded.payload_json,
                cached_at = excluded.cached_at,
                expires_at = excluded.expires_at;
            """;
        command.Parameters.AddWithValue("$key", entry.CacheKey);
        command.Parameters.AddWithValue("$source", entry.ProviderSource);
        command.Parameters.AddWithValue("$payload", entry.PayloadJson);
        command.Parameters.AddWithValue("$cachedAt", entry.CachedAt.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$expiresAt", entry.ExpiresAt.ToString("O", CultureInfo.InvariantCulture));

        await command.ExecuteNonQueryAsync(cancellationToken);
        OperationAudit.Record(
            "cache.set",
            "success",
            new Dictionary<string, object?>
            {
                ["cacheKey"] = entry.CacheKey,
                ["source"] = entry.ProviderSource
            });
    }

    /// <summary>
    /// Executes the get valid cache operation asynchronously.
    /// </summary>
    public async Task<CatalogCacheEntry?> GetValidCacheAsync(
        string cacheKey,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT cache_key, provider_source, payload_json, cached_at, expires_at
            FROM catalog_cache
            WHERE cache_key = $key;
            """;
        command.Parameters.AddWithValue("$key", cacheKey);

        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        DateTimeOffset expiresAt = DateTimeOffset.Parse(reader.GetString(4), CultureInfo.InvariantCulture);
        if (expiresAt <= now)
        {
            return null;
        }

        return new CatalogCacheEntry(
            CacheKey: reader.GetString(0),
            ProviderSource: reader.GetString(1),
            PayloadJson: reader.GetString(2),
            CachedAt: DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture),
            ExpiresAt: expiresAt);
    }

    /// <summary>
    /// Executes the prune cache operation asynchronously.
    /// </summary>
    public async Task<IReadOnlyList<string>> PruneCacheAsync(
        DateTimeOffset now,
        TimeSpan maxAge,
        CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        var expiredKeys = new List<string>();
        DateTimeOffset threshold = now - maxAge;

        await using (var select = connection.CreateCommand())
        {
            select.CommandText = "SELECT cache_key, cached_at, expires_at FROM catalog_cache;";
            await using SqliteDataReader reader = await select.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                DateTimeOffset cachedAt = DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture);
                DateTimeOffset expiresAt = DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture);
                if (expiresAt <= now || cachedAt < threshold)
                {
                    expiredKeys.Add(reader.GetString(0));
                }
            }
        }

        if (expiredKeys.Count == 0)
        {
            return Array.Empty<string>();
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        foreach (string key in expiredKeys)
        {
            await using SqliteCommand delete = connection.CreateCommand();
            delete.Transaction = (SqliteTransaction)transaction;
            delete.CommandText = "DELETE FROM catalog_cache WHERE cache_key = $key;";
            delete.Parameters.AddWithValue("$key", key);
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        OperationAudit.Record(
            "cache.prune",
            "success",
            new Dictionary<string, object?>
            {
                ["removedCount"] = expiredKeys.Count,
                ["removedCacheKeys"] = expiredKeys
            });
        return expiredKeys;
    }

    /// <summary>
    /// Executes the clear cache operation asynchronously.
    /// </summary>
    public async Task ClearCacheAsync(CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM catalog_cache;";
        int affected = await command.ExecuteNonQueryAsync(cancellationToken);
        OperationAudit.Record(
            "cache.clear",
            "success",
            new Dictionary<string, object?> { ["removedCount"] = affected });
    }

    private static async Task ConfigureConnectionAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode = WAL;
            PRAGMA busy_timeout = 5000;
            PRAGMA synchronous = NORMAL;
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private static UpdateHistoryEntry ReadHistoryEntry(SqliteDataReader reader)
    {
        string rawStatus = reader.GetString(7);
        OperationStatus status = Enum.TryParse<OperationStatus>(rawStatus, ignoreCase: true, out var parsed)
            ? parsed
            : OperationStatus.Failed;

        return new UpdateHistoryEntry(
            Id: reader.GetInt64(0),
            DeviceId: reader.GetString(1),
            DeviceName: reader.GetString(2),
            PreviousVersion: reader.IsDBNull(3) ? null : reader.GetString(3),
            NewVersion: reader.IsDBNull(4) ? null : reader.GetString(4),
            BackupPath: reader.IsDBNull(5) ? null : reader.GetString(5),
            OperationDate: DateTimeOffset.Parse(reader.GetString(6), CultureInfo.InvariantCulture),
            Status: status,
            RollbackAvailable: reader.GetInt64(8) != 0,
            Notes: reader.IsDBNull(9) ? null : reader.GetString(9));
    }

    private static BackupRecord ReadBackupRecord(SqliteDataReader reader)
    {
        return new BackupRecord(
            Id: reader.GetInt64(0),
            DeviceId: reader.GetString(1),
            DeviceName: reader.GetString(2),
            InfName: reader.GetString(3),
            DriverVersion: reader.IsDBNull(4) ? null : reader.GetString(4),
            BackupDirectory: reader.GetString(5),
            CreatedAt: DateTimeOffset.Parse(reader.GetString(6), CultureInfo.InvariantCulture));
    }
}
