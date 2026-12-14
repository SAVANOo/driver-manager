using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Models;

namespace DriverManager.Core.Export;

/// <summary>
/// Serializa inventário e histórico em CSV (RFC 4180, UTF-8 com BOM para Excel)
/// e JSON indentado. Caminho padrão: Documentos\DriverManager.
/// </summary>
public sealed class ExportService : IExportService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly UTF8Encoding CsvEncoding = new(encoderShouldEmitUTF8Identifier: true);
    private static readonly UTF8Encoding JsonEncoding = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Executes the try parse format operation.
    /// </summary>
    public static bool TryParseFormat(string? value, out ExportFormat format)
    {
        if (string.Equals(value, "csv", StringComparison.OrdinalIgnoreCase))
        {
            format = ExportFormat.Csv;
            return true;
        }

        if (string.Equals(value, "json", StringComparison.OrdinalIgnoreCase))
        {
            format = ExportFormat.Json;
            return true;
        }

        format = ExportFormat.Csv;
        return false;
    }

    /// <summary>
    /// Executes the get default export path operation.
    /// </summary>
    public static string GetDefaultExportPath(
        ExportDataType dataType,
        ExportFormat format,
        DateTimeOffset? now = null,
        string? documentsRoot = null)
    {
        string documents = string.IsNullOrWhiteSpace(documentsRoot)
            ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            : documentsRoot;
        string baseDirectory = string.IsNullOrWhiteSpace(documents)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DriverManager")
            : documents;
        string directory = Path.Combine(baseDirectory, "DriverManager");
        string prefix = dataType == ExportDataType.Inventory ? "inventory" : "history";
        string extension = format == ExportFormat.Csv ? "csv" : "json";
        string timestamp = (now ?? DateTimeOffset.Now).ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return Path.Combine(directory, $"{prefix}-{timestamp}.{extension}");
    }

    /// <summary>
    /// Executes the export inventory operation asynchronously.
    /// </summary>
    public Task<string> ExportInventoryAsync(
        IReadOnlyList<DeviceInventoryItem> items,
        ExportFormat format,
        string? outputPath = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);

        string targetPath = ResolveTargetPath(outputPath, ExportDataType.Inventory, format);
        string content = format == ExportFormat.Csv
            ? SerializeInventoryCsv(items)
            : JsonSerializer.Serialize(items, JsonOptions);
        Encoding encoding = format == ExportFormat.Csv ? CsvEncoding : JsonEncoding;
        return WriteAsync(targetPath, content, encoding, cancellationToken);
    }

    /// <summary>
    /// Executes the export history operation asynchronously.
    /// </summary>
    public Task<string> ExportHistoryAsync(
        IReadOnlyList<UpdateHistoryEntry> entries,
        ExportFormat format,
        string? outputPath = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entries);

        string targetPath = ResolveTargetPath(outputPath, ExportDataType.History, format);
        string content = format == ExportFormat.Csv
            ? SerializeHistoryCsv(entries)
            : JsonSerializer.Serialize(entries, JsonOptions);
        Encoding encoding = format == ExportFormat.Csv ? CsvEncoding : JsonEncoding;
        return WriteAsync(targetPath, content, encoding, cancellationToken);
    }

    private static string ResolveTargetPath(string? outputPath, ExportDataType dataType, ExportFormat format) =>
        string.IsNullOrWhiteSpace(outputPath)
            ? GetDefaultExportPath(dataType, format)
            : outputPath;

    private static async Task<string> WriteAsync(
        string targetPath,
        string content,
        Encoding encoding,
        CancellationToken cancellationToken)
    {
        string? directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(targetPath, content, encoding, cancellationToken);
        return targetPath;
    }

    private static string SerializeInventoryCsv(IReadOnlyList<DeviceInventoryItem> items)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(',',
            "Status",
            "DeviceClass",
            "DeviceName",
            "Manufacturer",
            "DeviceId",
            "HardwareIds",
            "DriverVersion",
            "DriverDate",
            "ProviderName",
            "InfName",
            "IsSigned"));

        foreach (DeviceInventoryItem item in items)
        {
            Device device = item.Device;
            InstalledDriver? driver = item.InstalledDriver;
            AppendCsvRow(builder,
            [
                device.Status.ToString(),
                device.DeviceClass ?? string.Empty,
                device.Name,
                device.Manufacturer ?? string.Empty,
                device.DeviceId,
                string.Join(';', device.HardwareIds),
                driver?.DriverVersion ?? string.Empty,
                driver?.DriverDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                driver?.ProviderName ?? string.Empty,
                driver?.InfName ?? string.Empty,
                driver?.IsSigned?.ToString().ToLowerInvariant() ?? string.Empty
            ]);
        }

        return builder.ToString();
    }

    private static string SerializeHistoryCsv(IReadOnlyList<UpdateHistoryEntry> entries)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(',',
            "Id",
            "OperationDate",
            "DeviceId",
            "DeviceName",
            "PreviousVersion",
            "NewVersion",
            "BackupPath",
            "Status",
            "RollbackAvailable",
            "Notes"));

        foreach (UpdateHistoryEntry entry in entries)
        {
            AppendCsvRow(builder,
            [
                entry.Id.ToString(CultureInfo.InvariantCulture),
                entry.OperationDate.ToString("O", CultureInfo.InvariantCulture),
                entry.DeviceId,
                entry.DeviceName,
                entry.PreviousVersion ?? string.Empty,
                entry.NewVersion ?? string.Empty,
                entry.BackupPath ?? string.Empty,
                entry.Status.ToString(),
                entry.RollbackAvailable.ToString().ToLowerInvariant(),
                entry.Notes ?? string.Empty
            ]);
        }

        return builder.ToString();
    }

    private static void AppendCsvRow(StringBuilder builder, IReadOnlyList<string> values)
    {
        for (int i = 0; i < values.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(',');
            }

            builder.Append(EscapeCsv(values[i]));
        }

        builder.AppendLine();
    }

    private static string EscapeCsv(string? value)
    {
        string text = value ?? string.Empty;
        if (text.IndexOfAny([',', '"', '\r', '\n']) < 0)
        {
            return text;
        }

        return $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
