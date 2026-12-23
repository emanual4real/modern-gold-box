using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Tests;

public sealed class ChampionsImportRulesTests
{
    // saveload.pas (DKK), line 513.
    [Fact]
    public void DropsExactlyTheListedItemTypes()
    {
        var dropped = Enumerable.Range(0, 256)
            .Where(type => !ChampionsImportRules.KeepsItem((byte)type));

        Assert.Equal([42, 47, 58, 60, 63, 69, 72], dropped);
    }

    // saveload.pas (DKK), lines 461-463.
    [Fact]
    public void OnlyFighterThiefAndFighterThiefLoseSpells()
    {
        var without = Enum.GetValues<CharacterClass>()
            .Where(value => !ChampionsImportRules.KeepsSpells(value));

        Assert.Equal(
            [CharacterClass.Fighter, CharacterClass.Thief, CharacterClass.FighterThief],
            without);
    }

    // saveload.pas (DKK), lines 473-484.
    [Theory]
    [InlineData(Race.SilvanestiElf, 1201, 1200)]
    [InlineData(Race.QualinestiElf, 1200, 1200)]
    [InlineData(Race.HalfElf, 201, 200)]
    [InlineData(Race.MountainDwarf, 301, 300)]
    [InlineData(Race.HillDwarf, 299, 299)]
    [InlineData(Race.Kender, 199, 199)]
    [InlineData(Race.Kender, 200, 70)]
    [InlineData(Race.Human, 51, 50)]
    [InlineData(Race.Human, 50, 50)]
    [InlineData(Race.Monster, 5000, 5000)]
    public void CapsAgeByRace(Race race, int age, int expected)
    {
        Assert.Equal((ushort)expected, ChampionsImportRules.ImportedAge(race, (ushort)age));
    }
}
