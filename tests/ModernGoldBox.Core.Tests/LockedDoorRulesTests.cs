using ModernGoldBox.Core.Exploration;

namespace ModernGoldBox.Core.Tests;

// Expectations come from CoK explore.pas:BashDoor and PickLock (100-150 and 480-520).
public sealed class LockedDoorRulesTests
{
    private sealed class Dice(int result) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => result;
    }

    [Theory]
    [InlineData(10, 0, 2, true)]
    [InlineData(10, 0, 3, false)]
    [InlineData(18, 50, 3, true)]
    [InlineData(18, 51, 4, true)]
    [InlineData(19, 0, 7, true)]
    [InlineData(19, 0, 8, false)]
    public void APlainDoorGivesWayByStrength(int strength, int exceptional, int roll, bool opens)
    {
        var attempt = LockedDoorRules.Bash([((byte)strength, (byte)exceptional)], held: false, new Dice(roll));

        Assert.Equal(opens ? 0 : (int?)null, attempt.Opener);
        Assert.False(attempt.ClearsBash);
    }

    [Fact]
    public void AMemberTooWeakForAHeldDoorEndsBashAndTheNextOneStillTries()
    {
        var attempt = LockedDoorRules.Bash([(17, 0), (19, 0)], held: true, new Dice(3));

        Assert.Equal((1, true), (attempt.Opener, attempt.ClearsBash));
        Assert.Equal([3], attempt.Rolls);
    }

    [Fact]
    public void StrengthTwentyFiveNeedsNoRoll()
    {
        var attempt = LockedDoorRules.Bash([(25, 0)], held: true, new Dice(6));

        Assert.Equal(0, attempt.Opener);
        Assert.Empty(attempt.Rolls);
    }

    [Fact]
    public void TheFirstMemberUpWhoRollsUnderTheSkillPicksTheLock()
    {
        var attempt = LockedDoorRules.Pick([(20, true), (60, false), (50, true)], new Dice(50));

        Assert.Equal(2, attempt.Opener);
        Assert.Equal([50, 50, 50], attempt.Rolls);
    }
}
