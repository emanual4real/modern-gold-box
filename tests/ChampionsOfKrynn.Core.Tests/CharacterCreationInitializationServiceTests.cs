using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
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
            dwarf.Effects.Select(effect => effect.Id.ChampionsNumber).Order().ToArray());
        Assert.Equal(1, kender.Appearance.IconSize);
        Assert.Equal(
            [92, 94],
            kender.Effects.Select(effect => effect.Id.ChampionsNumber).Order().ToArray());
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
        Assert.True(character.HasEffect(new(EffectKind.RangerBonusDamage)));
        Assert.Equal(1, character.Progression.ClassLevels[0]);
        Assert.Equal(1, character.Progression.ClassLevels[4]);
    }

    [Fact]
    public void DeityAppliesKnownSpellsAndDwarfThac0()
    {
        var cleric = CreateCharacter(Race.Human);
        CharacterCreationInitializationService.ApplyClass(
            cleric,
            CharacterClass.Cleric);
        cleric.Progression.BaseThac0 = 40;
        var dwarf = CreateCharacter(Race.MountainDwarf);
        CharacterCreationInitializationService.ApplyClass(
            dwarf,
            CharacterClass.Cleric);
        dwarf.Progression.BaseThac0 = 40;

        CharacterCreationInitializationService.ApplyDeity(cleric, 4);
        CharacterCreationInitializationService.ApplyDeity(dwarf, 1);

        Assert.True(cleric.Spells.Known[103]);
        Assert.True(cleric.Spells.Known[104]);
        Assert.True(cleric.Spells.Known[105]);
        Assert.Equal(6, dwarf.Identity.Deity);
        Assert.Equal(41, dwarf.Progression.BaseThac0);
    }

    [Theory]
    [InlineData(0, 2000, 1)]
    [InlineData(3, 2000, 1)]
    [InlineData(1, 1500, 2)]
    [InlineData(4, 1500, 2)]
    public void AlignmentSetsClericExperienceAndMageRobe(
        sbyte alignment,
        int experience,
        byte robeOrder)
    {
        var character = CreateCharacter(Race.Human);
        CharacterCreationInitializationService.ApplyClass(
            character,
            CharacterClass.ClericMage);
        character.Progression.Experience = 0;

        CharacterCreationInitializationService.ApplyAlignment(
            character,
            alignment);

        Assert.Equal(experience, character.Progression.Experience);
        Assert.Equal(robeOrder, character.Identity.RobeOrder);
    }

    [Fact]
    public void InitializesCombatDefaultsAndKnownSpells()
    {
        var character = CreateCharacter(Race.Human);
        CharacterCreationInitializationService.ApplyClass(
            character,
            CharacterClass.ClericMage);
        character.Progression.ExceptionalStrength = 42;

        CharacterCreationInitializationService.InitializeCombatProfile(
            character);

        Assert.True(character.Progression.UsesStrength);
        Assert.Equal(12, character.Progression.MovementBase);
        Assert.Equal(42, character.Progression.BaseExceptionalStrength);
        Assert.Equal<byte?>(2, character.Runtime.Attacks);
        Assert.Equal(1, character.Runtime.UnarmedRolls[0]);
        Assert.Equal(2, character.Runtime.UnarmedDice[0]);
        Assert.All(
            new byte[] { 1, 3, 5, 6, 8, 11, 12, 15, 18, 21 },
            spell => Assert.True(character.Spells.Known[spell - 1]));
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
