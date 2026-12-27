using ModernGoldBox.Core.Combat;
using Xunit;

namespace ModernGoldBox.Core.Tests;

// cbtacts.pas RecalcAttacksLeft and AttacksFromRate: CoK 556-606, DKK 565-609.
public sealed class AttackRateRulesTests
{
    // roundNumber is 0 in the first round, so a rate of 3 gives 1 attack in it and 2 in the second.
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(1, 1, 1)]
    [InlineData(2, 0, 1)]
    [InlineData(2, 1, 1)]
    [InlineData(3, 0, 1)]
    [InlineData(3, 1, 2)]
    [InlineData(3, 2, 1)]
    [InlineData(255, 0, 127)]
    [InlineData(255, 1, 0)] // Inc wraps the byte to 0
    public void AnOddRoundNumberRoundsHalfAnAttackUp(int rate, int round, int expected) =>
        Assert.Equal(expected, AttackRateRules.AttacksFromRate((byte)rate, round));

    [Theory]
    [InlineData(null, 3)]
    [InlineData(1, 1)]
    [InlineData(20, 3)]
    [InlineData(0, 3)] // the source limits the shots only when the quantity is above 0
    public void AmmunitionLimitsTheAttacks(int? ammunition, int expected) =>
        Assert.Equal(expected, AttackRateRules.AttacksLeft(6, 0, (byte?)ammunition, attacked: false, previous: 0));

    [Theory]
    [InlineData(false, 1, 3)]
    [InlineData(true, 1, 1)]
    [InlineData(true, 5, 3)]
    public void ACreatureThatHasAttackedNeverGainsAttacks(bool attacked, int previous, int expected) =>
        Assert.Equal(expected, AttackRateRules.AttacksLeft(6, 0, null, attacked, (byte)previous));
}
