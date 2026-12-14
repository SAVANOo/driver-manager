using System.Diagnostics;
using DriverManager.Core.Models;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Coletor thread-safe de timings de scan, compartilhado por coordenador e CLI.
/// </summary>
public sealed class ScanTimingsCollector
{
    private readonly Stopwatch _total = Stopwatch.StartNew();
    private readonly object _gate = new();
    private readonly List<ProviderScanTiming> _providers = [];
    private long _hardwareMs;

    /// <summary>
    /// Executes the record hardware operation.
    /// </summary>
    public void RecordHardware(TimeSpan duration)
    {
        lock (_gate)
        {
            _hardwareMs = (long)Math.Round(duration.TotalMilliseconds);
        }
    }

    /// <summary>
    /// Executes the record provider operation.
    /// </summary>
    public void RecordProvider(ProviderSource source, TimeSpan duration, bool succeeded = true, string? lastError = null)
    {
        string key = ScanTimings.ProviderKey(source);
        var timing = new ProviderScanTiming(
            key,
            (long)Math.Round(duration.TotalMilliseconds),
            succeeded,
            succeeded ? null : lastError);

        lock (_gate)
        {
            int index = _providers.FindIndex(p =>
                string.Equals(p.Provider, key, StringComparison.OrdinalIgnoreCase));

            if (index >= 0)
            {
                _providers[index] = timing;
            }
            else
            {
                _providers.Add(timing);
            }
        }
    }

    /// <summary>
    /// Executes the build operation.
    /// </summary>
    public ScanTimings Build()
    {
        lock (_gate)
        {
            return new ScanTimings(_hardwareMs, _providers.ToArray(), _total.ElapsedMilliseconds);
        }
    }
}
