using ModernGoldBox.Core.Camp;

namespace ModernGoldBox.Core.Tests;

// The rules of CoK gametime.pas:164-193, 216-251 and DKK gametime.pas:144-174, 197-232 (the same in both, docs/dev/krynn/dkk/compare/gametime.md).
public sealed class RestTimeRulesTests
{
    private static ushort[] Rest(params ushort[] values)
    {
        var rest = new ushort[RestTimeRules.Components];
        values.CopyTo(rest, 0);
        return rest;
    }

    [Fact]
    public void NormalizeCarriesEachUnitIntoTheNext()
    {
        // Component 0 is unused; 12 minutes (limit 10), 7 ten-minutes (limit 6), 25 hours (limit 24).
        // 12 min = 2 and a carry; 8 ten-minutes = 2 and a carry; 26 hours = 2 and a carry: 1 day, 2:22.
        var rest = Rest(0, 12, 7, 25);
        RestTimeRules.Normalize(rest);
        Assert.Equal([0, 2, 2, 2, 1, 0, 0], rest.Select(v => (int)v));
    }

    [Fact]
    public void NormalizeFoldsMonthsIntoDaysAndCapsThemAtNinetyNine()
    {
        var rest = Rest(0, 0, 0, 0, 10, 4); // 4 months = 120 days
        RestTimeRules.Normalize(rest);
        Assert.Equal((99, 0), (rest[RestTimeRules.Days], rest[RestTimeRules.Months]));
    }

    [Fact]
    public void NormalizeCountsTheCarriesOutOfTheHours()
    {
        var rest = Rest(0, 0, 0, 24 + 24);
        var carried = 0;
        RestTimeRules.Normalize(rest, () => carried++);
        Assert.Equal(1, carried);
        Assert.Equal(24, rest[RestTimeRules.Hours]);
        Assert.Equal(1, rest[RestTimeRules.Days]);
    }

    [Fact]
    public void DecrementBorrowsFromTheLargerUnits()
    {
        var rest = Rest(0, 0, 0, 0, 1); // one day
        RestTimeRules.Decrement(rest, 5, RestTimeRules.Minutes); // five minutes
        Assert.Equal([0, 5, 5, 23, 0, 0, 0], rest.Select(v => (int)v)); // 23:55 left
    }

    [Fact]
    public void DecrementWithNothingToBorrowClearsTheRestTime()
    {
        var rest = Rest(0, 0, 0, 1);
        RestTimeRules.Decrement(rest, 2, RestTimeRules.Days);
        Assert.All(rest, v => Assert.Equal(0, v));
    }

    [Fact]
    public void DecrementDoesNothingWhenNoTimeIsLeft()
    {
        var rest = Rest(0, 0, 0, 0, 0, 3);
        RestTimeRules.Decrement(rest, 1, RestTimeRules.Hours);
        Assert.Equal(3, rest[RestTimeRules.Months]);
    }

    [Theory]
    [InlineData(5, "05")]
    [InlineData(42, "42")]
    [InlineData(100, "10")]
    [InlineData(261, "05")] // the value is a byte (261 = 5)
    public void TwoDigitStrPadsAndKeepsTheFirstTwo(ushort value, string expected) =>
        Assert.Equal(expected, RestTimeRules.TwoDigitStr(value));
}
