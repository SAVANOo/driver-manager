using System.Globalization;
using System.Management;

namespace DriverManager.Core.Hardware;

/// <summary>
/// Reads PnP device entities and signed drivers from Windows WMI without requiring administrator privileges.
/// </summary>
public sealed class WmiPnpDataSource : IPnpDataSource
{
    private const string EntityQuery =
        "SELECT DeviceID, Name, Manufacturer, PNPClass, ConfigManagerErrorCode, HardwareID, CompatibleID FROM Win32_PnPEntity";

    private const string DriverQuery =
        "SELECT DeviceID, DriverVersion, DriverDate, DriverProviderName, InfName, IsSigned FROM Win32_PnPSignedDriver";

    /// <summary>
    /// Executes the read entities operation.
    /// </summary>
    public IReadOnlyList<RawPnpEntity> ReadEntities()
    {
        var results = new List<RawPnpEntity>();
        using var searcher = new ManagementObjectSearcher(@"root\CIMV2", EntityQuery);
        using ManagementObjectCollection collection = searcher.Get();

        foreach (ManagementBaseObject obj in collection)
        {
            using (obj)
            {
                string? deviceId = GetString(obj, "DeviceID");
                if (string.IsNullOrWhiteSpace(deviceId))
                {
                    continue;
                }

                results.Add(new RawPnpEntity(
                    DeviceId: deviceId,
                    Name: GetString(obj, "Name"),
                    Manufacturer: GetString(obj, "Manufacturer"),
                    PnpClass: GetString(obj, "PNPClass"),
                    ConfigManagerErrorCode: GetUInt32(obj, "ConfigManagerErrorCode"),
                    HardwareIds: GetStringArray(obj, "HardwareID"),
                    CompatibleIds: GetStringArray(obj, "CompatibleID")));
            }
        }

        return results;
    }

    /// <summary>
    /// Executes the read signed drivers operation.
    /// </summary>
    public IReadOnlyList<RawSignedDriver> ReadSignedDrivers()
    {
        var results = new List<RawSignedDriver>();
        using var searcher = new ManagementObjectSearcher(@"root\CIMV2", DriverQuery);
        using ManagementObjectCollection collection = searcher.Get();

        foreach (ManagementBaseObject obj in collection)
        {
            using (obj)
            {
                string? deviceId = GetString(obj, "DeviceID");
                if (string.IsNullOrWhiteSpace(deviceId))
                {
                    continue;
                }

                results.Add(new RawSignedDriver(
                    DeviceId: deviceId,
                    DriverVersion: GetString(obj, "DriverVersion"),
                    RawDriverDate: GetString(obj, "DriverDate"),
                    DriverProviderName: GetString(obj, "DriverProviderName"),
                    InfName: GetString(obj, "InfName"),
                    IsSigned: GetBoolean(obj, "IsSigned")));
            }
        }

        return results;
    }

    private static string? GetString(ManagementBaseObject obj, string propertyName)
    {
        object? value = obj.Properties[propertyName]?.Value;
        return value?.ToString();
    }

    private static uint? GetUInt32(ManagementBaseObject obj, string propertyName)
    {
        object? value = obj.Properties[propertyName]?.Value;
        if (value is null)
        {
            return null;
        }

        return Convert.ToUInt32(value, CultureInfo.InvariantCulture);
    }

    private static bool? GetBoolean(ManagementBaseObject obj, string propertyName)
    {
        object? value = obj.Properties[propertyName]?.Value;
        if (value is null)
        {
            return null;
        }

        return Convert.ToBoolean(value, CultureInfo.InvariantCulture);
    }

    private static string[] GetStringArray(ManagementBaseObject obj, string propertyName)
    {
        object? value = obj.Properties[propertyName]?.Value;
        if (value is not string[] array || array.Length == 0)
        {
            return Array.Empty<string>();
        }

        return array.Where(static s => !string.IsNullOrWhiteSpace(s)).ToArray();
    }
}
