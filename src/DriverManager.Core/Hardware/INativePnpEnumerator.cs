namespace DriverManager.Core.Hardware;

/// <summary>
/// Low-level contract over the native Windows PnP enumerator. Exists so the
/// native data source can be exercised deterministically in tests.
/// </summary>
internal interface INativePnpEnumerator
{
    PnpDataSourceSnapshot ReadSnapshot();
}
