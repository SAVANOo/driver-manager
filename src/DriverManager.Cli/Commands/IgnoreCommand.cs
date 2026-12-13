using System.Text.Json;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;

namespace DriverManager.Cli.Commands;

internal static class IgnoreCommand
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static async Task<int> RunAsync(string[] args, IStateRepository repository)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            PrintHelp();
            return 0;
        }

        string action = args[0].ToLowerInvariant();
        string[] rest = args[1..];

        return action switch
        {
            "list" => await ListAsync(rest, repository),
            "add" => await AddAsync(rest, repository),
            "remove" => await RemoveAsync(rest, repository),
            _ => InvalidAction(args[0])
        };
    }

    private static async Task<int> ListAsync(string[] args, IStateRepository repository)
    {
        ParsedArgs parsed = ArgParser.Parse(args, ["--json"], []);
        if (!parsed.Succeeded)
        {
            Console.Error.WriteLine(parsed.Error);
            return 1;
        }

        if (parsed.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        IReadOnlyList<IgnoredUpdate> items = await repository.GetIgnoredAsync();

        if (parsed.HasFlag("--json"))
        {
            Console.WriteLine(JsonSerializer.Serialize(items, JsonOptions));
            return 0;
        }

        if (items.Count == 0)
        {
            Console.WriteLine("Nenhuma atualização ou dispositivo ignorado.");
            return 0;
        }

        Console.WriteLine($"Itens ignorados ({items.Count}):");
        foreach (IgnoredUpdate item in items)
        {
            string reason = string.IsNullOrWhiteSpace(item.Reason) ? "-" : item.Reason;
            Console.WriteLine($"- {item.TargetKey} (Motivo: {reason} | Em: {item.CreatedAt:yyyy-MM-dd})");
        }

        return 0;
    }

    private static async Task<int> AddAsync(string[] args, IStateRepository repository)
    {
        ParsedArgs parsed = ArgParser.Parse(args, [], ["--reason"]);
        if (!parsed.Succeeded)
        {
            Console.Error.WriteLine(parsed.Error);
            return 1;
        }

        if (parsed.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        if (string.IsNullOrWhiteSpace(parsed.GetPositional(0)))
        {
            Console.Error.WriteLine("Erro: informe a chave (DeviceId, HardwareId ou PackageId) a ignorar.");
            return 1;
        }

        string key = parsed.GetPositional(0)!;
        await repository.AddIgnoreAsync(key, parsed.GetValue("--reason"));
        Console.WriteLine($"Chave adicionada à lista de ignorados: {key}");
        return 0;
    }

    private static async Task<int> RemoveAsync(string[] args, IStateRepository repository)
    {
        ParsedArgs parsed = ArgParser.Parse(args, [], []);
        if (!parsed.Succeeded)
        {
            Console.Error.WriteLine(parsed.Error);
            return 1;
        }

        if (parsed.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        if (string.IsNullOrWhiteSpace(parsed.GetPositional(0)))
        {
            Console.Error.WriteLine("Erro: informe a chave a remover.");
            return 1;
        }

        string key = parsed.GetPositional(0)!;
        bool removed = await repository.RemoveIgnoreAsync(key);
        Console.WriteLine(removed
            ? $"Chave removida da lista de ignorados: {key}"
            : $"Chave não encontrada na lista de ignorados: {key}");

        return removed ? 0 : 1;
    }

    private static int InvalidAction(string action)
    {
        Console.Error.WriteLine($"Subcomando inválido para 'ignore': '{action}'.");
        PrintHelp();
        return 1;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            Uso: driver-manager ignore <subcomando>

            Subcomandos:
              list [--json]                     Lista dispositivos/pacotes ignorados
              add <chave> [--reason <motivo>]   Ignora um DeviceId, HardwareId ou PackageId
              remove <chave>                    Remove uma chave da lista de ignorados
            """);
    }
}
