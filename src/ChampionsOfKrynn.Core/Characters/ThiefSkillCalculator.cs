using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class ThiefSkillCalculator
{
    // The tables are shared with Death Knights of Krynn (Krynn.Core.Characters.KrynnClassTables); this game reads thief levels 1 to 12.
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

            var raceAdjustment = KrynnClassTables.ThiefSkillRaceAdjust[race][index];
            var baseValue = KrynnClassTables.ThiefSkillBase[level - 1][index];
            var value = baseValue + raceAdjustment + bonus;
            if (index < 5)
            {
                value += KrynnClassTables.ThiefSkillDexterityAdjust[dexterity - 9][index];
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
