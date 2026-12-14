using DriverManager.Cli.Commands;
using DriverManager.Core.Diagnostics;
using DriverManager.Core.Hardware;
using DriverManager.Core.Security;
using DriverManager.Core.System;

namespace DriverManager.Tests.Diagnostics;

public sealed class DoctorServiceTests
{
    [Fact]
    public async Task CreateReport_WithHealthyFakes_ReturnsAllChecksHealthy()
    {
        DoctorService service = CreateService();

        DoctorReport report = await service.CreateReportAsync();

        Assert.True(report.Healthy);
        Assert.Equal("1.2.3", report.Version);
        Assert.True(report.IsAdministrator);
        Assert.Equal(DoctorStatus.Ok, report.Pnp.Status);
        Assert.Equal(DoctorStatus.Ok, report.Database.Status);
        Assert.Equal(2, report.Database.SchemaVersion);
        Assert.True(report.Database.IntegrityOk);
        Assert.Equal(DoctorStatus.Ok, report.Fonts.Status);
        Assert.Equal(DoctorStatus.Ok, report.Network.Status);
        Assert.Equal(DoctorStatus.Ok, report.Autostart.Status);
        Assert.Equal(DoctorStatus.Ok, report.Binary.Status);
        Assert.Equal("abc123", report.Binary.Sha256);
        Assert.Equal("Valid", report.Binary.AuthenticodeStatus);
    }

    [Fact]
    public async Task CreateReport_WithProbeFailures_IsolatesErrorsAndMarksUnhealthy()
    {
        DoctorService service = new(
            "0.5.0",
            new FakePrivilegeChecker(false),
            new ThrowingPnpDataSource(),
            new FakeDatabaseProbe(new DoctorDatabaseResult(true, 2, 2, false, DoctorStatus.Error, "corrompido")),
            new FakeFontProbe(new DoctorCheckResult(DoctorStatus.Warning, "fonte ausente")),
            new FakeNetworkProbe(new DoctorCheckResult(DoctorStatus.Warning, "offline")),
            new FakeStartupManager(true),
            new FakeBinaryProbe(new DoctorBinaryResult("x.exe", "abc123", "Valid", DoctorStatus.Ok, "ok")));

        DoctorReport report = await service.CreateReportAsync();

        Assert.False(report.Healthy);
        Assert.False(report.IsAdministrator);
        Assert.Equal(DoctorStatus.Error, report.Pnp.Status);
        Assert.Equal(DoctorStatus.Error, report.Database.Status);
        Assert.Equal(DoctorStatus.Warning, report.Fonts.Status);
        Assert.Equal(DoctorStatus.Warning, report.Network.Status);
        Assert.Equal(DoctorStatus.Ok, report.Autostart.Status);
        Assert.Equal(DoctorStatus.Ok, report.Binary.Status);
    }

    [Fact]
    public async Task CreateReport_WithInvalidBinarySignature_IsolatesErrorAndMarksUnhealthy()
    {
        DoctorService service = new(
            "0.5.0",
            new FakePrivilegeChecker(true),
            new FakePnpDataSource(5),
            new FakeDatabaseProbe(new DoctorDatabaseResult(true, 2, 2, true, DoctorStatus.Ok, "ok")),
            new FakeFontProbe(new DoctorCheckResult(DoctorStatus.Ok, "ok")),
            new FakeNetworkProbe(new DoctorCheckResult(DoctorStatus.Ok, "ok")),
            new FakeStartupManager(true),
            new FakeBinaryProbe(new DoctorBinaryResult("x.exe", "deadbeef", "Invalid", DoctorStatus.Error, "bad")));

        DoctorReport report = await service.CreateReportAsync();

        Assert.False(report.Healthy);
        Assert.Equal(DoctorStatus.Error, report.Binary.Status);
        Assert.Equal("Invalid", report.Binary.AuthenticodeStatus);
        Assert.Equal("deadbeef", report.Binary.Sha256);
    }

    [Fact]
    public async Task CreateReport_WithThrowingBinaryProbe_IsolatesAsWarning()
    {
        DoctorService service = new(
            "0.5.0",
            new FakePrivilegeChecker(true),
            new FakePnpDataSource(5),
            new FakeDatabaseProbe(new DoctorDatabaseResult(true, 2, 2, true, DoctorStatus.Ok, "ok")),
            new FakeFontProbe(new DoctorCheckResult(DoctorStatus.Ok, "ok")),
            new FakeNetworkProbe(new DoctorCheckResult(DoctorStatus.Ok, "ok")),
            new FakeStartupManager(true),
            new ThrowingBinaryProbe());

        DoctorReport report = await service.CreateReportAsync();

        Assert.True(report.Healthy);
        Assert.Equal(DoctorStatus.Warning, report.Binary.Status);
        Assert.Contains("InvalidOperationException", report.Binary.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DoctorCommand_WithJson_EmitsSerializedReport()
    {
        DoctorService service = CreateService();
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await DoctorCommand.RunAsync(["--json"], service, output, error);

        Assert.Equal(0, exitCode);
        Assert.Equal(string.Empty, error.ToString());
        string json = output.ToString();
        Assert.Contains("\"version\": \"1.2.3\"", json, StringComparison.Ordinal);
        Assert.Contains("\"isAdministrator\": true", json, StringComparison.Ordinal);
        Assert.Contains("\"schemaVersion\": 2", json, StringComparison.Ordinal);
        Assert.Contains("\"integrityOk\": true", json, StringComparison.Ordinal);
        Assert.Contains("\"pnp\"", json, StringComparison.Ordinal);
        Assert.Contains("\"fonts\"", json, StringComparison.Ordinal);
        Assert.Contains("\"network\"", json, StringComparison.Ordinal);
        Assert.Contains("\"autostart\"", json, StringComparison.Ordinal);
        Assert.Contains("\"binary\"", json, StringComparison.Ordinal);
        Assert.Contains("\"sha256\": \"abc123\"", json, StringComparison.Ordinal);
        Assert.Contains("\"authenticodeStatus\": \"Valid\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DoctorCommand_WithBinary_ReportsHashAndAuthenticodeInHumanOutput()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await DoctorCommand.RunAsync([], CreateService(), output, error);

        Assert.Equal(0, exitCode);
        string text = output.ToString();
        Assert.Contains("sha256=abc123", text, StringComparison.Ordinal);
        Assert.Contains("authenticode=Valid", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DoctorCommand_WithUnhealthyReport_ReturnsOne()
    {
        DoctorService service = new(
            "0.5.0",
            new FakePrivilegeChecker(false),
            new ThrowingPnpDataSource(),
            new FakeDatabaseProbe(new DoctorDatabaseResult(false, null, 2, null, DoctorStatus.Warning, "ausente")),
            new FakeFontProbe(new DoctorCheckResult(DoctorStatus.Ok, "ok")),
            new FakeNetworkProbe(new DoctorCheckResult(DoctorStatus.Ok, "ok")),
            new FakeStartupManager(false),
            new FakeBinaryProbe(new DoctorBinaryResult("x.exe", "abc123", "Valid", DoctorStatus.Ok, "ok")));
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await DoctorCommand.RunAsync([], service, output, error);

        Assert.Equal(1, exitCode);
        Assert.Contains("Resultado: FALHA", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DoctorCommand_WithUnknownOption_ReturnsOne()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await DoctorCommand.RunAsync(["--nope"], CreateService(), output, error);

        Assert.Equal(1, exitCode);
        Assert.Contains("--nope", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DoctorCommand_WithHelp_ReturnsZero()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exitCode = await DoctorCommand.RunAsync(["--help"], CreateService(), output, error);

        Assert.Equal(0, exitCode);
        Assert.Contains("somente leitura", output.ToString(), StringComparison.Ordinal);
    }

    private static DoctorService CreateService() =>
        new(
            "1.2.3",
            new FakePrivilegeChecker(true),
            new FakePnpDataSource(5),
            new FakeDatabaseProbe(new DoctorDatabaseResult(true, 2, 2, true, DoctorStatus.Ok, "ok")),
            new FakeFontProbe(new DoctorCheckResult(DoctorStatus.Ok, "ok")),
            new FakeNetworkProbe(new DoctorCheckResult(DoctorStatus.Ok, "ok")),
            new FakeStartupManager(true),
            new FakeBinaryProbe(new DoctorBinaryResult("x.exe", "abc123", "Valid", DoctorStatus.Ok, "ok")));

    private sealed class FakePrivilegeChecker(bool isAdmin) : IPrivilegeChecker
    {
        public bool IsAdministrator() => isAdmin;
    }

    private sealed class FakePnpDataSource(int entityCount) : IPnpDataSource
    {
        public IReadOnlyList<RawPnpEntity> ReadEntities() =>
            Enumerable.Range(0, entityCount)
                .Select(i => new RawPnpEntity($"PCI\\DEV_{i}", "Dev", "Vendor", "System", 0, [], []))
                .ToList();

        public IReadOnlyList<RawSignedDriver> ReadSignedDrivers() =>
            [new RawSignedDriver("PCI\\DEV_0", "1.0", null, "Vendor", "oem.inf", true)];
    }

    private sealed class ThrowingPnpDataSource : IPnpDataSource
    {
        public IReadOnlyList<RawPnpEntity> ReadEntities() =>
            throw new InvalidOperationException("pnp failed");

        public IReadOnlyList<RawSignedDriver> ReadSignedDrivers() =>
            throw new InvalidOperationException("pnp failed");
    }

    private sealed class FakeDatabaseProbe(DoctorDatabaseResult result) : IDoctorDatabaseProbe
    {
        public Task<DoctorDatabaseResult> InspectAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(result);
    }

    private sealed class FakeFontProbe(DoctorCheckResult result) : IDoctorFontProbe
    {
        public DoctorCheckResult Check() => result;
    }

    private sealed class FakeNetworkProbe(DoctorCheckResult result) : IDoctorNetworkProbe
    {
        public Task<DoctorCheckResult> CheckAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(result);
    }

    private sealed class FakeBinaryProbe(DoctorBinaryResult result) : IDoctorBinaryProbe
    {
        public Task<DoctorBinaryResult> InspectAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(result);
    }

    private sealed class ThrowingBinaryProbe : IDoctorBinaryProbe
    {
        public Task<DoctorBinaryResult> InspectAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("binary failed");
    }

    private sealed class FakeStartupManager(bool enabled) : IStartupManager
    {
        public bool IsEnabled() => enabled;

        public void SetEnabled(bool value, string? executablePath = null) =>
            throw new InvalidOperationException("doctor não deve alterar autostart");
    }
}
