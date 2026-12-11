using DriverManager.Core.Catalog;
using DriverManager.Core.Models;
using DriverManager.Core.System;

namespace DriverManager.Tests.Catalog;

public sealed class WingetGameRuntimeProviderTests
{
    [Fact]
    public async Task SearchAsync_IdentifiesMissingAndUpdatableRuntimes()
    {
        const string sampleOutput = """
            Nome                                              ID                               Versão       Disponível  Origem
            ----------------------------------------------------------------------------------------------------------------
            Microsoft Visual C++ 2015-2022 Redistributable   Microsoft.VCRedist.2015+.x64     14.40.33810  14.42.34433 winget
            Microsoft Visual C++ 2015-2022 Redistributable   Microsoft.VCRedist.2015+.x86     14.42.34433              winget
            Microsoft Windows Desktop Runtime - 8.0.10       Microsoft.DotNet.DesktopRuntime.8 8.0.10                  winget
            """;

        var runner = new FakeProcessRunner(new ProcessExecutionResult(0, sampleOutput, string.Empty));
        var provider = new WingetGameRuntimeProvider(runner, () => "winget.exe");

        IReadOnlyList<DriverPackage> packages = await provider.SearchAsync([]);

        // x64 has upgrade available; x86 and DesktopRuntime.8 are up to date; DirectX, DesktopRuntime.9 and PhysX are missing
        Assert.Contains(packages, p => p.PackageId == "winget:Microsoft.VCRedist.2015+.x64" && p.Version == "14.42.34433" && !p.IsOptional);
        Assert.DoesNotContain(packages, p => p.PackageId == "winget:Microsoft.VCRedist.2015+.x86");
        Assert.DoesNotContain(packages, p => p.PackageId == "winget:Microsoft.DotNet.DesktopRuntime.8");
        Assert.Contains(packages, p => p.PackageId == "winget:Microsoft.DirectX" && !p.IsOptional);
        Assert.Contains(packages, p => p.PackageId == "winget:Nvidia.PhysX" && p.IsOptional);
    }

    [Fact]
    public async Task SearchAsync_WhenWingetMissing_ReturnsEmpty()
    {
        var runner = new FakeProcessRunner(new ProcessExecutionResult(1, "", "not found"));
        var provider = new WingetGameRuntimeProvider(runner, () => null);

        IReadOnlyList<DriverPackage> packages = await provider.SearchAsync([]);
        Assert.Empty(packages);
    }

    private sealed class FakeProcessRunner(ProcessExecutionResult result) : IProcessRunner
    {
        public Task<ProcessExecutionResult> RunAsync(
            string fileName,
            string arguments,
            CancellationToken cancellationToken = default,
            TimeSpan? timeout = null) => Task.FromResult(result);
    }
}
