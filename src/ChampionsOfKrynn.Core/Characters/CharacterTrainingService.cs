using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterTrainingService
{
    private static readonly int[][] ExperienceThresholds =
    [
        [4000, 7500, 15250, 25000, 40000, 90000, 160000, -1, -1, -1, -1],
        [3000, 6000, 13000, 27500, 55000, 110000, 225000, -1, -1, -1, -1],
        [2001, 4001, 8001, 18001, 35001, 70001, 125001, -1, -1, -1, -1],
        [5000, 10000, 18500, 37000, 85000, 140000, 220000, -1, -1, -1, -1],
        [5000, 12000, 24000, 45000, 95000, 175000, 350000, -1, -1, -1, -1],
        [5000, 12000, 27000, 60000, 125000, 200000, 425000, -1, -1, -1, -1],
        [2251, 4501, 10001, 20001, 40001, 90001, -1, -1, -1, -1, -1],
        [5000, 10000, 20000, 38000, 55000, 100000, 200000, -1, -1, -1, -1],
        [5000, 10000, 18000, 36000, 50000, 90000, 180000, -1, -1, -1, -1],
        [1251, 2501, 5001, 10001, 20001, 42501, 70001, 110001, -1, -1, -1],
    ];

    private readonly CharacterDerivedStatCalculator derivedStats;

    public CharacterTrainingService(
        CharacterDerivedStatCalculator? derivedStats = null)
    {
        this.derivedStats = derivedStats ?? new();
    }

    public static bool CanTrain(
        Character character,
        byte trainableClassMask)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Status == CreatureStatus.Okay &&
            HasEarnedLevel(character, trainableClassMask);
    }

    // DKK charhlp.pas:1783-1806 CanLevelUp: any class has the experience
    // for its next level, whatever a training hall offers.
    public static bool IsReadyToTrain(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return HasEarnedLevel(character, byte.MaxValue);
    }

    private static bool HasEarnedLevel(
        Character character,
        byte trainableClassMask) =>
        TrainingRules.HasEarnedLevel(
            character.Progression.ClassLevels,
            character.Progression.Experience,
            trainableClassMask,
            (classIndex, level) => IsAtKenderLimit(character, classIndex, level),
            (classIndex, level) => NextLevelExperience(character, classIndex, level));

    public CharacterTrainingResult Train(
        Character character,
        byte trainableClassMask,
        bool creationMode,
        bool freeTraining,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);
        var prepared = Prepare(
            character,
            trainableClassMask,
            creationMode,
            freeTraining);
        return prepared.Kind == CharacterTrainingResultKind.Trained
            ? Complete(
                character,
                prepared.TrainedClassMask,
                creationMode,
                random)
            : prepared;
    }

    // chargen.pas:1700-1768: the checks and the experience trim that
    // TrainingMenu applies before it asks "Do you wish to train?". A Trained
    // result carries the mask to pass to Complete; no class has advanced yet.
    public CharacterTrainingResult Prepare(
        Character character,
        byte trainableClassMask,
        bool creationMode,
        bool freeTraining)
    {
        ArgumentNullException.ThrowIfNull(character);
        var progression = character.Progression;
        if (character.Status != CreatureStatus.Okay && !freeTraining)
        {
            return new(
                CharacterTrainingResultKind.Unconscious,
                0);
        }

        var readiness = TrainingRules.Find(
            progression.ClassLevels,
            progression.Experience,
            freeTraining,
            (classIndex, level) => IsAtKenderLimit(character, classIndex, level),
            (classIndex, level) => NextLevelExperience(character, classIndex, level));
        progression.Experience = readiness.Experience;
        if (readiness.Trim > 0 && !creationMode)
        {
            progression.Experience = readiness.Trim;
        }

        if (!freeTraining &&
            (readiness.Held & trainableClassMask) == 0 &&
            !creationMode)
        {
            return new(
                CharacterTrainingResultKind.ClassUnavailable,
                0);
        }

        var trainedMask = freeTraining
            ? readiness.Ready
            : (byte)(readiness.Ready & trainableClassMask);
        return trainedMask == 0
            ? new(CharacterTrainingResultKind.InsufficientExperience, 0)
            : new(CharacterTrainingResultKind.Trained, trainedMask);
    }

    // chargen.pas:1793-1826: advances the prepared classes, recalculates
    // class statistics, and rolls the new hit points.
    public CharacterTrainingResult Complete(
        Character character,
        byte trainedMask,
        bool creationMode,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentOutOfRangeException.ThrowIfZero(trainedMask);
        var progression = character.Progression;
        var oldMageLevel = progression.ClassLevels[5];
        var oldRangerLevel = progression.ClassLevels[4];
        foreach (var classIndex in
                 TrainedClassIndexes(character, trainedMask))
        {
            progression.SetClassLevel(
                classIndex,
                checked((sbyte)(progression.ClassLevels[classIndex] + 1)));
            RecoverDrainedLevel(progression);
        }

        derivedStats.Recalculate(character);
        if (creationMode)
        {
            AddCreationMageSpells(
                character,
                progression.ClassLevels[5]);
        }

        // DECIDED (user decision 2026-12-23): chargen.pas:1825 compares with dualClassThreshold, which is always 0.
        if (progression.HighestLevel > 0)
        {
            CharacterHitPointRules.RollLevelHitPoints(
                character,
                trainedMask,
                checked((byte)progression.ClassCount),
                random);
        }

        // DECIDED (user, 2026-12-27): chargen.pas:1809 offers a spell to a ranger above level 8 whether or not this training raised it;
        // as in DKK (chargen.pas:1766-1771) only a new ranger level does.
        var spellSelectionRequired =
            !creationMode &&
            (progression.ClassLevels[5] > oldMageLevel ||
             progression.ClassLevels[4] > 8 && progression.ClassLevels[4] > oldRangerLevel);
        return new(
            CharacterTrainingResultKind.Trained,
            trainedMask,
            spellSelectionRequired);
    }

    // chargen.pas:1798-1800.
    public static IReadOnlyList<int> TrainedClassIndexes(
        Character character,
        byte trainedMask)
    {
        ArgumentNullException.ThrowIfNull(character);
        return TrainingRules.AdvancingClasses(character.Progression.ClassLevels, trainedMask);
    }

    // DECIDED (user, 2026-12-26): chargen.pas:1715-1720 let a Kender Fighter or
    // Ranger reach level 6 with Strength 17 and 7 with 18, which a Kender (at
    // most 16) cannot have; the port stops at DKK's racial cap of 5. Other
    // races keep CoK's limit, the end of the experience table.
    private static bool IsAtKenderLimit(
        Character character,
        int classIndex,
        int level) =>
        character.Identity.Race == Race.Kender &&
        classIndex is 2 or 4 &&
        TrainingRules.RacialCapReached(Race.Kender, classIndex, level);

    // Druid, Paladin and orderless Knight levels, which only non-player
    // creatures can have, have no sub-order or experience row.
    private static int NextLevelExperience(
        Character character,
        int classIndex,
        int level)
    {
        if (classIndex is 1 or 3 ||
            classIndex == 7 && character.Identity.KnightOrder is not (1 or 2 or 3))
        {
            return -1;
        }

        var thresholds = ExperienceThresholds[ClassSuborderRules.GetIndex(character, classIndex)];
        var index = level - 1;
        return index >= 0 && index < thresholds.Length
            ? thresholds[index]
            : -1;
    }

    private static void RecoverDrainedLevel(
        CharacterProgression progression)
    {
        if (progression.DrainedLevels == 0)
        {
            return;
        }

        progression.DrainedHitPoints = checked((byte)(
            progression.DrainedHitPoints -
            progression.DrainedHitPoints /
                progression.DrainedLevels));
        progression.DrainedLevels--;
    }

    private static void AddCreationMageSpells(
        Character character,
        sbyte mageLevel)
    {
        switch (mageLevel)
        {
            case 2:
                character.Spells.SetKnown(new(SpellKind.MagicMissile), true);
                break;
            case 3:
                character.Spells.SetKnown(new(SpellKind.StinkingCloud), true);
                character.Spells.SetKnown(new(SpellKind.CharmPersonMage), true);
                break;
            case 4:
                character.Spells.SetKnown(new(SpellKind.Knock), true);
                break;
            case 5:
                character.Spells.SetKnown(new(SpellKind.Fireball), true);
                break;
        }
    }
}
