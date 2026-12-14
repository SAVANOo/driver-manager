namespace DriverManager.Core.Hardware;

/// <summary>
/// Selects the default PnP data source: native SetupAPI/CfgMgr32 with WMI fallback.
/// </summary>
public static class PnpDataSourceSelector
{
    public static IPnpDataSource CreateDefault() =>
        new FallbackPnpDataSource(new NativePnpDataSource(), new WmiPnpDataSource());

    public static IPnpDataSource CreateWithFallback(IPnpDataSource primary, IPnpDataSource fallback) =>
        new FallbackPnpDataSource(primary, fallback);
}
