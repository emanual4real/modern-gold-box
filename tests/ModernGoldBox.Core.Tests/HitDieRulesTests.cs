using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

// CoK chargen.pas:RollFirstLevelHp, DKK viewchar.pas:AdjustLevelHitPoints and ClassConHpBonus.
public sealed class HitDieRulesTests
{
    [Fact]
    public void TheBetterOfTwoRollsIsKept()
    {
        var rolls = new Queue<int>([7, 3, 2, 9]);

        Assert.Equal(7, HitDieRules.BetterOfTwo(1, 10, (_, _) => rolls.Dequeue()));
        Assert.Equal(9, HitDieRules.BetterOfTwo(1, 10, (_, _) => rolls.Dequeue()));
    }

    [Theory]
    [InlineData(3, false, -2)]
    [InlineData(6, false, -1)]
    [InlineData(14, true, 0)]
    [InlineData(15, false, 1)]
    [InlineData(18, false, 2)]
    [InlineData(17, true, 3)]
    [InlineData(18, true, 4)]
    [InlineData(25, true, 7)]
    [InlineData(2, true, 0)]
    public void OnlyFightingClassesGainAboveSixteen(int constitution, bool fighting, int bonus) =>
        Assert.Equal(bonus, HitDieRules.ConstitutionBonus(constitution, fighting));
}
