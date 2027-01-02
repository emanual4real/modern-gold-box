using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Tests;

/// <summary>Expectations from OVL16.PAS (CreateCharacter), OVL23.PAS and the data segment tables.</summary>
public sealed class CharacterCreationTests
{
    /// <summary>Every die shows its highest face, or its lowest.</summary>
    private sealed class FixedDice(bool high) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => high ? maximumInclusive : minimumInclusive;
    }

    /// <summary>Every die shows the same face, or its highest if it has fewer.</summary>
    private sealed class FaceDice(int face) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => Math.Min(face, maximumInclusive);
    }

    private sealed class Faces(params int[] faces) : IRandom
    {
        private int next;

        public int Next(int minimumInclusive, int maximumInclusive) => faces[next++];
    }

    private static readonly CharacterGenerator High = new(new FixedDice(true));
    private static readonly CharacterGenerator Low = new(new FixedDice(false));

    private static PoolCharacter Create(
        CharacterGenerator generator, Race race, ClassCombination classes, Alignment alignment = Alignment.TrueNeutral)
    {
        var character = generator.Start(race, Sex.Male, classes, alignment);
        generator.Roll(character);
        return character;
    }

    [Fact]
    public void ADwarfFighterIsHeldToTheRaceLimits()
    {
        var character = Create(High, Race.Dwarf, ClassCombination.Fighter);

        Assert.Equal(60, character.Age);
        Assert.Equal([18, 18, 18, 17, 18, 16], character.Abilities);
        Assert.Equal(99, character.ExceptionalStrength);
        Assert.Equal(14, character.MaximumHitPoints);
        Assert.Equal(14, character.CurrentHitPoints);
        Assert.Equal(10, character.RolledHitPoints);
        Assert.Equal(200, character.Coins[(int)CoinKind.Gold]);
        Assert.Equal(1, character.IconSize);
        Assert.Equal(
            [(byte)EffectKind.PoisonSaveBonus, (byte)EffectKind.WandAndSpellSaveBonus, (byte)EffectKind.DwarfThac0,
                (byte)EffectKind.DwarfArmorClassVsGiants], character.Effects.Select(effect => effect.Id));
    }

    [Fact]
    public void RacialRollAdjustmentsNeverApply()
    {
        // With every die a 5 each score rolls 15. A half-orc would add 1 to strength and constitution, but the source
        // tests the wrong variable (charisma 15 is cut to the race's 12 either way).
        var character = Create(new CharacterGenerator(new FaceDice(5)), Race.HalfOrc, ClassCombination.Cleric);

        // Strength then gains 1 for an age above the half-orc's young adult bracket.
        Assert.Equal(16, character.Score(Ability.Strength));
        Assert.Equal(15, character.Score(Ability.Constitution));
    }

    [Fact]
    public void AMultiClassCharacterSharesGoldAndHitPointsAndTakesTheClericsOldestAge()
    {
        var character = Create(Low, Race.HalfElf, ClassCombination.ClericFighterMagicUser);

        Assert.Equal(48, character.Age);
        Assert.Equal([9, 9, 13, 6, 6, 3], character.Abilities);
        // Three dice of 1 over 3 classes, less 1 per die over 3, never below 1.
        Assert.Equal(1, character.MaximumHitPoints);
        Assert.Equal(1, character.RolledHitPoints);
        Assert.Equal(33, character.Coins[(int)CoinKind.Gold]);
        Assert.Equal(2, character.SpellSlots[0][0]);
        Assert.Equal(1, character.SpellSlots[1][0]);
        Assert.Equal(
            [1, 2, 3, 4, 5, 6, 7, 8, 11, 18, 19, 21],
            Enumerable.Range(0, character.KnownSpells.Length).Where(spell => character.KnownSpells[spell]));
        Assert.Equal([10, 13, 11, 15, 12], character.SavingThrows);
        Assert.Equal(40, character.ToHit);
    }

    [Fact]
    public void ThiefSkillsFollowTheDexterityOnlyAfterTheCharacterJoins()
    {
        var character = Create(High, Race.Halfling, ClassCombination.Thief);

        Assert.Equal([40, 40, 30, 25, 25, 15, 70, 0], character.ThiefSkills);

        ClassStatistics.Recalculate(character);

        Assert.Equal(18, character.Score(Ability.Dexterity));
        Assert.Equal([45, 45, 30, 35, 35, 15, 70, 0], character.ThiefSkills);
    }

    [Fact]
    public void AThirdLevelClericGainsWisdomSlotsAndSecondLevelSpells()
    {
        var character = Create(High, Race.Human, ClassCombination.Cleric);
        character.ClassLevels[(int)CharacterClass.Cleric] = 3;

        ClassStatistics.Recalculate(character);

        Assert.Equal([4, 3, 0], character.SpellSlots[0]);
        Assert.True(character.KnownSpells[23]);
        Assert.False(character.KnownSpells[37]);
        Assert.False(character.KnownSpells[56]);
        Assert.Equal(3, character.HighestLevel);
        Assert.Equal(2, character.Attacks);
    }

    [Fact]
    public void OnlyTheOfferedClassesAndAlignmentsAreTaken()
    {
        Assert.Equal(
            [ClassCombination.Fighter, ClassCombination.Thief, ClassCombination.FighterThief],
            CharacterGenerator.ClassChoices(Race.Dwarf));
        Assert.Equal([Alignment.LawfulGood], CharacterGenerator.AlignmentChoices(ClassCombination.Paladin));
        Assert.Throws<ArgumentException>(
            () => High.Start(Race.Dwarf, Sex.Male, ClassCombination.Cleric, Alignment.TrueNeutral));
        Assert.Throws<ArgumentException>(
            () => High.Start(Race.Human, Sex.Male, ClassCombination.Paladin, Alignment.ChaoticEvil));
    }

    [Fact]
    public void HitDiceAreTheBetterOfTwoAndTheBonusCountsPerDie()
    {
        var character = new PoolCharacter();
        character.ClassLevels[(int)CharacterClass.Ranger] = 1;
        character.ClassLevels[(int)CharacterClass.MagicUser] = 2;
        character.Abilities[(int)Ability.Constitution] = 17;
        // The ranger's two d8 twice (2, then 10), then the magic-user's one d4 twice (3, then 2).
        var dice = new DiceRoller(new Faces(1, 1, 5, 5, 3, 2));

        // 13 rolled; the ranger's bonus of 3 on each of two dice and the magic-user's 2, each over 2 classes.
        Assert.Equal((6, 4), HitPoints.Roll(character, byte.MaxValue, 2, dice));
    }

    [Fact]
    public void EveryFightingClassGainsTheHigherConstitutionBonus()
    {
        var character = new PoolCharacter { Classes = ClassCombination.FighterThief };
        character.ClassLevels[(int)CharacterClass.Fighter] = 1;
        character.ClassLevels[(int)CharacterClass.Thief] = 1;
        character.Abilities[(int)Ability.Constitution] = 18;

        Assert.Equal(6, HitPoints.ConstitutionAdjustment(character));
    }

    // DECIDED (user, 2026-12-27): AD&D's races, DKK's minimums and alignments.
    // DKK chargen.pas: a paladin starts with protection from evil, a ranger with the damage bonus.
    [Theory]
    [InlineData(ClassCombination.Paladin, ModernGoldBox.Core.Magic.EffectKind.ProtectionFromEvilRadius)]
    [InlineData(ClassCombination.Ranger, ModernGoldBox.Core.Magic.EffectKind.RangerBonusDamage)]
    public void APaladinAndARangerStartWithTheirAbility(ClassCombination classes, ModernGoldBox.Core.Magic.EffectKind effect)
    {
        var character = High.Start(Race.Human, Sex.Male, classes, Alignment.LawfulGood);

        Assert.Contains(character.Effects, held => held.Id == (byte)effect);
    }

    [Fact]
    public void HumansMayBePaladinsAndHumansAndHalfElvesRangers()
    {
        Assert.Equal(
            [ClassCombination.Cleric, ClassCombination.Fighter, ClassCombination.Paladin, ClassCombination.Ranger,
                ClassCombination.MagicUser, ClassCombination.Thief],
            CharacterGenerator.ClassChoices(Race.Human));
        Assert.Equal(
            [ClassCombination.Cleric, ClassCombination.Fighter, ClassCombination.Ranger, ClassCombination.MagicUser],
            CharacterGenerator.ClassChoices(Race.HalfElf).Take(4));
        Assert.DoesNotContain(ClassCombination.Paladin, CharacterGenerator.ClassChoices(Race.HalfElf));
        Assert.Equal(
            [Alignment.LawfulGood, Alignment.NeutralGood, Alignment.ChaoticGood],
            CharacterGenerator.AlignmentChoices(ClassCombination.Ranger));
    }

    [Fact]
    public void APaladinAndARangerAreRaisedToTheirMinimumsAndRollAPercentile()
    {
        var paladin = Create(Low, Race.Human, ClassCombination.Paladin, Alignment.LawfulGood);
        var ranger = Create(High, Race.HalfElf, ClassCombination.Ranger, Alignment.NeutralGood);

        Assert.Equal([12, 9, 13, 6, 9, 17], paladin.Abilities);
        Assert.Equal(34, ranger.Age);
        Assert.Equal(18, ranger.Score(Ability.Strength));
        Assert.Equal(90, ranger.ExceptionalStrength);
    }

    [Fact]
    public void ACopySharesNothingChangeable()
    {
        var character = Create(High, Race.Elf, ClassCombination.FighterMagicUser);
        var copy = character.Clone();

        copy.Abilities[0] = 3;
        copy.SpellSlots[1][0] = 9;
        copy.Effects[0].Duration = 5;

        Assert.NotEqual(3, character.Abilities[0]);
        Assert.Equal(1, character.SpellSlots[1][0]);
        Assert.Equal(0, character.Effects[0].Duration);
    }
}
