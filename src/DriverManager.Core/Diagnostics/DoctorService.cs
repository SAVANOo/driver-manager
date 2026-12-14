using System.Globalization;
using DriverManager.Core.Hardware;
using DriverManager.Core.Persistence;
using DriverManager.Core.Security;
using DriverManager.Core.System;

namespace DriverManager.Core.Diagnostics;

/// <summary>
/// Executa o diagnóstico completo do ambiente (versão, admin, PnP, banco,
/// fontes, rede, autostart e o próprio binário) sem escrever arquivos nem alterar o banco.
/// </summary>
public sealed class DoctorService
{
    private readonly string _version;
    private readonly IPrivilegeChecker _privilegeChecker;
    private readonly IPnpDataSource _pnpDataSource;
    private readonly IDoctorDatabaseProbe _databaseProbe;
    private readonly IDoctorFontProbe _fontProbe;
    private readonly IDoctorNetworkProbe _networkProbe;
    private readonly IStartupManager _startupManager;
    private readonly IDoctorBinaryProbe _binaryProbe;

    /// <summary>
    /// Initializes a new instance of <see cref="DoctorService"/>.
    /// </summary>
    public DoctorService(
        string version,
        IPrivilegeChecker privilegeChecker,
        IPnpDataSource pnpDataSource,
        IDoctorDatabaseProbe databaseProbe,
        IDoctorFontProbe fontProbe,
        IDoctorNetworkProbe networkProbe,
        IStartupManager startupManager,
        IDoctorBinaryProbe binaryProbe)
    {
        _version = string.IsNullOrWhiteSpace(version) ? throw new ArgumentException("Version cannot be empty.", nameof(version)) : version;
        _privilegeChecker = privilegeChecker ?? throw new ArgumentNullException(nameof(privilegeChecker));
        _pnpDataSource = pnpDataSource ?? throw new ArgumentNullException(nameof(pnpDataSource));
        _databaseProbe = databaseProbe ?? throw new ArgumentNullException(nameof(databaseProbe));
        _fontProbe = fontProbe ?? throw new ArgumentNullException(nameof(fontProbe));
        _networkProbe = networkProbe ?? throw new ArgumentNullException(nameof(networkProbe));
        _startupManager = startupManager ?? throw new ArgumentNullException(nameof(startupManager));
        _binaryProbe = binaryProbe ?? throw new ArgumentNullException(nameof(binaryProbe));
    }

    /// <summary>
    /// Executes the create default operation.
    /// </summary>
    public static DoctorService CreateDefault() =>
        new(
            AppVersion.Value,
            new WindowsPrivilegeChecker(),
            PnpDataSourceSelector.CreateDefault(),
            new ReadOnlyDatabaseProbe(SqliteStateRepository.GetDefaultDatabasePath()),
            new SystemFontDoctorProbe(),
            new HttpNetworkDoctorProbe(),
            new WindowsRegistryStartupManager(),
            new SelfBinaryDoctorProbe());

    /// <summary>
    /// Executes the create report operation asynchronously.
    /// </summary>
    public async Task<DoctorReport> CreateReportAsync(CancellationToken cancellationToken = default)
    {
        bool isAdministrator = SafeAdministrator();
        DoctorCheckResult pnp = SafePnp();
        DoctorDatabaseResult database = await SafeDatabaseAsync(cancellationToken);
        DoctorCheckResult fonts = SafeFonts();
        DoctorCheckResult network = await SafeNetworkAsync(cancellationToken);
        DoctorCheckResult autostart = SafeAutostart();
        DoctorBinaryResult binary = await SafeBinaryAsync(cancellationToken);

        bool healthy = pnp.Status != DoctorStatus.Error
            && database.Status != DoctorStatus.Error
            && fonts.Status != DoctorStatus.Error
            && network.Status != DoctorStatus.Error
            && autostart.Status != DoctorStatus.Error
            && binary.Status != DoctorStatus.Error;

        return new DoctorReport(
            Version: _version,
            IsAdministrator: isAdministrator,
            Pnp: pnp,
            Database: database,
            Fonts: fonts,
            Network: network,
            Autostart: autostart,
            Binary: binary,
            Healthy: healthy);
    }

    private bool SafeAdministrator()
    {
        try
        {
            return _privilegeChecker.IsAdministrator();
        }
        catch (Exception)
        {
            return false;
        }
    }

    private DoctorCheckResult SafePnp()
    {
        try
        {
            IReadOnlyList<RawPnpEntity> entities = _pnpDataSource.ReadEntities();
            IReadOnlyList<RawSignedDriver> drivers = _pnpDataSource.ReadSignedDrivers();
            var details = new Dictionary<string, string>
            {
                ["entities"] = entities.Count.ToString(CultureInfo.InvariantCulture),
                ["signedDrivers"] = drivers.Count.ToString(CultureInfo.InvariantCulture)
            };

            if (_pnpDataSource is FallbackPnpDataSource fallback)
            {
                details["usingFallback"] = fallback.IsUsingFallback ? "true" : "false";
            }

            if (entities.Count == 0)
            {
                return new DoctorCheckResult(DoctorStatus.Warning, "Nenhum dispositivo PnP enumerado.", details);
            }

            return new DoctorCheckResult(
                DoctorStatus.Ok,
                $"PnP operacional: {entities.Count} dispositivos e {drivers.Count} drivers.",
                details);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            return new DoctorCheckResult(
                DoctorStatus.Error,
                $"Falha ao enumerar PnP ({ex.GetType().Name}).",
                new Dictionary<string, string> { ["errorType"] = ex.GetType().Name });
        }
    }

    private async Task<DoctorDatabaseResult> SafeDatabaseAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _databaseProbe.InspectAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            return new DoctorDatabaseResult(
                Exists: false,
                SchemaVersion: null,
                ExpectedSchemaVersion: SqliteSchema.CurrentVersion,
                IntegrityOk: null,
                Status: DoctorStatus.Error,
                Summary: $"Falha ao inspecionar banco ({ex.GetType().Name}).");
        }
    }

    private DoctorCheckResult SafeFonts()
    {
        try
        {
            return _fontProbe.Check();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            return new DoctorCheckResult(
                DoctorStatus.Error,
                $"Falha ao verificar fontes ({ex.GetType().Name}).",
                new Dictionary<string, string> { ["errorType"] = ex.GetType().Name });
        }
    }

    private async Task<DoctorCheckResult> SafeNetworkAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _networkProbe.CheckAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            return new DoctorCheckResult(
                DoctorStatus.Warning,
                $"Falha na verificação de rede ({ex.GetType().Name}).",
                new Dictionary<string, string> { ["errorType"] = ex.GetType().Name });
        }
    }

    private async Task<DoctorBinaryResult> SafeBinaryAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _binaryProbe.InspectAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            return new DoctorBinaryResult(
                Path: string.Empty,
                Sha256: string.Empty,
                AuthenticodeStatus: "Unknown",
                Status: DoctorStatus.Warning,
                Summary: $"Falha ao verificar o próprio binário ({ex.GetType().Name}).");
        }
    }

    private DoctorCheckResult SafeAutostart()
    {
        try
        {
            bool enabled = _startupManager.IsEnabled();
            return new DoctorCheckResult(
                DoctorStatus.Ok,
                enabled ? "Autostart habilitado." : "Autostart desabilitado.",
                new Dictionary<string, string> { ["enabled"] = enabled ? "true" : "false" });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            return new DoctorCheckResult(
                DoctorStatus.Warning,
                $"Falha ao consultar autostart ({ex.GetType().Name}).",
                new Dictionary<string, string> { ["errorType"] = ex.GetType().Name });
        }
    }
}
