using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterIconRulesTests
{
    [Theory]
    [InlineData(Race.Kender, 0, 0, 3)]
    [InlineData(Race.Human, 1, 0, 7)]
    [InlineData(Race.Human, 1, 2, 9)]
    [InlineData(Race.Human, 0, 2, 5)]
    [InlineData(Race.Human, 0, 1, 0)]
    public void SelectsHeadFromRaceGenderAndSize(
        Race race,
        sbyte gender,
        byte size,
        byte expected)
    {
        var character = CreateCharacter(race, gender);
        character.Appearance = new() { IconSize = size };

        CharacterIconRules.SetDefault(character);

        Assert.Equal(expected, character.Appearance.IconHead);
    }

    [Theory]
    [InlineData(0, 23)]
    [InlineData(4, 1)]
    [InlineData(2, 24)]
    [InlineData(7, 24)]
    // DECIDED (user, 2026-12-26, IC-4): the Paladin takes DKK's weapon (DKK chargen.pas:1323-1325).
    [InlineData(3, 24)]
    [InlineData(5, 29)]
    [InlineData(6, 5)]
    public void SelectsBodyByPascalClassPriority(
        int classIndex,
        byte expected)
    {
        var character = CreateCharacter(Race.Human, 0);
        character.Progression.SetClassLevel(classIndex, 1);

        CharacterIconRules.SetDefault(character);

        Assert.Equal(expected, character.Appearance.IconBody);
    }

    [Fact]
    public void ClericWinsOverEarlierInheritedClassMatches()
    {
        var character = CreateCharacter(Race.Human, 0);
        character.Progression.SetClassLevel(5, 1);
        character.Progression.SetClassLevel(2, 1);
        character.Progression.SetClassLevel(4, 1);
        character.Progression.SetClassLevel(0, 1);

        CharacterIconRules.SetDefault(character);

        Assert.Equal(23, character.Appearance.IconBody);
    }

    private static Character CreateCharacter(
        Race race,
        sbyte gender) =>
        new(
            new(
                new(1),
                "Icon",
                race,
                CharacterClass.Fighter,
                gender,
                0),
            new(),
            new());
}
