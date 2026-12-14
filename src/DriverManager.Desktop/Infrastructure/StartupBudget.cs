namespace DriverManager.Desktop.Infrastructure;

/// <summary>
/// Orçamento de cold start (PERF-08): a janela principal precisa estar interativa
/// em menos de 1,5s, sem aguardar a inicialização do SQLite nem o auto-scan.
/// </summary>
internal static class StartupBudget
{
    public const int InteractiveBudgetMilliseconds = 1500;

    public static TimeSpan InteractiveBudget => TimeSpan.FromMilliseconds(InteractiveBudgetMilliseconds);

    public static bool IsWithinInteractiveBudget(TimeSpan elapsed) =>
        elapsed >= TimeSpan.Zero && elapsed < InteractiveBudget;
}
