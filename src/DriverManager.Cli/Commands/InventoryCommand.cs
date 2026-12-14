using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Hardware;
using DriverManager.Core.Models;

namespace DriverManager.Cli.Commands;

internal static class InventoryCommand
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<int> RunAsync(string[] args, IHardwareScanner scanner)
    {
        if (!TryParseOptions(args, out InventoryOptions options, out string? error))
        {
            Console.Error.WriteLine($"Erro: {error}");
            PrintHelp();
            return 1;
        }

        if (options.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        IReadOnlyList<DeviceInventoryItem> allItems;
        TimeSpan? coldElapsed = null;
        TimeSpan? warmElapsed = null;
        if (options.ShowTimings)
        {
            var coldStopwatch = Stopwatch.StartNew();
            await scanner.ScanAsync();
            coldStopwatch.Stop();
            coldElapsed = coldStopwatch.Elapsed;

            var warmStopwatch = Stopwatch.StartNew();
            allItems = await scanner.ScanAsync();
            warmStopwatch.Stop();
            warmElapsed = warmStopwatch.Elapsed;
        }
        else
        {
            allItems = await scanner.ScanAsync();
        }

        IEnumerable<DeviceInventoryItem> query = allItems;

        if (options.FaultyOnly)
        {
            query = query.Where(static item =>
                item.Device.Status is DeviceStatus.MissingDriver or DeviceStatus.Faulty);
        }

        if (!string.IsNullOrWhiteSpace(options.DeviceClass))
        {
            query = query.Where(item =>
                !string.IsNullOrWhiteSpace(item.Device.DeviceClass) &&
                item.Device.DeviceClass.Contains(options.DeviceClass, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(options.Search))
        {
            query = query.Where(item => MatchesSearch(item.Device, options.Search));
        }

        List<DeviceInventoryItem> filtered = query.ToList();
        int totalMatched = filtered.Count;

        if (options.Limit is > 0)
        {
            filtered = filtered.Take(options.Limit.Value).ToList();
        }

        if (coldElapsed is not null && warmElapsed is not null)
        {
            string timingLine =
                $"Timings do inventário: cold={coldElapsed.Value.TotalMilliseconds:F1}ms | warm={warmElapsed.Value.TotalMilliseconds:F1}ms";
            if (options.AsJson)
            {
                Console.Error.WriteLine(timingLine);
            }
            else
            {
                Console.WriteLine(timingLine);
            }
        }

        if (options.AsJson)
        {
            Console.WriteLine(JsonSerializer.Serialize(filtered, JsonOptions));
            return 0;
        }

        PrintSummary(allItems, totalMatched, filtered.Count);
        PrintTable(filtered);
        return 0;
    }

    private static bool MatchesSearch(Device device, string search)
    {
        return device.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
            || device.DeviceId.Contains(search, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(device.Manufacturer) &&
                device.Manufacturer.Contains(search, StringComparison.OrdinalIgnoreCase))
            || device.HardwareIds.Any(id => id.Contains(search, StringComparison.OrdinalIgnoreCase));
    }

    private static void PrintSummary(
        IReadOnlyList<DeviceInventoryItem> allItems,
        int totalMatched,
        int displayed)
    {
        int okCount = allItems.Count(static i => i.Device.Status == DeviceStatus.Ok);
        int missingCount = allItems.Count(static i => i.Device.Status == DeviceStatus.MissingDriver);
        int faultyCount = allItems.Count(static i => i.Device.Status == DeviceStatus.Faulty);
        int otherCount = allItems.Count - okCount - missingCount - faultyCount;

        Console.WriteLine(
            $"Inventário PnP: {allItems.Count} dispositivos | Ok: {okCount} | Sem driver: {missingCount} | Com erro: {faultyCount} | Desabilitados/Desconectados: {otherCount}");

        if (totalMatched != allItems.Count || displayed != totalMatched)
        {
            Console.WriteLine($"Exibindo {displayed} de {totalMatched} dispositivo(s) após filtros.");
        }

        Console.WriteLine();
    }

    private static void PrintTable(List<DeviceInventoryItem> items)
    {
        if (items.Count == 0)
        {
            Console.WriteLine("Nenhum dispositivo encontrado com os filtros informados.");
            return;
        }

        string header =
            $"{"Status",-14} {"Classe",-16} {"Dispositivo",-36} {"Versão",-16} {"Data",-10} {"INF",-18} {"Hardware ID Principal"}";
        Console.WriteLine(header);
        Console.WriteLine(new string('-', header.Length + 12));

        foreach (DeviceInventoryItem item in items)
        {
            string status = item.Device.Status.ToString();
            string deviceClass = Truncate(item.Device.DeviceClass ?? "-", 16);
            string name = Truncate(item.Device.Name, 36);
            string version = Truncate(item.InstalledDriver?.DriverVersion ?? "-", 16);
            string date = item.InstalledDriver?.DriverDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "-";
            string inf = Truncate(item.InstalledDriver?.InfName ?? "-", 18);
            string hardwareId = item.Device.HardwareIds.Count > 0 ? item.Device.HardwareIds[0] : "-";

            Console.WriteLine(
                $"{status,-14} {deviceClass,-16} {name,-36} {version,-16} {date,-10} {inf,-18} {hardwareId}");
        }
    }

    private static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        return string.Concat(value.AsSpan(0, maxLength - 1), "…");
    }

    private static bool TryParseOptions(string[] args, out InventoryOptions options, out string? error)
    {
        ParsedArgs parsed = ArgParser.Parse(args, ["--json", "--faulty-only", "--timings"], ["--class", "--search", "--limit"]);
        error = parsed.Error;

        if (!parsed.Succeeded)
        {
            options = new InventoryOptions();
            return false;
        }

        int? limit = null;
        if (parsed.GetValue("--limit") is not null)
        {
            if (!parsed.TryGetPositiveInt("--limit", out int parsedLimit))
            {
                error = "A opção '--limit' exige um número inteiro positivo.";
                options = new InventoryOptions();
                return false;
            }

            limit = parsedLimit;
        }

        options = new InventoryOptions
        {
            ShowHelp = parsed.ShowHelp,
            AsJson = parsed.HasFlag("--json"),
            FaultyOnly = parsed.HasFlag("--faulty-only"),
            ShowTimings = parsed.HasFlag("--timings"),
            DeviceClass = parsed.GetValue("--class"),
            Search = parsed.GetValue("--search"),
            Limit = limit
        };
        return true;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            Uso: driver-manager inventory [opções]

            Opções:
              --json            Exibe a saída em formato JSON
              --faulty-only     Mostra apenas dispositivos sem driver ou com erro
              --timings         Mede a enumeração cold/warm (executa o scan duas vezes)
              --class <classe>  Filtra pela classe PnP (ex.: Display, Net, MEDIA)
              --search <termo>  Filtra por nome, fabricante, DeviceId ou Hardware ID
              --limit <n>       Limita a quantidade de dispositivos exibidos
              -h, --help        Exibe esta ajuda
            """);
    }

    private sealed record InventoryOptions(
        bool ShowHelp = false,
        bool AsJson = false,
        bool FaultyOnly = false,
        bool ShowTimings = false,
        string? DeviceClass = null,
        string? Search = null,
        int? Limit = null);
}
