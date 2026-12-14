using System.Diagnostics;
using DriverManager.Core.Models;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Tempo gasto em um provedor de catálogo durante o scan.
/// </summary>
/// <param name="Provider">The provider value.</param>
/// <param name="DurationMs">The duration ms value.</param>
/// <param name="Succeeded">The succeeded value.</param>
/// <param name="LastError">The last error message, when the provider failed.</param>
public sealed record ProviderScanTiming(string Provider, long DurationMs, bool Succeeded, string? LastError = null);
