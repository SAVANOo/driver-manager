using System.Globalization;
using DriverManager.Core.Persistence;
using Microsoft.Data.Sqlite;

namespace DriverManager.Core.Diagnostics;

/// <summary>
/// Abre o banco SQLite em modo somente leitura (sem criar arquivos, WAL ou backups)
/// e consulta versão do schema e integridade.
/// </summary>
public sealed class ReadOnlyDatabaseProbe : IDoctorDatabaseProbe
{
    private readonly string _databasePath;

    /// <summary>
    /// Initializes a new instance of <see cref="ReadOnlyDatabaseProbe"/>.
    /// </summary>
    public ReadOnlyDatabaseProbe(string databasePath)
    {
        _databasePath = string.IsNullOrWhiteSpace(databasePath)
            ? throw new ArgumentException("Database path cannot be empty.", nameof(databasePath))
            : databasePath;
    }

    /// <summary>
    /// Executes the inspect operation asynchronously.
    /// </summary>
    public async Task<DoctorDatabaseResult> InspectAsync(CancellationToken cancellationToken = default)
    {
        int expected = SqliteSchema.CurrentVersion;

        if (!File.Exists(_databasePath))
        {
            return new DoctorDatabaseResult(
                Exists: false,
                SchemaVersion: null,
                ExpectedSchemaVersion: expected,
                IntegrityOk: null,
                Status: DoctorStatus.Warning,
                Summary: $"Banco local ainda não criado ({Path.GetFileName(_databasePath)}).");
        }

        try
        {
            await using var connection = new SqliteConnection(BuildReadOnlyConnectionString());
            await connection.OpenAsync(cancellationToken);

            await using (SqliteCommand versionCommand = connection.CreateCommand())
            {
                versionCommand.CommandText = "PRAGMA user_version;";
                object? versionResult = await versionCommand.ExecuteScalarAsync(cancellationToken);
                int schemaVersion = Convert.ToInt32(versionResult, CultureInfo.InvariantCulture);

                await using SqliteCommand integrityCommand = connection.CreateCommand();
                integrityCommand.CommandText = "PRAGMA integrity_check;";
                object? integrityResult = await integrityCommand.ExecuteScalarAsync(cancellationToken);
                string integrityText = Convert.ToString(integrityResult, CultureInfo.InvariantCulture) ?? string.Empty;
                bool integrityOk = string.Equals(integrityText.Trim(), "ok", StringComparison.OrdinalIgnoreCase);

                DoctorStatus status;
                string summary;
                if (!integrityOk)
                {
                    status = DoctorStatus.Error;
                    summary = $"Integridade do banco falhou: {integrityText}.";
                }
                else if (schemaVersion > expected)
                {
                    status = DoctorStatus.Error;
                    summary = $"Schema {schemaVersion} é mais novo que o suportado ({expected}).";
                }
                else if (schemaVersion < expected)
                {
                    status = DoctorStatus.Warning;
                    summary = $"Schema {schemaVersion} desatualizado (esperado {expected}); será migrado com backup.";
                }
                else
                {
                    status = DoctorStatus.Ok;
                    summary = $"Schema {schemaVersion} ok; integridade ok.";
                }

                return new DoctorDatabaseResult(
                    Exists: true,
                    SchemaVersion: schemaVersion,
                    ExpectedSchemaVersion: expected,
                    IntegrityOk: integrityOk,
                    Status: status,
                    Summary: summary);
            }
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException)
        {
            return new DoctorDatabaseResult(
                Exists: true,
                SchemaVersion: null,
                ExpectedSchemaVersion: expected,
                IntegrityOk: false,
                Status: DoctorStatus.Error,
                Summary: $"Falha ao inspecionar banco: {ex.GetType().Name}.");
        }
    }

    private string BuildReadOnlyConnectionString()
    {
        // immutable=1 garante que o SQLite não crie -wal/-shm nem altere o arquivo.
        string escapedPath = _databasePath.Replace("?", "%3f", StringComparison.Ordinal);
        return new SqliteConnectionStringBuilder
        {
            DataSource = $"file:{escapedPath}?mode=ro&immutable=1",
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString();
    }
}
