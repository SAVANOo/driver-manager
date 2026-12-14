using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace DriverManager.Core.Hardware;

/// <summary>
/// Enumerates present PnP devices and their installed driver metadata through
/// SetupAPI/CfgMgr32 P/Invoke.
/// </summary>
internal sealed class SetupApiPnpEnumerator : INativePnpEnumerator
{
    private const uint DigcfPresent = 0x00000002;
    private const uint DigcfAllClasses = 0x00000004;
    private const uint ErrorInsufficientBuffer = 122;
    private const uint ErrorNoMoreItems = 259;
    private const uint SpdrpDeviceDesc = 0x00000000;
    private const uint SpdrpHardwareId = 0x00000001;
    private const uint SpdrpCompatibleIds = 0x00000002;
    private const uint SpdrpClass = 0x00000008;
    private const uint SpdrpMfg = 0x0000000B;
    private const uint SpdrpDriver = 0x00000009;
    private const uint DicsFlagGlobal = 0x00000001;
    private const uint DiregDrv = 0x00000001;
    private const uint KeyRead = 0x00020019;
    private const uint RegSz = 1;
    private const uint RegExpandSz = 2;
    private const uint DnHasProblem = 0x00000400;

    private static readonly IntPtr InvalidHandleValue = new(-1);
    private static readonly ConcurrentDictionary<string, bool> SignedInfCache =
        new(StringComparer.OrdinalIgnoreCase);

    public PnpDataSourceSnapshot ReadSnapshot()
    {
        var entities = new List<RawPnpEntity>();
        var drivers = new List<RawSignedDriver>();

        foreach (DeviceEntry entry in EnumerateDevices())
        {
            entities.Add(new RawPnpEntity(
                DeviceId: entry.DeviceId,
                Name: entry.Name,
                Manufacturer: entry.Manufacturer,
                PnpClass: entry.PnpClass,
                ConfigManagerErrorCode: entry.ConfigManagerErrorCode,
                HardwareIds: entry.HardwareIds,
                CompatibleIds: entry.CompatibleIds));

            if (entry.DriverInfo is null)
            {
                continue;
            }

            DriverEntry driver = entry.DriverInfo;
            drivers.Add(new RawSignedDriver(
                DeviceId: entry.DeviceId,
                DriverVersion: driver.DriverVersion,
                RawDriverDate: driver.RawDriverDate,
                DriverProviderName: driver.ProviderName,
                InfName: driver.InfName,
                IsSigned: driver.IsSigned));
        }

        return new PnpDataSourceSnapshot(entities, drivers);
    }

    internal static string? NormalizeDriverDate(string? registryDate)
    {
        if (string.IsNullOrWhiteSpace(registryDate))
        {
            return null;
        }

        string trimmed = registryDate.Trim();
        if (trimmed.Length >= 8 &&
            DateOnly.TryParseExact(trimmed[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly compact))
        {
            return compact.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }

        if (DateTime.TryParse(trimmed, CultureInfo.CurrentCulture, DateTimeStyles.None, out DateTime parsed) ||
            DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
        {
            return parsed.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }

        return trimmed;
    }

    internal static string[] ParseMultiString(byte[] buffer)
    {
        if (buffer.Length == 0)
        {
            return Array.Empty<string>();
        }

        string raw = Encoding.Unicode.GetString(buffer);
        return raw.Split('\0', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static List<DeviceEntry> EnumerateDevices()
    {
        IntPtr deviceInfoSet = SetupDiGetClassDevsW(
            IntPtr.Zero,
            null,
            IntPtr.Zero,
            DigcfPresent | DigcfAllClasses);

        if (deviceInfoSet == InvalidHandleValue)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "SetupDiGetClassDevs falhou.");
        }

        try
        {
            var entries = new List<DeviceEntry>();
            uint index = 0;
            while (true)
            {
                var deviceInfoData = new SpDevInfoData
                {
                    cbSize = (uint)Marshal.SizeOf<SpDevInfoData>()
                };

                if (!SetupDiEnumDeviceInfo(deviceInfoSet, index, ref deviceInfoData))
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error == ErrorNoMoreItems)
                    {
                        break;
                    }

                    throw new Win32Exception(error, "SetupDiEnumDeviceInfo falhou.");
                }

                index++;
                string? deviceId = GetInstanceId(deviceInfoSet, ref deviceInfoData);
                if (string.IsNullOrWhiteSpace(deviceId))
                {
                    continue;
                }

                string? driverKey = GetStringProperty(deviceInfoSet, ref deviceInfoData, SpdrpDriver);
                DriverEntry? driverInfo = string.IsNullOrWhiteSpace(driverKey)
                    ? null
                    : ReadDriverInfo(deviceInfoSet, ref deviceInfoData);

                entries.Add(new DeviceEntry(
                    DeviceId: deviceId,
                    Name: GetStringProperty(deviceInfoSet, ref deviceInfoData, SpdrpDeviceDesc),
                    Manufacturer: GetStringProperty(deviceInfoSet, ref deviceInfoData, SpdrpMfg),
                    PnpClass: GetStringProperty(deviceInfoSet, ref deviceInfoData, SpdrpClass),
                    ConfigManagerErrorCode: ReadConfigManagerErrorCode(deviceInfoData.DevInst),
                    HardwareIds: GetMultiStringProperty(deviceInfoSet, ref deviceInfoData, SpdrpHardwareId),
                    CompatibleIds: GetMultiStringProperty(deviceInfoSet, ref deviceInfoData, SpdrpCompatibleIds),
                    DriverInfo: driverInfo));
            }

            return entries;
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(deviceInfoSet);
        }
    }

    private static DriverEntry? ReadDriverInfo(IntPtr deviceInfoSet, ref SpDevInfoData deviceInfoData)
    {
        IntPtr key = SetupDiOpenDevRegKey(
            deviceInfoSet,
            ref deviceInfoData,
            DicsFlagGlobal,
            0,
            DiregDrv,
            KeyRead);

        if (key == InvalidHandleValue || key == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            string? driverVersion = ReadRegistryString(key, "DriverVersion");
            string? rawDriverDate = NormalizeDriverDate(ReadRegistryString(key, "DriverDate"));
            string? providerName = ReadRegistryString(key, "ProviderName");
            string? infName = ReadRegistryString(key, "InfPath");
            bool? isSigned = string.IsNullOrWhiteSpace(infName) ? null : VerifyInfSigned(infName);

            return new DriverEntry(driverVersion, rawDriverDate, providerName, infName, isSigned);
        }
        finally
        {
            _ = RegCloseKey(key);
        }
    }

    private static bool VerifyInfSigned(string infName)
    {
        return SignedInfCache.GetOrAdd(infName, static name =>
        {
            try
            {
                string fullPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    "INF",
                    name);

                if (!File.Exists(fullPath))
                {
                    return false;
                }

                var signerInfo = new SpInfSignerInfo
                {
                    cbSize = (uint)Marshal.SizeOf<SpInfSignerInfo>()
                };

                return SetupVerifyInfFileW(fullPath, IntPtr.Zero, ref signerInfo)
                    && !string.IsNullOrWhiteSpace(signerInfo.DigitalSigner);
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                return false;
            }
        });
    }

    private static uint ReadConfigManagerErrorCode(uint deviceInstance)
    {
        if (CM_Get_DevNode_Status(out uint status, out uint problem, deviceInstance, 0) != 0)
        {
            return 0;
        }

        return (status & DnHasProblem) != 0 ? problem : 0;
    }

    private static string? GetInstanceId(IntPtr deviceInfoSet, ref SpDevInfoData deviceInfoData)
    {
        char[] buffer = new char[1024];
        if (SetupDiGetDeviceInstanceIdW(
                deviceInfoSet,
                ref deviceInfoData,
                buffer,
                (uint)buffer.Length,
                out uint required))
        {
            return ToNullTerminatedString(buffer);
        }

        if (Marshal.GetLastWin32Error() == ErrorInsufficientBuffer && required > 0)
        {
            buffer = new char[required];
            if (SetupDiGetDeviceInstanceIdW(
                    deviceInfoSet,
                    ref deviceInfoData,
                    buffer,
                    (uint)buffer.Length,
                    out _))
            {
                return ToNullTerminatedString(buffer);
            }
        }

        return null;
    }

    private static string ToNullTerminatedString(char[] buffer)
    {
        int length = Array.IndexOf(buffer, '\0');
        if (length < 0)
        {
            length = buffer.Length;
        }

        return new string(buffer, 0, length);
    }

    private static string? GetStringProperty(IntPtr deviceInfoSet, ref SpDevInfoData deviceInfoData, uint property)
    {
        if (!TryGetPropertyBytes(deviceInfoSet, ref deviceInfoData, property, out byte[] buffer) || buffer.Length == 0)
        {
            return null;
        }

        string value = Encoding.Unicode.GetString(buffer).TrimEnd('\0');
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string[] GetMultiStringProperty(IntPtr deviceInfoSet, ref SpDevInfoData deviceInfoData, uint property)
    {
        if (!TryGetPropertyBytes(deviceInfoSet, ref deviceInfoData, property, out byte[] buffer))
        {
            return Array.Empty<string>();
        }

        return ParseMultiString(buffer);
    }

    private static bool TryGetPropertyBytes(
        IntPtr deviceInfoSet,
        ref SpDevInfoData deviceInfoData,
        uint property,
        out byte[] buffer)
    {
        byte[] initial = new byte[1024];
        if (SetupDiGetDeviceRegistryPropertyW(
                deviceInfoSet,
                ref deviceInfoData,
                property,
                out _,
                initial,
                (uint)initial.Length,
                out uint required))
        {
            buffer = TrimBuffer(initial, required);
            return true;
        }

        if (Marshal.GetLastWin32Error() == ErrorInsufficientBuffer && required > 0)
        {
            byte[] retry = new byte[required];
            if (SetupDiGetDeviceRegistryPropertyW(
                    deviceInfoSet,
                    ref deviceInfoData,
                    property,
                    out _,
                    retry,
                    (uint)retry.Length,
                    out required))
            {
                buffer = TrimBuffer(retry, required);
                return true;
            }
        }

        buffer = Array.Empty<byte>();
        return false;
    }

    private static byte[] TrimBuffer(byte[] buffer, uint required)
    {
        int length = required > 0 && required < buffer.Length ? (int)required : buffer.Length;
        return length == buffer.Length ? buffer : buffer[..length];
    }

    private static string? ReadRegistryString(IntPtr key, string valueName)
    {
        uint type;
        uint size = 0;
        int result = RegQueryValueExW(key, valueName, IntPtr.Zero, out type, null, ref size);
        if (result != 0 || size == 0 || (type != RegSz && type != RegExpandSz))
        {
            return null;
        }

        byte[] data = new byte[size];
        result = RegQueryValueExW(key, valueName, IntPtr.Zero, out type, data, ref size);
        if (result != 0)
        {
            return null;
        }

        string value = Encoding.Unicode.GetString(data).TrimEnd('\0');
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevInfoData
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SpInfSignerInfo
    {
        public uint cbSize;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string CatalogFile;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string DigitalSigner;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string DigitalSignerVersion;
    }

    private sealed record DriverEntry(
        string? DriverVersion,
        string? RawDriverDate,
        string? ProviderName,
        string? InfName,
        bool? IsSigned);

    private sealed record DeviceEntry(
        string DeviceId,
        string? Name,
        string? Manufacturer,
        string? PnpClass,
        uint? ConfigManagerErrorCode,
        IReadOnlyList<string> HardwareIds,
        IReadOnlyList<string> CompatibleIds,
        DriverEntry? DriverInfo);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern IntPtr SetupDiGetClassDevsW(
        IntPtr classGuid,
        string? enumerator,
        IntPtr hwndParent,
        uint flags);

    [DllImport("setupapi.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiEnumDeviceInfo(
        IntPtr deviceInfoSet,
        uint memberIndex,
        ref SpDevInfoData deviceInfoData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInstanceIdW(
        IntPtr deviceInfoSet,
        ref SpDevInfoData deviceInfoData,
        [Out] char[]? deviceInstanceId,
        uint deviceInstanceIdSize,
        out uint requiredSize);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceRegistryPropertyW(
        IntPtr deviceInfoSet,
        ref SpDevInfoData deviceInfoData,
        uint property,
        out uint propertyRegDataType,
        [Out] byte[]? propertyBuffer,
        uint propertyBufferSize,
        out uint requiredSize);

    [DllImport("setupapi.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("setupapi.dll", SetLastError = true, ExactSpelling = true)]
    private static extern IntPtr SetupDiOpenDevRegKey(
        IntPtr deviceInfoSet,
        ref SpDevInfoData deviceInfoData,
        uint scope,
        uint hwProfile,
        uint keyType,
        uint samDesired);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupVerifyInfFileW(
        string infName,
        IntPtr altPlatformInfo,
        ref SpInfSignerInfo infSignerInfo);

    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    private static extern uint CM_Get_DevNode_Status(
        out uint status,
        out uint problemNumber,
        uint devInst,
        uint flags);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int RegQueryValueExW(
        IntPtr hKey,
        string valueName,
        IntPtr reserved,
        out uint type,
        [Out] byte[]? data,
        ref uint dataSize);

    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern int RegCloseKey(IntPtr hKey);
}
