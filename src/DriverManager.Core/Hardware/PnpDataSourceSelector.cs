namespace DriverManager.Core.Hardware;

/// <summary>
/// Selects the default PnP data source: native SetupAPI/CfgMgr32 with WMI fallback.
/// </summary>
public static class PnpDataSourceSelector
{
    /// <summary>
    /// Executes the create default operation.
    /// </summary>
    public static IPnpDataSource CreateDefault() =>
        new FallbackPnpDataSource(new NativePnpDataSource(), new WmiPnpDataSource());

    /// <summary>
    /// Executes the create with fallback operation.
    /// </summary>
    public static IPnpDataSource CreateWithFallback(IPnpDataSource primary, IPnpDataSource fallback) =>
        new FallbackPnpDataSource(primary, fallback);
}
