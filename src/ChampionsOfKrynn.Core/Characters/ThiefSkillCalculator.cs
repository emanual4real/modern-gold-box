using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class ThiefSkillCalculator
{
    private static readonly byte[,] SkillTable =
    {
        { 30, 25, 20, 15, 10, 10, 85, 0 },
        { 35, 29, 25, 21, 15, 10, 86, 0 },
        { 40, 33, 30, 27, 20, 15, 87, 0 },
        { 45, 37, 35, 33, 25, 15, 88, 20 },
        { 50, 42, 40, 40, 31, 20, 90, 25 },
        { 55, 47, 45, 47, 37, 20, 92, 30 },
        { 60, 52, 50, 55, 43, 25, 94, 35 },
        { 65, 57, 55, 62, 49, 25, 96, 40 },
        { 70, 62, 60, 70, 56, 30, 98, 45 },
        { 80, 67, 65, 78, 63, 30, 99, 50 },
        { 90, 72, 70, 86, 70, 35, 99, 60 },
        { 100, 77, 75, 94, 77, 35, 99, 65 },
    };

    private static readonly sbyte[,] RaceAdjustments =
    {
        { 0, 10, 15, 0, 0, 0, -10, -5 },
        { 5, -5, 0, 5, 10, 5, 0, 0 },
        { 0, 5, 10, 5, 5, 10, -15, 0 },
        { 10, 0, 0, 0, 5, 0, 0, 0 },
        { 5, 5, 5, 10, 15, 5, -15, -5 },
        { -5, 5, 5, 0, 0, 5, 5, -10 },
        { 0, 0, 0, 0, 0, 0, 0, 0 },
    };

    private static readonly sbyte[,] DexterityAdjustments =
    {
        { -15, -10, -10, -20, -10 },
        { -19, -5, -10, -15, -5 },
        { -5, 0, -5, -10, 0 },
        { 0, 0, 0, -5, 0 },
        { 0, 0, 0, 0, 0 },
        { 0, 0, 0, 0, 0 },
        { 0, 0, 0, 0, 0 },
        { 0, -5, 0, 0, 0 },
        { 5, 10, 0, 5, 5 },
        { 10, 15, 5, 10, 10 },
        { 15, 20, 10, 12, 12 },
    };

    public void Recalculate(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var race = (int)character.Identity.Race;
        if (race is < 0 or > 6)
        {
            throw new ArgumentOutOfRangeException(
                nameof(character),
                character.Identity.Race,
                "Thief skills are not defined for this race.");
        }

        var dexterity = character.Abilities[Ability.Dexterity].Current;
        if (dexterity is < 9 or > 19)
        {
            throw new ArgumentOutOfRangeException(
                nameof(character),
                dexterity,
                "Thief skill Dexterity adjustments require a score from 9 to 19.");
        }

        // PORT DEFECT (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
        var baseLevel = character.Progression.ClassLevels[(int)CharacterClass.Thief];
        var hasSkill1Boost = false;
        var hasAllSkillsBoost = false;
        foreach (var item in character.Inventory)
        {
            if (!item.Equipped ||
                item.Variant is not StandardItemData standard ||
                standard.Special <= 0x80)
            {
                continue;
            }

            var effect = standard.Special & 0x7F;
            hasSkill1Boost |= effect == 11;
            hasAllSkillsBoost |= effect == 2;
            if (hasSkill1Boost || hasAllSkillsBoost)
            {
                break;
            }
        }

        if (baseLevel < 4 && hasAllSkillsBoost)
        {
            baseLevel = 4;
            hasAllSkillsBoost = false;
        }

        if (baseLevel is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(
                nameof(character),
                baseLevel,
                "Thief skill recalculation requires an effective thief level from 1 to 12.");
        }

        var bonus = 0;
        for (var index = 0; index < 8; index++)
        {
            var level = baseLevel;
            if (hasSkill1Boost)
            {
                if (index == 0)
                {
                    if (level < 5)
                    {
                        level = 5;
                    }
                    else
                    {
                        bonus = 5;
                    }
                }
                else if (index == 1)
                {
                    if (level < 7)
                    {
                        level = 7;
                    }
                    else
                    {
                        bonus = 5;
                    }
                }
            }

            var raceAdjustment = RaceAdjustments[race, index];
            var baseValue = SkillTable[level - 1, index];
            var value = baseValue + raceAdjustment + bonus;
            if (index < 5)
            {
                value += DexterityAdjustments[dexterity - 9, index];
            }

            if (hasAllSkillsBoost)
            {
                value += 10;
            }

            character.Runtime.SetThiefSkill(
                index,
                checked((byte)Math.Clamp(
                    value,
                    byte.MinValue,
                    byte.MaxValue)));
        }
    }
}
