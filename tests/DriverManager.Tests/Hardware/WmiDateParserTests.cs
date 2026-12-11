using DriverManager.Core.Hardware;

namespace DriverManager.Tests.Hardware;

public sealed class WmiDateParserTests
{
    [Theory]
    [InlineData("20060621000000.000000-000", 2006, 6, 21)]
    [InlineData("20250915143010.123456-180", 2025, 9, 15)]
    [InlineData("20240101", 2024, 1, 1)]
    public void ParseDateOnly_ValidDmtfDate_ReturnsExpectedDate(
        string raw,
        int expectedYear,
        int expectedMonth,
        int expectedDay)
    {
        DateOnly? result = WmiDateParser.ParseDateOnly(raw);

        Assert.Equal(new DateOnly(expectedYear, expectedMonth, expectedDay), result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("invalid")]
    [InlineData("20251301000000.000000-000")]
    public void ParseDateOnly_NullOrInvalidDate_ReturnsNull(string? raw)
    {
        DateOnly? result = WmiDateParser.ParseDateOnly(raw);

        Assert.Null(result);
    }
}
