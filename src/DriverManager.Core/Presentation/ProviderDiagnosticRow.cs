using DriverManager.Core.Catalog;

namespace DriverManager.Core.Presentation;

/// <summary>
/// Linha da tela de Diagnóstico: tempo, status e último erro de um provedor do scan.
/// </summary>
/// <param name="Provider">Chave técnica do provedor (wua, catalog, winget).</param>
/// <param name="ProviderLabel">Nome amigável do provedor.</param>
/// <param name="DurationText">Duração formatada em milissegundos ou n/a.</param>
/// <param name="StatusText">Status legível (OK, Falha ou Não executado).</param>
/// <param name="LastErrorText">Último erro registrado ou "-" quando não houve falha.</param>
/// <param name="Succeeded">Indica se o provedor concluiu com sucesso.</param>
/// <param name="Executed">Indica se o provedor participou do último scan.</param>
public sealed record ProviderDiagnosticRow(
    string Provider,
    string ProviderLabel,
    string DurationText,
    string StatusText,
    string LastErrorText,
    bool Succeeded,
    bool Executed)
{
    private static readonly (string Key, string Label)[] KnownProviders =
    [
        ("wua", "Windows Update (WUA)"),
        ("catalog", "Microsoft Update Catalog"),
        ("winget", "Componentes de Jogos (Winget)")
    ];

    /// <summary>
    /// Monta as linhas de diagnóstico a partir dos timings coletados no último scan.
    /// </summary>
    public static IReadOnlyList<ProviderDiagnosticRow> FromTimings(ScanTimings? timings)
    {
        var rows = new List<ProviderDiagnosticRow>();

        foreach ((string key, string label) in KnownProviders)
        {
            rows.Add(FromTiming(key, label, timings?.FindProvider(key)));
        }

        if (timings is not null)
        {
            foreach (ProviderScanTiming timing in timings.Providers)
            {
                bool alreadyListed = KnownProviders.Any(
                    known => string.Equals(known.Key, timing.Provider, StringComparison.OrdinalIgnoreCase));
                if (!alreadyListed)
                {
                    rows.Add(FromTiming(timing.Provider, timing.Provider, timing));
                }
            }
        }

        return rows;
    }

    private static ProviderDiagnosticRow FromTiming(
        string key,
        string label,
        ProviderScanTiming? timing)
    {
        if (timing is null)
        {
            return new ProviderDiagnosticRow(
                Provider: key,
                ProviderLabel: label,
                DurationText: "n/a",
                StatusText: "Não executado",
                LastErrorText: "-",
                Succeeded: false,
                Executed: false);
        }

        string lastError = timing.Succeeded
            ? "-"
            : string.IsNullOrWhiteSpace(timing.LastError)
                ? "Falha sem detalhes registrados."
                : timing.LastError;

        return new ProviderDiagnosticRow(
            Provider: timing.Provider,
            ProviderLabel: label,
            DurationText: $"{timing.DurationMs} ms",
            StatusText: timing.Succeeded ? "OK" : "Falha",
            LastErrorText: lastError,
            Succeeded: timing.Succeeded,
            Executed: true);
    }
}
