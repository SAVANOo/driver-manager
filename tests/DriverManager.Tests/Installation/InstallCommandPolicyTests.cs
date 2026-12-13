using DriverManager.Core.Installation;

namespace DriverManager.Tests.Installation;

public sealed class InstallCommandPolicyTests
{
    [Fact]
    public void TryValidate_AcceptsCuratedWingetCommand()
    {
        const string command = "winget.exe install --id Microsoft.VCRedist.2015+.x64 --exact --silent --accept-package-agreements --accept-source-agreements";

        Assert.True(InstallCommandPolicy.TryValidate(command, out string? reason), reason);
    }

    [Fact]
    public void TryValidate_AcceptsUpgradeVerb()
    {
        Assert.True(InstallCommandPolicy.TryValidate(
            "winget.exe upgrade --id Nvidia.PhysX --exact --silent",
            out _));
    }

    [Theory]
    [InlineData("powershell.exe -Command Remove-Item -Recurse C:\\Windows")]
    [InlineData("winget.exe install --id Microsoft.DirectX & calc.exe")]
    [InlineData("cmd.exe /c dir")]
    [InlineData("winget.exe install --id Microsoft.DirectX > out.txt")]
    [InlineData("winget.exe install --id Microsoft.DirectX; whoami")]
    [InlineData("winget.exe source add --name x --arg y")]
    [InlineData("winget.exe install --id Microsoft.DirectX --source msstore")]
    [InlineData("winget.exe install --id Microsoft.DirectX positional")]
    [InlineData("winget.exe install")]
    public void TryValidate_RejectsNonAllowlistedCommands(string command)
    {
        Assert.False(InstallCommandPolicy.TryValidate(command, out string? reason));
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryValidate_RejectsEmptyCommand(string? command)
    {
        Assert.False(InstallCommandPolicy.TryValidate(command, out _));
    }

    [Theory]
    [InlineData("bad id!")]
    [InlineData("-leading-dash")]
    [InlineData("id with space")]
    public void TryValidate_RejectsInvalidPackageId(string packageId)
    {
        Assert.False(InstallCommandPolicy.TryValidate($"winget.exe install --id {packageId}", out _));
    }
}
