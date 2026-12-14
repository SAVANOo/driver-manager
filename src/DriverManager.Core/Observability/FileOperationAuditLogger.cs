using System.Reflection;
using System.Text;
using System.Text.Json;

namespace DriverManager.Core.Observability;

/// <summary>
/// Trilha de auditoria append-only em JSON Lines no arquivo <c>operations.log</c>.
/// Cada linha contém <c>timestamp</c>, <c>correlationId</c>, <c>operation</c>,
/// <c>result</c>, <c>version</c> e <c>data</c> sanitizado.
/// </summary>
public sealed class FileOperationAuditLogger : IOperationAuditLogger, IDisposable
{
    /// <summary>
    /// Holds the file name value.
    /// </summary>
    public const string FileName = "operations.log";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly object _gate = new();
    private readonly string _filePath;
    private readonly TimeProvider _timeProvider;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of <see cref="FileOperationAuditLogger"/>.
    /// </summary>
    public FileOperationAuditLogger(
        string? directory = null,
        TimeProvider? timeProvider = null)
    {
        string resolvedDirectory = string.IsNullOrWhiteSpace(directory)
            ? FileAppLogger.GetDefaultDirectory()
            : directory;

        Directory.CreateDirectory(resolvedDirectory);
        _filePath = Path.Combine(resolvedDirectory, FileName);
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Gets or sets the file path.
    /// </summary>
    public string FilePath => _filePath;

    /// <summary>
    /// Executes the record operation.
    /// </summary>
    public void Record(OperationAuditEntry entry)
    {
        if (_disposed)
        {
            return;
        }

        var persisted = entry with
        {
            Timestamp = entry.Timestamp == default ? _timeProvider.GetUtcNow() : entry.Timestamp,
            CorrelationId = string.IsNullOrWhiteSpace(entry.CorrelationId) ? Guid.NewGuid().ToString("N") : entry.CorrelationId,
            Operation = entry.Operation,
            Result = entry.Result,
            Version = string.IsNullOrWhiteSpace(entry.Version) ? OperationAudit.GetVersion() : entry.Version,
            Data = OperationAuditSanitizer.Sanitize(entry.Data)
        };

        string line = JsonSerializer.Serialize(persisted, SerializerOptions);

        lock (_gate)
        {
            using var stream = new FileStream(_filePath, FileMode.Append, FileAccess.Write, FileShare.Read);
            using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.WriteLine(line);
        }
    }

    /// <summary>
    /// Executes the dispose operation.
    /// </summary>
    public void Dispose()
    {
        _disposed = true;
        OperationAudit.ClearCorrelation();
    }
}
