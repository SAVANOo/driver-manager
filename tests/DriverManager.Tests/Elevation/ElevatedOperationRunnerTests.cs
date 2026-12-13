using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using DriverManager.Core.Elevation;
using DriverManager.Core.Models;
using DriverManager.Core.Security;

namespace DriverManager.Tests.Elevation;

public sealed class ElevatedOperationRunnerTests
{
    [Fact]
    public void ElevationArguments_ParsesSwitchWithPaths()
    {
        bool parsed = ElevationArguments.TryParse(
            ["--minimized", "--elevated-run", @"C:\tmp\req.json", @"C:\tmp\res.json"],
            out string requestPath,
            out string resultPath);

        Assert.True(parsed);
        Assert.Equal(@"C:\tmp\req.json", requestPath);
        Assert.Equal(@"C:\tmp\res.json", resultPath);
    }

    [Fact]
    public void ElevationArguments_RejectsIncompleteArgs()
    {
        string[][] cases =
        [
            [],
            ["--elevated-run"],
            ["--elevated-run", "only-request"]
        ];

        foreach (string[] args in cases)
        {
            Assert.False(ElevationArguments.TryParse(args, out _, out _));
        }
    }

    [Fact]
    public void ElevationRequest_RoundTripsCandidateJson()
    {
        DriverCandidate candidate = CreateCandidate();
        var request = new ElevatedOperationRequest(
            ElevatedOperationKind.ApplyCandidate,
            DryRun: false,
            CreateRestorePoint: true,
            CandidateJson: JsonSerializer.Serialize(candidate, ElevationJson.Options));

        string json = ElevationJson.SerializeRequest(request);
        ElevatedOperationRequest? parsed = ElevationJson.DeserializeRequest(json);

        Assert.NotNull(parsed);
        Assert.Equal(ElevatedOperationKind.ApplyCandidate, parsed!.Kind);
        Assert.True(parsed.CreateRestorePoint);

        DriverCandidate? parsedCandidate = JsonSerializer.Deserialize<DriverCandidate>(parsed.CandidateJson!, ElevationJson.Options);
        Assert.NotNull(parsedCandidate);
        Assert.Equal(candidate.Package.PackageId, parsedCandidate!.Package.PackageId);
        Assert.Equal(candidate.Package.Source, parsedCandidate.Package.Source);
        Assert.Equal(candidate.InventoryItem!.Device.DeviceId, parsedCandidate.InventoryItem!.Device.DeviceId);
        Assert.Equal(candidate.InventoryItem.InstalledDriver!.DriverDate, parsedCandidate.InventoryItem.InstalledDriver!.DriverDate);
    }

    [Fact]
    public async Task RunAsync_WhenAdmin_ExecutesInProcessWithoutLaunching()
    {
        var executor = new FakeExecutor(new ElevationResult(true, false, 7, "ok"));
        var launcher = new FakeLauncher((_, _) => throw new InvalidOperationException("não deveria elevar"));
        var runner = new ElevatedOperationRunner(executor, new FakePrivilegeChecker(true), launcher);

        ElevationResult result = await runner.RunAsync(new ElevatedOperationRequest(ElevatedOperationKind.BackupAll));

        Assert.True(result.Succeeded);
        Assert.Equal(7, result.HistoryId);
        Assert.Single(executor.Requests);
        Assert.Equal(0, launcher.Invocations);
    }

    [Fact]
    public async Task RunAsync_WhenNotAdmin_LaunchesElevatedAndReadsResult()
    {
        var executor = new FakeExecutor(new ElevationResult(true, false, 42, "elevado"));
        string? observedRequestJson = null;

        var launcher = new FakeLauncher((startInfo, _) =>
        {
            (string requestPath, string resultPath) = ExtractPaths(startInfo);
            observedRequestJson = File.ReadAllText(requestPath);
            File.WriteAllText(resultPath, ElevationJson.SerializeResult(new ElevationResult(true, true, 99, "resultado elevado")));
            return 0;
        });

        var runner = new ElevatedOperationRunner(executor, new FakePrivilegeChecker(false), launcher);

        ElevationResult result = await runner.RunAsync(new ElevatedOperationRequest(ElevatedOperationKind.BackupAll, CreateRestorePoint: false));

        Assert.True(result.Succeeded);
        Assert.True(result.RebootRequired);
        Assert.Equal(99, result.HistoryId);
        Assert.Equal("resultado elevado", result.Message);
        Assert.Equal("runas", launcher.LastStartInfo!.Verb);
        Assert.Contains(ElevationArguments.Switch, launcher.LastStartInfo.Arguments, StringComparison.Ordinal);
        Assert.Empty(executor.Requests);
        Assert.NotNull(observedRequestJson);
        Assert.Equal(ElevatedOperationKind.BackupAll, ElevationJson.DeserializeRequest(observedRequestJson!)!.Kind);
    }

    [Fact]
    public async Task RunAsync_WhenUserCancelsUac_ReturnsFriendlyFailure()
    {
        var launcher = new FakeLauncher((_, _) => throw new Win32Exception(1223));
        var runner = new ElevatedOperationRunner(
            new FakeExecutor(new ElevationResult(true, false, null, "ok")),
            new FakePrivilegeChecker(false),
            launcher);

        ElevationResult result = await runner.RunAsync(new ElevatedOperationRequest(ElevatedOperationKind.BackupAll));

        Assert.False(result.Succeeded);
        Assert.Contains("UAC", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RunAsync_WhenElevatedProcessDoesNotWriteResult_ReturnsFailure()
    {
        var launcher = new FakeLauncher((_, _) => 1);
        var runner = new ElevatedOperationRunner(
            new FakeExecutor(new ElevationResult(true, false, null, "ok")),
            new FakePrivilegeChecker(false),
            launcher);

        ElevationResult result = await runner.RunAsync(new ElevatedOperationRequest(ElevatedOperationKind.BackupAll));

        Assert.False(result.Succeeded);
        Assert.Contains("não retornou resultado", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static (string RequestPath, string ResultPath) ExtractPaths(ProcessStartInfo startInfo)
    {
        string arguments = startInfo.Arguments;
        string[] parts = arguments.Split('"', StringSplitOptions.RemoveEmptyEntries);
        string requestPath = parts[1];
        string resultPath = parts[3];
        return (requestPath, resultPath);
    }

    private static DriverCandidate CreateCandidate()
    {
        var device = new Device(
            @"PCI\VEN_10DE&DEV_28E1",
            "NVIDIA RTX 4050",
            "NVIDIA",
            "Display",
            [@"PCI\VEN_10DE&DEV_28E1"],
            [],
            DeviceStatus.Ok,
            0);
        var installed = new InstalledDriver("32.0.15.7200", new DateOnly(2025, 1, 1), "NVIDIA", "oem23.inf", true);
        var item = new DeviceInventoryItem(device, installed);
        var package = new DriverPackage(
            "muc:123",
            ProviderSource.MicrosoftUpdateCatalog,
            "NVIDIA Display",
            "NVIDIA",
            [@"PCI\VEN_10DE&DEV_28E1"],
            "32.0.16.2140",
            new DateOnly(2026, 11, 21),
            "https://catalog.update.microsoft.com/driver.cab",
            null,
            SignatureStatus.Valid,
            true);

        return new DriverCandidate(item, package, UpdateClassification.Outdated, 500, "Hardware ID");
    }

    private sealed class FakePrivilegeChecker(bool isAdmin) : IPrivilegeChecker
    {
        public bool IsAdministrator() => isAdmin;
    }

    private sealed class FakeExecutor(ElevationResult result) : IElevatedOperationExecutor
    {
        public List<ElevatedOperationRequest> Requests { get; } = [];

        public Task<ElevationResult> ExecuteAsync(ElevatedOperationRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(result);
        }
    }

    private sealed class FakeLauncher(Func<ProcessStartInfo, TimeSpan, int> handler) : IElevatedProcessLauncher
    {
        public int Invocations { get; private set; }

        public ProcessStartInfo? LastStartInfo { get; private set; }

        public int RunElevatedAndWait(ProcessStartInfo startInfo, TimeSpan timeout)
        {
            Invocations++;
            LastStartInfo = startInfo;
            return handler(startInfo, timeout);
        }
    }
}
