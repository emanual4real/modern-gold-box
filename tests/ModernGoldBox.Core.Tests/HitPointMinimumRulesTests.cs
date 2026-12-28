using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

// chargen.pas:HpMinimum (DKK 1613-1650).
public sealed class HitPointMinimumRulesTests
{
    [Theory]
    [InlineData(2, 1, 2, 4)]
    [InlineData(5, 2, 0, 2)]
    [InlineData(3, 1, -1, 2)]
    [InlineData(2, 1, -2, 1)]
    [InlineData(1, 1, -2, 1)]
    [InlineData(0, 0, 0, 1)]
    public void TheDiceAndTheAdjustmentAreSharedOverTheClasses(int dice, int classes, int adjustment, int expected) =>
        Assert.Equal(expected, HitPointMinimumRules.Minimum(dice, classes, adjustment));
}
