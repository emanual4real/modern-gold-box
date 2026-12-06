using ModernGoldBox.Engine;

namespace ModernGoldBox.Engine.Tests;

public sealed class DiceRollerTests
{
    [Fact]
    public void RollsWrapToByteAndDamageRecordsInputs()
    {
        var roller =
            new DiceRoller(new MaximumRandom());

        Assert.Equal(0, roller.Roll(64, 4));
        Assert.Equal(0, roller.RollDamage(64, 4));
        Assert.Equal(64, roller.LastDamageDice);
        Assert.Equal(4, roller.LastDamageSides);
    }

    [Fact]
    public void ZeroDiceReturnsZero()
    {
        var roller =
            new DiceRoller(new MaximumRandom());

        Assert.Equal(0, roller.Roll(0, 0));
    }

    private sealed class MaximumRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            maximumInclusive;
    }
}
