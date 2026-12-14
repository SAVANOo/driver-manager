namespace DriverManager.Tests.Performance;

/// <summary>
/// Deterministic budget check shared by performance regression tests (PERF-10).
/// </summary>
internal static class PerformanceBudget
{
    public static bool IsWithin(TimeSpan elapsed, TimeSpan budget) =>
        elapsed >= TimeSpan.Zero && elapsed <= budget;

    public static string ExceededMessage(string scenario, TimeSpan elapsed, TimeSpan budget) =>
        $"{scenario} excedeu o orçamento: {elapsed.TotalMilliseconds:F1} ms > {budget.TotalMilliseconds:F0} ms.";
}
