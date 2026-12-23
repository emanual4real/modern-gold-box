using Krynn.Core.Moons;

namespace Krynn.Core.Tests;

public sealed class RobeRulesTests
{
    [Theory]
    [InlineData(1, 0x20, true)]
    [InlineData(1, 0x10, false)]
    [InlineData(2, 0x10, true)]
    [InlineData(2, 0x20, false)]
    [InlineData(3, 0x30, false)]
    [InlineData(0, 0x30, false)]
    [InlineData(1, 0x00, false)]
    public void ScrollsAreMarkedForTheWhiteAndRedOrdersOnly(byte order, byte mask, bool suits)
        => Assert.Equal(suits, RobeRules.ScrollSuits(order, mask));

    [Theory]
    [InlineData(0, 8)]
    [InlineData(1, 7)]
    [InlineData(2, 8)]
    [InlineData(3, 8)]
    public void WhiteRobesUseProgressionRowSevenAndOthersEight(byte order, byte row)
        => Assert.Equal(row, RobeRules.MageProgressionRow(order));

    [Theory]
    [InlineData(0, 9, -1)]
    [InlineData(1, 9, 0)]
    [InlineData(2, 5, 0)]
    [InlineData(2, 6, 1)]
    [InlineData(3, 9, 0)]
    public void MoonPhaseAdjustsTheCasterLevel(byte phase, int mageLevel, int adjustment)
        => Assert.Equal(adjustment, RobeRules.CasterLevelAdjustment(phase, mageLevel));
}
