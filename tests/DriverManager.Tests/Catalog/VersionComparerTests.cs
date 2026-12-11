using DriverManager.Core.Catalog;

namespace DriverManager.Tests.Catalog;

public sealed class VersionComparerTests
{
    [Theory]
    [InlineData("32.0.16.2140", "32.0.15.7200", 1)]
    [InlineData("10.0.26100.1", "10.0.26100.1", 0)]
    [InlineData("1.2.3", "1.2.3.4", -1)]
    [InlineData("2.0", "10.0", -1)]
    public void CompareVersions_ComparesNumerically(string left, string right, int expectedSign)
    {
        int result = Math.Sign(VersionComparer.CompareVersions(left, right));
        Assert.Equal(expectedSign, result);
    }

    [Fact]
    public void IsNewer_FallsBackToReleaseDateWhenVersionsEqual()
    {
        bool newer = VersionComparer.IsNewer(
            candidateVersion: "1.0.0.0",
            candidateDate: new DateOnly(2026, 5, 1),
            installedVersion: "1.0.0.0",
            installedDate: new DateOnly(2025, 1, 1));

        Assert.True(newer);
    }
}
