using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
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

    public static async Task<int> RunAsync(string[] args, IStateRepository repository)
    {
        int limit = 50;
        bool asJson = false;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-h":
                case "--help":
                    PrintHelp();
                    return 0;
                case "--json":
                    asJson = true;
                    break;
                case "--limit":
                    if (i + 1 >= args.Length || !int.TryParse(args[++i], out limit) || limit <= 0)
                    {
                        Console.Error.WriteLine("Erro: '--limit' exige um número inteiro positivo.");
                        return 1;
                    }
                    break;
                default:
                    Console.Error.WriteLine($"Opção desconhecida: '{args[i]}'.");
                    PrintHelp();
                    return 1;
            }
        }

        IReadOnlyList<UpdateHistoryEntry> entries = await repository.GetHistoryAsync(limit);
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
              -h, --help    Exibe esta ajuda
            """);
    }
}
