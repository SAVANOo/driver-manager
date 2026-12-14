using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DriverManager.Core.Observability;

/// <summary>
/// Grava entradas de log em JSON Lines, um arquivo por dia em
/// <c>%LOCALAPPDATA%\DriverManager\logs</c>, aplicando retenção por idade.
/// </summary>
public sealed class FileAppLogger : IAppLogger, IDisposable
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _gate = new();
    private readonly string _directory;
    private readonly LogLevel _minimumLevel;
    private readonly int _retentionDays;
    private readonly TimeProvider _timeProvider;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of <see cref="FileAppLogger"/>.
    /// </summary>
    public FileAppLogger(
        string? directory = null,
        LogLevel minimumLevel = LogLevel.Information,
        int retentionDays = 14,
        TimeProvider? timeProvider = null)
    {
        _directory = string.IsNullOrWhiteSpace(directory) ? GetDefaultDirectory() : directory;
        _minimumLevel = minimumLevel;
        _retentionDays = Math.Max(1, retentionDays);
        _timeProvider = timeProvider ?? TimeProvider.System;

        Directory.CreateDirectory(_directory);
        PruneExpiredFiles();
    }

    /// <summary>
    /// Executes the get default directory operation.
    /// </summary>
    public static string GetDefaultDirectory()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "DriverManager", "logs");
    }

    /// <summary>
    /// Gets or sets the directory path.
    /// </summary>
    public string DirectoryPath => _directory;

    /// <summary>
    /// Executes the log operation.
    /// </summary>
    public void Log(
        LogLevel level,
        string operation,
        string message,
        IReadOnlyDictionary<string, object?>? data = null,
        Exception? exception = null)
    {
        if (level < _minimumLevel || _disposed)
        {
            return;
        }

        DateTimeOffset now = _timeProvider.GetLocalNow();
        var entry = new AppLogEntry(
            Timestamp: now,
            Level: level,
            Operation: operation,
            Message: message,
            Data: data,
            ExceptionType: exception?.GetType().FullName,
            ExceptionMessage: exception?.Message);

        string line = JsonSerializer.Serialize(entry, SerializerOptions);
        string filePath = Path.Combine(_directory, $"driver-manager-{now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");

        lock (_gate)
        {
            File.AppendAllText(filePath, line + Environment.NewLine, Encoding.UTF8);
        }
    }

    /// <summary>
    /// Executes the dispose operation.
    /// </summary>
    public void Dispose()
    {
        _disposed = true;
    }

    private void PruneExpiredFiles()
    {
        DateTimeOffset threshold = _timeProvider.GetLocalNow().AddDays(-_retentionDays);

        foreach (string file in Directory.EnumerateFiles(_directory, "driver-manager-*.log"))
        {
            string fileName = Path.GetFileNameWithoutExtension(file);
            string rawDate = fileName["driver-manager-".Length..];

            if (!DateTime.TryParseExact(
                    rawDate,
                    "yyyyMMdd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime fileDate))
            {
                continue;
            }

            if (new DateTimeOffset(fileDate, TimeSpan.Zero) < threshold)
            {
                try
                {
                    File.Delete(file);
                }
                catch (IOException)
                {
                    // Arquivo em uso: será removido na próxima inicialização.
                }
            }
        }
    }
}
