namespace DriverManager.Desktop.Infrastructure;

/// <summary>
/// Orçamento de exibição do splash (UI-08): evita flicker (mínimo visível) e
/// garante cold start com splash abaixo de 800ms (máximo 750ms), sem esperar o scan.
/// </summary>
internal static class SplashSchedule
{
    public const int MinimumVisibleMilliseconds = 300;
    public const int MaximumVisibleMilliseconds = 750;
    public const int ColdStartBudgetMilliseconds = 800;

    public static TimeSpan MinimumVisible => TimeSpan.FromMilliseconds(MinimumVisibleMilliseconds);

    public static TimeSpan MaximumVisible => TimeSpan.FromMilliseconds(MaximumVisibleMilliseconds);

    public static TimeSpan ColdStartBudget => TimeSpan.FromMilliseconds(ColdStartBudgetMilliseconds);

    /// <summary>
    /// Tempo restante para fechar o splash depois que a janela principal ficou pronta.
    /// Nunca passa do máximo nem volta atrás.
    /// </summary>
    public static TimeSpan CloseDelayAfter(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero)
        {
            elapsed = TimeSpan.Zero;
        }

        TimeSpan maxRemaining = MaximumVisible - elapsed;
        if (maxRemaining <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        TimeSpan minRemaining = MinimumVisible - elapsed;
        if (minRemaining <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        return minRemaining < maxRemaining ? minRemaining : maxRemaining;
    }

    public static bool IsWithinBudget(TimeSpan visibleFor) =>
        visibleFor >= TimeSpan.Zero && visibleFor < ColdStartBudget;
}
