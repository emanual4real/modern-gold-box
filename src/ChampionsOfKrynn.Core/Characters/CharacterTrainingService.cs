using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterTrainingService
{
    private static readonly byte[] ClassBits =
        [0x02, 0x02, 0x08, 0x10, 0x20, 0x01, 0x04, 0x10];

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

    public CharacterTrainingResult Train(
        Character character,
        byte trainableClassMask,
        bool creationMode,
        bool freeTraining,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);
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
                activeMask | ClassBits[classIndex]));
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
                eligibleMask | ClassBits[classIndex]));
            maximumExperience = Math.Max(
                maximumExperience,
                FollowingLevelExperience(suborder, level) - 1);
        }

        if (!creationMode)
        {
            // SOURCE DEFECT: Pascal reuses the terminal loop's suborder and
            // level while scanning eligible classes, rather than each class.
            var bestExperience = 0;
            for (var classIndex = 0; classIndex < 8; classIndex++)
            {
                if ((ClassBits[classIndex] & eligibleMask) == 0)
                {
                    continue;
                }

                bestExperience = Math.Max(
                    bestExperience,
                    NextLevelExperience(lastSuborder, lastLevel));
            }

            if (bestExperience > 0)
            {
                maximumExperience = Math.Max(
                    maximumExperience,
                    FollowingLevelExperience(
                        lastSuborder,
                        lastLevel) - 1);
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
        if (trainedMask == 0)
        {
            return new(
                CharacterTrainingResultKind.InsufficientExperience,
                0);
        }

        var oldMageLevel = progression.ClassLevels[5];
        for (var classIndex = 0; classIndex < 8; classIndex++)
        {
            if ((ClassBits[classIndex] & trainedMask) == 0)
            {
                continue;
            }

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

        if (progression.HighestLevel > progression.DualClassThreshold)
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
                character.Spells.SetKnown(new(15), true);
                break;
            case 3:
                character.Spells.SetKnown(new(34), true);
                character.Spells.SetKnown(new(10), true);
                break;
            case 4:
                character.Spells.SetKnown(new(31), true);
                break;
            case 5:
                character.Spells.SetKnown(new(47), true);
                break;
        }
    }
}
