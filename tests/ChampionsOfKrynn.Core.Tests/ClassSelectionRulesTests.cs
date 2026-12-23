using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ClassSelectionRulesTests
{
    [Fact]
    public void SelectsFirstEarlierAndCurrentHumanClasses()
    {
        var character = CreateCharacter(Race.Human);
        character.Progression.SetEarlierClassLevel(3, 2);
        character.Progression.SetClassLevel(5, 1);

        Assert.Equal(
            3,
            ClassSelectionRules.FirstEarlierClass(character));
        Assert.Equal(
            5,
            ClassSelectionRules.FirstCurrentClass(character));
        Assert.Equal(
            1,
            ClassSelectionRules.CurrentDualClassLevel(character));
    }

    [Fact]
    public void NoLevelsReturnPascalSentinels()
    {
        var character = CreateCharacter(Race.Human);

        Assert.Equal(
            ClassSelectionRules.NoClass,
            ClassSelectionRules.FirstCurrentClass(character));
        Assert.Equal(
            ClassSelectionRules.NoClass,
            ClassSelectionRules.FirstEarlierClass(character));
        Assert.Equal(
            0,
            ClassSelectionRules.CurrentDualClassLevel(character));
    }

    [Fact]
    public void NonHumansAlwaysReturnSentinels()
    {
        var character = CreateCharacter(Race.QualinestiElf);
        character.Progression.SetEarlierClassLevel(0, 2);
        character.Progression.SetClassLevel(5, 3);

        Assert.Equal(
            ClassSelectionRules.NoClass,
            ClassSelectionRules.FirstCurrentClass(character));
        Assert.Equal(
            ClassSelectionRules.NoClass,
            ClassSelectionRules.FirstEarlierClass(character));
        Assert.Equal(
            0,
            ClassSelectionRules.CurrentDualClassLevel(character));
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
