using System.Globalization;
using Microsoft.Data.Sqlite;
using DriverManager.Core.Results;

namespace DriverManager.Core.Persistence;

/// <summary>
/// Migrações incrementais e idempotentes do schema SQLite, versionadas com
/// <c>PRAGMA user_version</c>. Nunca remove dados: apenas adiciona tabelas/índices.
/// </summary>
public static class SqliteSchema
{
    /// <summary>
    /// Holds the current version value.
    /// </summary>
    public const int CurrentVersion = 2;

    private static readonly IReadOnlyList<(int Version, string Sql)> Migrations =
    [
        (1, """
            CREATE TABLE IF NOT EXISTS update_history (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                device_id TEXT NOT NULL,
                device_name TEXT NOT NULL,
                previous_version TEXT NULL,
                new_version TEXT NULL,
                backup_path TEXT NULL,
                operation_date TEXT NOT NULL,
                status TEXT NOT NULL,
                rollback_available INTEGER NOT NULL,
                notes TEXT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_update_history_date
                ON update_history (operation_date DESC);

            CREATE TABLE IF NOT EXISTS ignored_updates (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                target_key TEXT NOT NULL UNIQUE COLLATE NOCASE,
                reason TEXT NULL,
                created_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS backup_records (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                device_id TEXT NOT NULL,
                device_name TEXT NOT NULL,
                inf_name TEXT NOT NULL,
                driver_version TEXT NULL,
                backup_directory TEXT NOT NULL,
                created_at TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_backup_records_device
                ON backup_records (device_id, created_at DESC);

            CREATE TABLE IF NOT EXISTS catalog_cache (
                cache_key TEXT PRIMARY KEY COLLATE NOCASE,
                provider_source TEXT NOT NULL,
                payload_json TEXT NOT NULL,
                cached_at TEXT NOT NULL,
                expires_at TEXT NOT NULL
            );
            """),
        (2, """
            CREATE INDEX IF NOT EXISTS ix_update_history_device
                ON update_history (device_id, operation_date DESC);
            """)
    ];

    /// <summary>
    /// Executes the get version operation asynchronously.
    /// </summary>
    public static async Task<int> GetVersionAsync(SqliteConnection connection, CancellationToken cancellationToken = default)
    {
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        object? result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Executes the apply operation asynchronously.
    /// </summary>
    public static async Task ApplyAsync(SqliteConnection connection, CancellationToken cancellationToken = default)
    {
        int currentVersion = await GetVersionAsync(connection, cancellationToken);

        if (currentVersion > CurrentVersion)
        {
            throw new OperationException(
                ErrorCode.DatabaseNewerVersion,
                $"Banco de dados criado por uma versão mais nova ({currentVersion}); esta versão suporta até {CurrentVersion}. Atualize o aplicativo.");
        }

        await ApplyUpToAsync(connection, CurrentVersion, cancellationToken);
    }

    internal static async Task ApplyUpToAsync(
        SqliteConnection connection,
        int targetVersion,
        CancellationToken cancellationToken = default)
    {
        int currentVersion = await GetVersionAsync(connection, cancellationToken);

        foreach ((int version, string sql) in Migrations.Where(m => m.Version > currentVersion && m.Version <= targetVersion))
        {
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

            await using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = (SqliteTransaction)transaction;
                command.CommandText = sql;
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await using (SqliteCommand versionCommand = connection.CreateCommand())
            {
                versionCommand.Transaction = (SqliteTransaction)transaction;
                // user_version não aceita parâmetros; o valor é um inteiro controlado pelo código.
                versionCommand.CommandText = $"PRAGMA user_version = {version};";
                await versionCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
    }
}
