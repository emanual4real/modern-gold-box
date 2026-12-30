using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

// temple.pas:CureWounds (CoK 135-185, DKK 47-80) and OVL04.PAS:CureWounds: 1d8, 2d8 + 1 and 3d8 + 3.
public sealed class WoundCureRulesTests
{
    [Theory]
    [InlineData(1, 8)]
    [InlineData(2, 17)]
    [InlineData(3, 27)]
    public void EachCureRollsItsDice(int kind, int most) =>
        Assert.Equal(most, WoundCureRules.Amount(kind, (dice, sides) => dice * sides));
}
