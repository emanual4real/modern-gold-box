using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterTrainingServiceTests
{
    [Fact]
    public void ReportsTrainingEligibilityWithoutChangingExperience()
    {
        var character = CreateFighter();
        character.Progression.Experience = 8001;

        Assert.True(
            CharacterTrainingService.CanTrain(character, 0x08));
        Assert.Equal(8001, character.Progression.Experience);
        Assert.False(
            CharacterTrainingService.CanTrain(character, 0x10));
    }

    [Theory]
    [InlineData(4000, CreatureStatus.Okay, false)]
    [InlineData(4001, CreatureStatus.Okay, true)]
    [InlineData(4001, CreatureStatus.Unconscious, true)]
    public void ReadyToTrainNeedsOnlyTheNextLevelExperience(
        int experience,
        CreatureStatus status,
        bool expected)
    {
        var character = CreateFighter();
        character.Progression.Experience = experience;
        character.Status = status;

        Assert.Equal(
            expected,
            CharacterTrainingService.IsReadyToTrain(character));
    }

    [Fact]
    public void TrainsEligibleClassesAndRollsSharedHitPoints()
    {
        var character = CreateFighter();
        character.Progression.Experience = 8000;
        character.CurrentHitPoints = 4;
        character.MaximumHitPoints = 6;

        var result = new CharacterTrainingService().Train(
            character,
            0x08,
            creationMode: false,
            freeTraining: false,
            new SequenceRandom(2, 8));

        Assert.Equal(CharacterTrainingResultKind.Trained, result.Kind);
        Assert.Equal(0x08, result.TrainedClassMask);
        Assert.Equal(3, character.Progression.ClassLevels[2]);
        Assert.Equal(8000, character.Progression.Experience);
        Assert.Equal(14, character.MaximumHitPoints);
        Assert.Equal(12, character.CurrentHitPoints);
        Assert.False(result.SpellSelectionRequired);
    }

    [Fact]
    public void CreationTrainingAddsFixedMageSpellAfterLevelGain()
    {
        var character = CreateFighter();
        character.Progression.SetClassLevel(2, 0);
        character.Progression.SetClassLevel(5, 2);
        character.Progression.Experience = 12000;
        CharacterCreationInitializationService.ApplyAlignment(
            character,
            0);

        var result = new CharacterTrainingService().Train(
            character,
            0xFF,
            creationMode: true,
            freeTraining: false,
            new SequenceRandom(2, 4));

        Assert.Equal(CharacterTrainingResultKind.Trained, result.Kind);
        Assert.Equal(3, character.Progression.ClassLevels[5]);
        Assert.True(character.Spells.Known[33]);
        Assert.True(character.Spells.Known[9]);
        Assert.False(result.SpellSelectionRequired);
    }

    [Fact]
    public void CapsKenderFighterAtRaceLimit()
    {
        var character = CreateFighter(Race.Kender);
        character.Progression.SetClassLevel(2, 6);
        character.Progression.Experience = 1000000;
        character.Abilities[Ability.Strength] = new(17, 17);

        var result = new CharacterTrainingService().Train(
            character,
            0xFF,
            creationMode: true,
            freeTraining: false,
            new NoCallRandom());

        Assert.Equal(
            CharacterTrainingResultKind.InsufficientExperience,
            result.Kind);
        Assert.Equal(6, character.Progression.ClassLevels[2]);
    }

    [Fact]
    public void TrainingRecoversOneDrainedLevelForEachAdvancedClass()
    {
        var character = CreateFighter();
        character.Progression.Experience = 8000;
        character.Progression.DrainedLevels = 2;
        character.Progression.DrainedHitPoints = 9;

        new CharacterTrainingService().Train(
            character,
            0x08,
            creationMode: true,
            freeTraining: false,
            new SequenceRandom(2, 8));

        Assert.Equal(1, character.Progression.DrainedLevels);
        Assert.Equal(5, character.Progression.DrainedHitPoints);
    }

    // chargen.pas:1731-1734 and 1754-1755: a level-2 Fighter's level after
    // next needs 8001 (gdconsts.pas:1048). Experience at or above it drops to
    // 8000; lower experience is left alone.
    [Theory]
    [InlineData(4001, 4001)]
    [InlineData(8000, 8000)]
    [InlineData(8001, 8000)]
    [InlineData(100_000, 8000)]
    public void TrimsExperienceOnlyPastLevelAfterNext(
        int experience,
        int expected)
    {
        var character = CreateFighter();
        character.Progression.Experience = experience;

        var result = new CharacterTrainingService().Train(
            character,
            0x08,
            creationMode: false,
            freeTraining: false,
            new SequenceRandom(2, 8));

        Assert.Equal(CharacterTrainingResultKind.Trained, result.Kind);
        Assert.Equal(expected, character.Progression.Experience);
        Assert.Equal(3, character.Progression.ClassLevels[2]);
    }

    // chargen.pas:1754-1755 trims experience before the prompt at line 1789,
    // so the trim applies even when no class advances.
    [Fact]
    public void PrepareTrimsExperienceWithoutAdvancing()
    {
        var character = CreateFighter();
        character.Progression.Experience = 100_000;

        var result = new CharacterTrainingService().Prepare(
            character,
            0x08,
            creationMode: false,
            freeTraining: false);

        Assert.Equal(CharacterTrainingResultKind.Trained, result.Kind);
        Assert.Equal(0x08, result.TrainedClassMask);
        Assert.Equal(8000, character.Progression.Experience);
        Assert.Equal(2, character.Progression.ClassLevels[2]);
    }

    // chargen.pas:1798-1801: Paladin shares the Knight's mask bit
    // (gdconsts.pas:945-946) but has no level, so it does not advance. Crown
    // level 3 needs 10000 (gdconsts.pas:1051), so 5000 experience is kept.
    [Fact]
    public void AdvancesOnlyClassesTheCharacterHas()
    {
        var character = new Character(
            new(
                new(1),
                "Knight",
                Race.Human,
                CharacterClass.Knight,
                0,
                0)
            {
                KnightOrder = 1,
            },
            new(),
            new());
        character.Abilities[Ability.Constitution] = new(14, 14);
        character.Progression.SetClassLevel(7, 1);
        character.Progression.Experience = 5000;

        var result = new CharacterTrainingService().Train(
            character,
            0xFF,
            creationMode: false,
            freeTraining: false,
            new SequenceRandom(2, 8));

        Assert.Equal(CharacterTrainingResultKind.Trained, result.Kind);
        Assert.Equal(2, character.Progression.ClassLevels[7]);
        Assert.Equal(0, character.Progression.ClassLevels[3]);
        Assert.Equal(5000, character.Progression.Experience);
    }

    [Fact]
    public void StopsTrainingAtTheTopOfTheProgressionTable()
    {
        var character = CreateFighter();
        character.Progression.SetClassLevel(2, 12);
        character.Progression.Experience = int.MaxValue;

        var result = new CharacterTrainingService().Train(
            character,
            0xFF,
            creationMode: false,
            freeTraining: false,
            new NoCallRandom());

        Assert.Equal(
            CharacterTrainingResultKind.InsufficientExperience,
            result.Kind);
        Assert.Equal(12, character.Progression.ClassLevels[2]);
        Assert.Equal(int.MaxValue, character.Progression.Experience);
    }

    [Fact]
    public void RangerAboveLevelEightRequiresMageSpellSelection()
    {
        // chargen.pas:1804-1816: after any training, a Ranger above level 8
        // enters the same level-up spell menu path as a Mage.
        var character = new Character(
            new(
                new(1),
                "Ranger",
                Race.Human,
                CharacterClass.Ranger,
                0,
                0),
            new(),
            new());
        character.Progression.SetClassLevel(4, 8);
        character.Progression.Experience = 1_000_000;
        character.Abilities[Ability.Constitution] = new(14, 14);

        var result = new CharacterTrainingService().Complete(
            character,
            0x20,
            creationMode: false,
            random: new SequenceRandom(2, 8));

        Assert.Equal(9, character.Progression.ClassLevels[4]);
        Assert.True(result.SpellSelectionRequired);
        Assert.Empty(new LevelUpSpellService()
            .GetAvailableSpells(character));
    }

    [Fact]
    public void ExistingHighLevelRangerPicksNoSpellWhenAnotherClassAdvances()
    {
        // User decision 2026-12-27, DKK's rule (chargen.pas:1766-1771) in
        // both games; CoK's chargen.pas:1809 checks only Ranger level > 8.
        var character = new Character(
            new(
                new(1),
                "Ranger",
                Race.Human,
                CharacterClass.Ranger,
                0,
                0),
            new(),
            new());
        character.Progression.SetClassLevel(4, 9);
        character.Progression.SetClassLevel(2, 1);
        character.Progression.Experience = 10_000;
        character.Abilities[Ability.Constitution] = new(14, 14);

        var prepared = new CharacterTrainingService().Complete(
            character,
            0x08,
            creationMode: false,
            random: new SequenceRandom(2, 8));

        Assert.Equal(
            CharacterTrainingResultKind.Trained,
            prepared.Kind);
        Assert.False(prepared.SpellSelectionRequired);
    }

    private static Character CreateFighter(
        Race race = Race.Human)
    {
        var character = new Character(
            new(
                new(1),
                "Trainee",
                race,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.Progression.SetClassLevel(2, 2);
        character.Abilities[Ability.Constitution] = new(14, 14);
        return character;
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

    private sealed class NoCallRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            throw new Xunit.Sdk.XunitException(
                "Randomness must not be consumed.");
    }
}
