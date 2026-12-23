using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class StartingAgeRulesTests
{
    [Fact]
    public void RollsExactRaceClassEntry()
    {
        var age = StartingAgeRules.Calculate(
            Race.Kender,
            CharacterClass.Fighter,
            new SequenceRandom(1, 2, 3));

        Assert.Equal(28, age);
    }

    [Fact]
    public void MulticlassUsesMaximumWithoutRolling()
    {
        var random = new SequenceRandom();

        Assert.Equal(
            58,
            StartingAgeRules.Calculate(
                Race.HalfElf,
                CharacterClass.ClericFighter,
                random));
        Assert.Equal(
            58,
            StartingAgeRules.Calculate(
                Race.HalfElf,
                CharacterClass.FighterMage,
                random));
        Assert.Equal(
            34,
            StartingAgeRules.Calculate(
                Race.HalfElf,
                CharacterClass.FighterThief,
                random));
    }

    [Fact]
    public void RejectsUnsupportedMonsterAge()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StartingAgeRules.Calculate(
                Race.Monster,
                CharacterClass.Fighter,
                new SequenceRandom()));
    }

    private sealed class SequenceRandom(
        params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Assert.InRange(
                values[index],
                minimumInclusive,
                maximumInclusive);
            return values[index++];
        }
    }
}
