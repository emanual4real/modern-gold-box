using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ClassSelectionRulesTests
{
    [Fact]
    public void NoLevelsReturnPascalSentinels()
    {
        var character = CreateCharacter(Race.Human);

        Assert.Equal(
            ClassSelectionRules.NoClass,
            ClassSelectionRules.FirstCurrentClass(character));
    }

    [Fact]
    public void NonHumansAlwaysReturnSentinels()
    {
        var character = CreateCharacter(Race.QualinestiElf);
        character.Progression.SetClassLevel(5, 3);

        Assert.Equal(
            ClassSelectionRules.NoClass,
            ClassSelectionRules.FirstCurrentClass(character));
    }

    private static Character CreateCharacter(Race race) =>
        new(
            new(
                new(1),
                "Dual",
                race,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
}
