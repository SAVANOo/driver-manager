using DriverManager.Core.Observability;

namespace DriverManager.Core.Hardware;

/// <summary>
/// Tries the preferred <see cref="IPnpDataSource"/> and transparently falls back
/// to the alternate source (WMI) if native enumeration is unavailable or fails.
/// </summary>
public sealed class FallbackPnpDataSource : IPnpSnapshotDataSource
{
    private readonly IPnpDataSource _primary;
    private readonly IPnpDataSource _fallback;
    private readonly object _gate = new();
    private bool _useFallback;

    /// <summary>
    /// Initializes a new instance of <see cref="FallbackPnpDataSource"/>.
    /// </summary>
    public FallbackPnpDataSource(IPnpDataSource primary, IPnpDataSource fallback)
    {
        _primary = primary ?? throw new ArgumentNullException(nameof(primary));
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
    }

    /// <summary>
    /// Gets or sets the is using fallback.
    /// </summary>
    public bool IsUsingFallback
    {
        get
        {
            lock (_gate)
            {
                return _useFallback;
            }
        }
    }

    /// <summary>
    /// Executes the read entities operation.
    /// </summary>
    public IReadOnlyList<RawPnpEntity> ReadEntities() => Execute(static source => source.ReadEntities());

    /// <summary>
    /// Executes the read signed drivers operation.
    /// </summary>
    public IReadOnlyList<RawSignedDriver> ReadSignedDrivers() => Execute(static source => source.ReadSignedDrivers());

    /// <summary>
    /// Executes the read snapshot operation.
    /// </summary>
    public PnpDataSourceSnapshot ReadSnapshot() =>
        Execute(static source => source is IPnpSnapshotDataSource snapshotSource
            ? snapshotSource.ReadSnapshot()
            : new PnpDataSourceSnapshot(source.ReadEntities(), source.ReadSignedDrivers()));

    private T Execute<T>(Func<IPnpDataSource, T> operation)
    {
        lock (_gate)
        {
            if (!_useFallback)
            {
                try
                {
                    return operation(_primary);
                }
                catch (Exception ex) when (IsFallbackEligible(ex))
                {
                    _useFallback = true;
                    AppLog.Warn(
                        "hardware.pnp.fallback",
                        "Falha ao enumerar PnP via fonte nativa; usando WMI como fallback.",
                        new Dictionary<string, object?>
                        {
                            ["primary"] = _primary.GetType().Name,
                            ["fallback"] = _fallback.GetType().Name,
                            ["error"] = ex.GetType().Name
                        });
                }
            }

            return operation(_fallback);
        }
    }

    private static bool IsFallbackEligible(Exception exception) =>
        exception is not (OutOfMemoryException or StackOverflowException)
        && exception is not ObjectDisposedException
        && exception is not OperationCanceledException;
}
