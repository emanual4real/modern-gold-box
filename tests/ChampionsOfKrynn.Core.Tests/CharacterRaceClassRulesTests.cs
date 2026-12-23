using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterRaceClassRulesTests
{
    [Theory]
    [InlineData(Race.SilvanestiElf, 9)]
    [InlineData(Race.QualinestiElf, 13)]
    [InlineData(Race.HalfElf, 14)]
    [InlineData(Race.MountainDwarf, 6)]
    [InlineData(Race.HillDwarf, 8)]
    [InlineData(Race.Kender, 8)]
    [InlineData(Race.Human, 6)]
    public void ExposesPascalRaceClassCounts(
        Race race,
        int expected)
    {
        var choices = CharacterRaceClassRules.For(race);

        Assert.Equal(expected, choices.Count);
        Assert.All(
            choices,
            characterClass =>
                Assert.True(
                    CharacterRaceClassRules.IsAllowed(
                        race,
                        characterClass)));
    }

    [Fact]
    public void RejectsMonsterAndDisallowedPairs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CharacterRaceClassRules.For(Race.Monster));
        Assert.False(
            CharacterRaceClassRules.IsAllowed(
                Race.MountainDwarf,
                CharacterClass.Mage));
    }
}
