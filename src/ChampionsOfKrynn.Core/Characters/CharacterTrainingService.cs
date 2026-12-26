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
        byte trainableClassMask)
    {
        for (var classIndex = 0; classIndex < 8; classIndex++)
        {
            var level = character.Progression.ClassLevels[classIndex];
            if (level <= 0 ||
                (KrynnClassTables.TrainingClassBits[classIndex] & trainableClassMask) == 0 ||
                !HasExperienceTable(character, classIndex) ||
                IsAtKenderLimit(character, classIndex, level))
            {
                continue;
            }
            var required = NextLevelExperience(
                ClassSuborderRules.GetIndex(
                    character,
                    classIndex),
                level);
            if (required > 0 &&
                character.Progression.Experience >= required)
            {
                return true;
            }
        }
        return false;
    }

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

        byte activeMask = 0;
        byte eligibleMask = 0;
        var maximumExperience = 0;
        sbyte lastLevel = 0;
        byte lastSuborder = 0;
        for (var classIndex = 0; classIndex < 8; classIndex++)
        {
            var level = progression.ClassLevels[classIndex];
            if (level <= 0)
            {
                continue;
            }

            activeMask = checked((byte)(
                activeMask | KrynnClassTables.TrainingClassBits[classIndex]));
            var suborder =
                ClassSuborderRules.GetIndex(character, classIndex);
            lastLevel = level;
            lastSuborder = suborder;
            if (IsAtKenderLimit(character, classIndex, level))
            {
                continue;
            }

            var required = NextLevelExperience(suborder, level);
            if (required <= 0)
            {
                continue;
            }

            if (freeTraining && required > progression.Experience)
            {
                progression.Experience = required;
            }

            if (required > progression.Experience)
            {
                continue;
            }

            eligibleMask = checked((byte)(
                eligibleMask | KrynnClassTables.TrainingClassBits[classIndex]));
            maximumExperience = TrimmedExperience(
                maximumExperience,
                FollowingLevelExperience(suborder, level),
                progression.Experience);
        }

        if (!creationMode)
        {
            // SOURCE DEFECT: Pascal reuses the terminal loop's suborder and
            // level while scanning eligible classes, rather than each class.
            var bestExperience = 0;
            for (var classIndex = 0; classIndex < 8; classIndex++)
            {
                if ((KrynnClassTables.TrainingClassBits[classIndex] & eligibleMask) == 0)
                {
                    continue;
                }

                bestExperience = Math.Max(
                    bestExperience,
                    NextLevelExperience(lastSuborder, lastLevel));
            }

            if (bestExperience > 0)
            {
                maximumExperience = TrimmedExperience(
                    maximumExperience,
                    FollowingLevelExperience(
                        lastSuborder,
                        lastLevel),
                    progression.Experience);
            }
        }

        if (maximumExperience > 0 && !creationMode)
        {
            progression.Experience = maximumExperience;
        }

        if (!freeTraining &&
            (activeMask & trainableClassMask) == 0 &&
            !creationMode)
        {
            return new(
                CharacterTrainingResultKind.ClassUnavailable,
                0);
        }

        var trainedMask = freeTraining
            ? eligibleMask
            : (byte)(eligibleMask & trainableClassMask);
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

        var spellSelectionRequired =
            !creationMode &&
            (progression.ClassLevels[5] > oldMageLevel ||
             progression.ClassLevels[4] > 8);
        return new(
            CharacterTrainingResultKind.Trained,
            trainedMask,
            spellSelectionRequired);
    }

    // chargen.pas:1798-1800: Cleric and Druid share a mask bit, as do Paladin
    // and Knight, so a class advances only when the character already has it.
    public static IReadOnlyList<int> TrainedClassIndexes(
        Character character,
        byte trainedMask)
    {
        ArgumentNullException.ThrowIfNull(character);
        var indexes = new List<int>();
        for (var classIndex = 0; classIndex < 8; classIndex++)
        {
            if (character.Progression.ClassLevels[classIndex] > 0 &&
                (KrynnClassTables.TrainingClassBits[classIndex] & trainedMask) != 0)
            {
                indexes.Add(classIndex);
            }
        }

        return indexes;
    }

    // chargen.pas:1732-1734 and 1749-1751: experience is trimmed only once it
    // has reached the threshold of the level after next; it is never raised.
    private static int TrimmedExperience(
        int current,
        int following,
        int experience) =>
        following > 0 && experience >= following && following > current
            ? following - 1
            : current;

    // Druid, Paladin and orderless Knight levels, which only non-player
    // creatures can have, have no sub-order to look up.
    private static bool HasExperienceTable(
        Character character,
        int classIndex) =>
        classIndex is not (1 or 3) &&
        (classIndex != 7 || character.Identity.KnightOrder is 1 or 2 or 3);

    private static bool IsAtKenderLimit(
        Character character,
        int classIndex,
        sbyte level)
    {
        if (character.Identity.Race != Race.Kender ||
            classIndex is not (2 or 4))
        {
            return false;
        }

        var strength = character.Abilities[Ability.Strength].Base;
        return level == 7 ||
            level == 6 && strength == 17 ||
            level == 5 && strength < 17;
    }

    private static int NextLevelExperience(
        byte suborder,
        sbyte level)
    {
        var thresholds = ExperienceThresholds[suborder];
        var index = level - 1;
        return index >= 0 && index < thresholds.Length
            ? thresholds[index]
            : -1;
    }

    private static int FollowingLevelExperience(
        byte suborder,
        sbyte level)
    {
        var thresholds = ExperienceThresholds[suborder];
        if (level >= thresholds.Length)
        {
            return 0;
        }

        var following = thresholds[level];
        return following > 0 ? following : 0;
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
