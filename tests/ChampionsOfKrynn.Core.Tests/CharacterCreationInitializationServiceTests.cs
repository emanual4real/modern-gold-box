using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterCreationInitializationServiceTests
{
    [Fact]
    public void RaceSetsPascalIconSizeAndEffects()
    {
        var dwarf = CreateCharacter(Race.MountainDwarf);
        var kender = CreateCharacter(Race.Kender);
        var human = CreateCharacter(Race.Human);

        CharacterCreationInitializationService.ApplyRace(dwarf);
        CharacterCreationInitializationService.ApplyRace(kender);
        CharacterCreationInitializationService.ApplyRace(human);

        Assert.Equal(1, dwarf.Appearance.IconSize);
        Assert.Equal(
            [26, 47, 94],
            dwarf.Effects.Select(effect => effect.Id.Value).Order().ToArray());
        Assert.Equal(1, kender.Appearance.IconSize);
        Assert.Equal(
            [92, 94],
            kender.Effects.Select(effect => effect.Id.Value).Order().ToArray());
        Assert.Equal(2, human.Appearance.IconSize);
        Assert.Empty(human.Effects);
    }

    [Theory]
    [InlineData(CharacterClass.Cleric, 0, 1, 0)]
    [InlineData(CharacterClass.Thief, 6, 2, 1251)]
    [InlineData(CharacterClass.Fighter, 2, 2, 2001)]
    [InlineData(CharacterClass.Mage, 5, 2, 5000)]
    [InlineData(CharacterClass.Ranger, 4, 2, 2251)]
    [InlineData(CharacterClass.Knight, 7, 1, 2500)]
    public void AppliesSingleClassStartingLevels(
        CharacterClass selected,
        int classIndex,
        int level,
        int experience)
    {
        var character = CreateCharacter(Race.Human);

        CharacterCreationInitializationService.ApplyClass(
            character,
            selected);

        Assert.Equal(level, character.Progression.ClassLevels[classIndex]);
        Assert.Equal(experience, character.Progression.Experience);
        if (selected == CharacterClass.Knight)
        {
            Assert.Equal(1, character.Identity.KnightOrder);
        }
    }

    [Fact]
    public void AppliesMulticlassLevelsAndRangerEffect()
    {
        var character = CreateCharacter(Race.Human);

        CharacterCreationInitializationService.ApplyClass(
            character,
            CharacterClass.FighterMageThief);

        Assert.Equal(1, character.Progression.ClassLevels[2]);
        Assert.Equal(1, character.Progression.ClassLevels[5]);
        Assert.Equal(1, character.Progression.ClassLevels[6]);
        Assert.Equal(5000, character.Progression.Experience);

        CharacterCreationInitializationService.ApplyClass(
            character,
            CharacterClass.ClericRanger);
        Assert.True(character.HasEffect(new(105)));
        Assert.Equal(1, character.Progression.ClassLevels[0]);
        Assert.Equal(1, character.Progression.ClassLevels[4]);
    }

    private static Character CreateCharacter(Race race) =>
        new(
            new(
                new(1),
                "Created",
                race,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
}
