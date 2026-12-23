using Krynn.Core.Characters;
using Krynn.Core.Deities;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Characters;

public static class CharacterHitPointRules
{
    private static readonly byte[] HitDiceLimits =
        [10, 15, 10, 10, 11, 12, 11, 10];
    private static readonly byte[] HitDice =
        [2, 1, 1, 1, 2, 1, 1, 2];
    private static readonly byte[] HitDieSides =
        [8, 8, 10, 10, 8, 4, 6, 10];
    private static readonly byte[] ClassBits =
        [0x02, 0x02, 0x08, 0x10, 0x20, 0x01, 0x04, 0x10];

    public static byte HitDiceLimitForClass(int classIndex)
    {
        if (classIndex is < 0 or > 7)
        {
            throw new ArgumentOutOfRangeException(nameof(classIndex));
        }

        return HitDiceLimits[classIndex];
    }

    public static sbyte ConstitutionBonus(
        Character character,
        int classIndex)
    {
        ArgumentNullException.ThrowIfNull(character);
        ValidateClassIndex(classIndex);
        var constitution =
            character.Abilities[Ability.Constitution].Current;
        return constitution switch
        {
            3 => -2,
            >= 4 and <= 6 => -1,
            >= 7 and <= 14 => 0,
            15 => 1,
            16 => 2,
            >= 17 and <= 19 =>
                IsMartial(classIndex)
                    ? (sbyte)(constitution - 14)
                    : (sbyte)2,
            _ => throw new ArgumentOutOfRangeException(
                nameof(character),
                constitution,
                "Character-generation Constitution must be 3 through 19."),
        };
    }

    public static sbyte ClassConstitutionBonus(
        Character character,
        int classIndex)
    {
        ArgumentNullException.ThrowIfNull(character);
        ValidateClassIndex(classIndex);
        var constitution =
            character.Abilities[Ability.Constitution].Current;
        var bonus = constitution switch
        {
            3 => -2,
            >= 4 and <= 6 => -1,
            >= 7 and <= 14 => 0,
            15 => 1,
            >= 16 and <= 25 => 2,
            _ => throw new ArgumentOutOfRangeException(
                nameof(character),
                constitution,
                "Constitution must be 3 through 25."),
        };
        if (!IsMartial(classIndex))
        {
            return (sbyte)bonus;
        }

        bonus += constitution switch
        {
            17 => 1,
            18 => 2,
            19 or 20 => 3,
            >= 21 and <= 23 => 4,
            >= 24 and <= 25 => 5,
            _ => 0,
        };
        return (sbyte)bonus;
    }

    public static byte Minimum(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var classCount = 0;
        var bonusTotal = 0;
        var levelTotal = 0;
        for (var classIndex = 0;
             classIndex < character.Progression.ClassLevels.Count;
             classIndex++)
        {
            var level = character.Progression.ClassLevels[classIndex];
            if (level <= 0)
            {
                continue;
            }

            classCount++;
            levelTotal += level;
            if (classIndex is 4 or 7)
            {
                levelTotal++;
            }

            bonusTotal += ClassConstitutionBonus(
                character,
                classIndex);
        }

        RequireClasses(classCount);
        if (bonusTotal < 0)
        {
            return levelTotal > Math.Abs(bonusTotal) + classCount
                ? checked((byte)((levelTotal + bonusTotal) / classCount))
                : (byte)1;
        }

        return checked(
            (byte)((levelTotal + bonusTotal) / classCount));
    }

    public static byte Maximum(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var classCount = 0;
        var total = 0;
        for (var classIndex = 0;
             classIndex < character.Progression.ClassLevels.Count;
             classIndex++)
        {
            var level = character.Progression.ClassLevels[classIndex];
            if (level <= 0)
            {
                continue;
            }

            classCount++;
            if (level < HitDiceLimits[classIndex])
            {
                var bonus = ConstitutionBonus(
                    character,
                    classIndex);
                total += checked(classIndex switch
                {
                    0 => (bonus + 8) *
                        (level + (DeityRules.FollowsGoodGod(character.Identity.Deity) ? 1 : 0)),
                    1 => (bonus + 8) * level,
                    2 or 3 => (bonus + 10) * level,
                    4 => (bonus + 8) * (level + 1),
                    5 => (bonus + 4) * level,
                    6 => (bonus + 6) * level,
                    7 => (bonus + 10) * (level + 1),
                    _ => throw new InvalidOperationException(),
                });
                continue;
            }

            var overCap = level - HitDiceLimits[classIndex] + 1;
            total += classIndex switch
            {
                0 => overCap * 2 + 72,
                1 => 112,
                2 or 3 or 7 => overCap * 3 + 90,
                4 => overCap * 2 + 88,
                5 => overCap + 44,
                6 => overCap * 2 + 60,
                _ => throw new InvalidOperationException(),
            };
        }

        RequireClasses(classCount);
        return checked((byte)(total / classCount));
    }

    public static int RollLevelHitPoints(
        Character character,
        byte classMask,
        byte divisor,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentOutOfRangeException.ThrowIfZero(divisor);
        var sum = 0;
        var bonusSum = 0;
        for (var classIndex = 0; classIndex < 8; classIndex++)
        {
            var level = character.Progression.ClassLevels[classIndex];
            if (level <= 0 ||
                (ClassBits[classIndex] & classMask) == 0)
            {
                continue;
            }

            if (level < HitDiceLimits[classIndex])
            {
                var diceCount =
                    level > 1 ||
                    classIndex == 0 && !DeityRules.FollowsGoodGod(character.Identity.Deity)
                        ? 1
                        : HitDice[classIndex];
                var first = Roll(
                    random,
                    diceCount,
                    HitDieSides[classIndex]);
                var second = Roll(
                    random,
                    diceCount,
                    HitDieSides[classIndex]);
                sum += Math.Max(first, second);
                bonusSum += diceCount *
                    ClassConstitutionBonus(character, classIndex);
            }
            else
            {
                sum = classIndex switch
                {
                    2 or 7 => 3,
                    4 or 0 or 6 => 2,
                    5 => 1,
                    _ => sum,
                };
            }
        }

        var rolledGain = Math.Max(1, sum / divisor);
        var bonusGain = bonusSum / divisor;
        var damageTaken =
            character.MaximumHitPoints - character.CurrentHitPoints;
        character.Progression.RolledHitPoints = checked(
            (byte)(character.Progression.RolledHitPoints + rolledGain));
        character.MaximumHitPoints = checked(
            (byte)(character.MaximumHitPoints + rolledGain + bonusGain));
        character.CurrentHitPoints = checked(
            (byte)(character.MaximumHitPoints - damageTaken));
        return rolledGain + bonusGain;
    }

    public static void RecalculateRolledHitPoints(
        Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var classCount = 0;
        var bonusTotal = 0;
        for (var classIndex = 0; classIndex < 8; classIndex++)
        {
            var level = character.Progression.ClassLevels[classIndex];
            if (level <= 0)
            {
                continue;
            }

            classCount++;
            var bonusLevels = level < HitDiceLimits[classIndex]
                ? level + (classIndex == 4 ? 1 : 0)
                : HitDiceLimits[classIndex] - 1;
            bonusTotal += ConstitutionBonus(character, classIndex) *
                bonusLevels;
        }

        RequireClasses(classCount);
        var bonusAverage = bonusTotal / classCount;
        character.Progression.RolledHitPoints =
            checked((byte)(character.MaximumHitPoints - bonusAverage));
    }

    private static int Roll(
        IRandom random,
        int dice,
        int sides)
    {
        var total = 0;
        for (var die = 0; die < dice; die++)
        {
            total += random.Next(1, sides);
        }

        return total;
    }

    private static bool IsMartial(int classIndex) =>
        classIndex is 2 or 4 or 7;

    private static void ValidateClassIndex(int classIndex)
    {
        if (classIndex is < 0 or > 7)
        {
            throw new ArgumentOutOfRangeException(nameof(classIndex));
        }
    }

    private static void RequireClasses(int classCount)
    {
        if (classCount == 0)
        {
            throw new InvalidOperationException(
                "Hit-point bounds require at least one positive class level.");
        }
    }
}
