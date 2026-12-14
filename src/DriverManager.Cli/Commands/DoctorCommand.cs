using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Diagnostics;

namespace DriverManager.Cli.Commands;

internal static class DoctorCommand
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<int> RunAsync(
        string[] args,
        DoctorService service,
        TextWriter? output = null,
        TextWriter? error = null)
    {
        TextWriter stdout = output ?? Console.Out;
        TextWriter stderr = error ?? Console.Error;

        ParsedArgs parsed = ArgParser.Parse(args, ["--json"], []);
        if (!parsed.Succeeded)
        {
            await stderr.WriteLineAsync(parsed.Error);
            return 1;
        }

        if (parsed.ShowHelp)
        {
            await PrintHelpAsync(stdout);
            return 0;
        }

        if (parsed.Positionals.Count > 0)
        {
            await stderr.WriteLineAsync($"Opção desconhecida: '{parsed.Positionals[0]}'.");
            return 1;
        }

        DoctorReport report = await service.CreateReportAsync();

        if (parsed.HasFlag("--json"))
        {
            await stdout.WriteLineAsync(JsonSerializer.Serialize(report, JsonOptions));
        }
        else
        {
            await WriteHumanAsync(stdout, report);
        }

        return report.Healthy ? 0 : 1;
    }

    private static async Task WriteHumanAsync(TextWriter output, DoctorReport report)
    {
        await output.WriteLineAsync($"driver-manager doctor {report.Version}");
        await output.WriteLineAsync($"Admin: {(report.IsAdministrator ? "sim" : "não")}");
        await output.WriteLineAsync($"PnP: {FormatCheck(report.Pnp)}");
        await output.WriteLineAsync($"Banco: [{report.Database.Status}] {report.Database.Summary}");
        await output.WriteLineAsync($"Fontes: {FormatCheck(report.Fonts)}");
        await output.WriteLineAsync($"Rede: {FormatCheck(report.Network)}");
        await output.WriteLineAsync($"Autostart: {FormatCheck(report.Autostart)}");
        await output.WriteLineAsync($"Binário: [{report.Binary.Status}] {report.Binary.Summary} sha256={report.Binary.Sha256} authenticode={report.Binary.AuthenticodeStatus}");
        await output.WriteLineAsync($"Resultado: {(report.Healthy ? "OK" : "FALHA")}");
    }

    private static string FormatCheck(DoctorCheckResult check) =>
        string.Create(CultureInfo.InvariantCulture, $"[{check.Status}] {check.Summary}");

    private static Task PrintHelpAsync(TextWriter output) =>
        output.WriteLineAsync("""
            Uso: driver-manager doctor [--json]

            Executa diagnóstico somente leitura: versão, admin, PnP, banco (schema/integridade),
            fontes, rede, autostart e o próprio executável (SHA-256 e Authenticode).
            Nenhum arquivo ou registro é alterado.

            Opções:
              --json    Emite o relatório em JSON
              -h, --help
            """);
}
