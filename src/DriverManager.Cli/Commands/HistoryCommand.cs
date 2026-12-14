using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Export;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;

namespace DriverManager.Cli.Commands;

internal static class HistoryCommand
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<int> RunAsync(string[] args, IStateRepository repository, IExportService? exportService = null)
    {
        ParsedArgs parsed = ArgParser.Parse(args, ["--json"], ["--limit", "--export", "--out", "--output"]);
        if (!parsed.Succeeded)
        {
            Console.Error.WriteLine($"Erro: {parsed.Error}");
            PrintHelp();
            return 1;
        }

        if (parsed.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        int limit = 50;
        if (parsed.GetValue("--limit") is not null && !parsed.TryGetPositiveInt("--limit", out limit))
        {
            Console.Error.WriteLine("Erro: '--limit' exige um número inteiro positivo.");
            return 1;
        }

        ExportFormat? exportFormat = null;
        string? exportRaw = parsed.GetValue("--export");
        if (exportRaw is not null)
        {
            if (!ExportService.TryParseFormat(exportRaw, out ExportFormat parsedFormat))
            {
                Console.Error.WriteLine("Erro: '--export' aceita apenas 'csv' ou 'json'.");
                return 1;
            }

            exportFormat = parsedFormat;
        }

        bool asJson = parsed.HasFlag("--json");

        IReadOnlyList<UpdateHistoryEntry> entries = await repository.GetHistoryAsync(limit);
        if (exportFormat is not null)
        {
            if (exportService is null)
            {
                Console.Error.WriteLine("Erro: serviço de exportação indisponível.");
                return 1;
            }

            try
            {
                string path = await exportService.ExportHistoryAsync(
                    entries,
                    exportFormat.Value,
                    parsed.GetValue("--out") ?? parsed.GetValue("--output"));
                Console.WriteLine($"Histórico exportado para: {path}");
                return 0;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Erro ao exportar histórico: {ex.Message}");
                return 1;
            }
        }

        if (asJson)
        {
            Console.WriteLine(JsonSerializer.Serialize(entries, JsonOptions));
            return 0;
        }

        if (entries.Count == 0)
        {
            Console.WriteLine("Nenhum registro no histórico de atualizações.");
            return 0;
        }

        Console.WriteLine($"Histórico de operações ({entries.Count} registro(s)):");
        Console.WriteLine();
        string header = $"{"ID",-5} {"Data",-19} {"Status",-11} {"Dispositivo",-32} {"Anterior",-14} {"Nova",-14} {"Rollback"}";
        Console.WriteLine(header);
        Console.WriteLine(new string('-', header.Length + 4));

        foreach (UpdateHistoryEntry entry in entries)
        {
            string date = entry.OperationDate.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            string name = entry.DeviceName.Length > 32 ? entry.DeviceName[..31] + "…" : entry.DeviceName;
            string prev = entry.PreviousVersion ?? "-";
            string next = entry.NewVersion ?? "-";
            string rollback = entry.RollbackAvailable ? "Sim" : "Não";

            Console.WriteLine(
                $"{entry.Id,-5} {date,-19} {entry.Status,-11} {name,-32} {prev,-14} {next,-14} {rollback}");
        }

        return 0;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            Uso: driver-manager history [opções]

            Opções:
              --limit <n>   Quantidade máxima de registros (padrão: 50)
              --json        Exibe a saída em formato JSON
              --export <fmt> Exporta o resultado em CSV ou JSON (csv|json)
              --out <arquivo> Caminho do arquivo exportado (padrão: Documentos\DriverManager)
              -h, --help    Exibe esta ajuda
            """);
    }
}
