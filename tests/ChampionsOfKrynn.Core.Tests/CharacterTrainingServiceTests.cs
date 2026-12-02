using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterTrainingServiceTests
{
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

    [Fact]
    public void TrainingTrimsExperiencePastLevelAfterNext()
    {
        var character = CreateFighter();
        character.Progression.Experience = 100_000;

        var result = new CharacterTrainingService().Train(
            character,
            0x08,
            creationMode: false,
            freeTraining: false,
            new SequenceRandom(2, 8));

        Assert.Equal(CharacterTrainingResultKind.Trained, result.Kind);
        Assert.Equal(8000, character.Progression.Experience);
        Assert.Equal(3, character.Progression.ClassLevels[2]);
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
