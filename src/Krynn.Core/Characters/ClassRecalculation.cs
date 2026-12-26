using Krynn.Core.Deities;
using Krynn.Core.Knights;
using Krynn.Core.Moons;

namespace Krynn.Core.Characters;

/// <summary>The values CoK and DKK classcal.pas:RecalcClassStats take from the class levels.</summary>
/// <param name="AttackRate">The half-attacks the classes give; null when none does, which leaves the character's rate.</param>
public readonly record struct ClassStats(byte Thac0, byte? AttackRate, byte ClassMask, sbyte HighestLevel);

/// <summary>The spell slots by cast class (cleric, druid, none, mage) and spell level 1 to 8.</summary>
/// <param name="Slots">[cast class, spell level]; level 0 is not used.</param>
/// <param name="LearnsClericSpells">A class that knows every cleric spell of the levels it has slots in gave slots.</param>
public readonly record struct SpellSlotCalculation(byte[,] Slots, bool LearnsClericSpells);

/// <summary>The rules of CoK and DKK classcal.pas. Both games take DKK's where the two differ.</summary>
public static class ClassRecalculation
{
    private const int Cleric = (int)CharacterClass.Cleric;
    private const int Thief = (int)CharacterClass.Thief;

    /// <summary>CoK classcal.pas:172-232, DKK classcal.pas:145-191.</summary>
    // DECIDED (user, 2026-12-26): CoK classcal.pas:189-190 only ever raise levelHighest; DKK works it out again, and so does CoK.
    public static ClassStats Calculate(IReadOnlyList<sbyte> levels, sbyte deity, Race race)
    {
        byte thac0 = 0;
        byte? attackRate = null;
        byte classMask = 0;
        sbyte highest = 0;
        for (var index = 0; index < 8; index++)
        {
            var level = levels[index];
            if (level is >= 0 and <= 18)
            {
                thac0 = Math.Max(thac0, KrynnClassTables.Thac0[index][level]);
            }

            highest = Math.Max(highest, level);
            if (level > 0)
            {
                classMask = unchecked((byte)(classMask + KrynnNames.ClassMaskBits[index]));
            }

            // Class by class, so a later class at 7 to 12 overwrites a 4 from an earlier class above 12.
            if ((CharacterClass)index is CharacterClass.Fighter or CharacterClass.Knight or CharacterClass.Paladin && level > 6)
            {
                attackRate = level > 12 ? (byte)4 : (byte)3;
            }
            else if ((CharacterClass)index == CharacterClass.Ranger && level > 7)
            {
                attackRate = 3;
            }
        }

        if (DeityRules.Thac0Bonus(deity, race is Race.MountainDwarf or Race.HillDwarf) > 0)
        {
            thac0++;
        }

        return new(thac0, attackRate, classMask, highest);
    }

    /// <summary>CoK classcal.pas:84-170, DKK classcal.pas:41-143: the slots; the spells learned stay with each game.</summary>
    // DECIDED (user, 2026-12-26): CoK gdconsts.pas progression row 8 gives Red and Black Robe mages one more slot than DKK's at
    // class levels 4 to 6; both games use DKK's table.
    /// <param name="lastGainLevel">The last class level the game's progression table gains slots at (CoK 8, DKK 18).</param>
    /// <param name="rangerGains">Whether Rangers gain slots; CoK's Ranger row is empty (gdconsts.pas:1060-1062).</param>
    public static SpellSlotCalculation SpellSlots(
        IReadOnlyList<sbyte> levels, sbyte deity, byte knightOrder, byte robeOrder, byte wisdom,
        int lastGainLevel = 18, bool rangerGains = true)
    {
        var slots = new byte[4, 9];
        var learns = false;
        for (var index = 0; index < 8; index++)
        {
            int level = levels[index];
            if (level <= 0)
            {
                continue;
            }

            switch ((CharacterClass)index)
            {
                case CharacterClass.Cleric:
                    ClericSlots(slots, Math.Min(level, lastGainLevel), deity, wisdom);
                    learns = true;
                    break;
                case CharacterClass.Paladin when level > 8:
                    Add(slots, 0, 10, 9, level, 1, 4);
                    learns = true;
                    break;
                case CharacterClass.Knight when level > 5 && KnightRules.SpellProgressionRow(knightOrder) is { } row:
                    Add(slots, 0, row, 6, Math.Min(level, lastGainLevel), 1, 7);
                    learns = true;
                    break;
                case CharacterClass.Ranger when level > 7 && rangerGains:
                    Add(slots, 1, 6, 8, level, 1, 4);
                    Add(slots, 3, 6, 8, level, 5, 8, 4);
                    break;
                case CharacterClass.Mage:
                    unchecked { slots[3, 1]++; }
                    Add(slots, 3, RobeRules.MageProgressionRow(robeOrder), 2, Math.Min(level, lastGainLevel), 1, 8);
                    break;
            }
        }

        return new(slots, learns);
    }

    // CoK classcal.pas:234-256, DKK classcal.pas:193-215: one first-level slot (two for a deity above 4), the progression, then
    // Wisdom's extra slots in the levels that have one.
    private static void ClericSlots(byte[,] slots, int level, sbyte deity, byte wisdom)
    {
        var progression = (int)DeityRules.ProgressionIndex(deity);
        slots[0, 1] = (byte)(progression == 0 ? 1 : 2);
        Add(slots, 0, progression, 2, level, 1, 7);
        foreach (var (threshold, spellLevel) in (ReadOnlySpan<(int, int)>)[(12, 1), (13, 1), (14, 2), (15, 2), (16, 3), (17, 4)])
        {
            if (wisdom > threshold && slots[0, spellLevel] > 0)
            {
                unchecked { slots[0, spellLevel]++; }
            }
        }
    }

    // Adds progression columns first..last for the class levels firstLevel..level, column j going to spell level j - shift.
    private static void Add(
        byte[,] slots, int castClass, int progression, int firstLevel, int level, int first, int last, int shift = 0)
    {
        var gains = KrynnClassTables.ClassProgression[progression].SpellSlots;
        for (var k = firstLevel; k <= level && k - 2 < gains.Length; k++)
        {
            for (var j = first; j <= last; j++)
            {
                unchecked { slots[castClass, j - shift] += gains[k - 2][j - 1]; }
            }
        }
    }

    /// <summary>
    /// CoK classcal.pas:307-356, DKK classcal.pas:262-275: the base for the thief level plus the race adjustment, and for skills 1
    /// to 5 Dexterity's. <paramref name="skill"/> counts from 0. A value outside the tables adds nothing.
    /// </summary>
    public static int ThiefSkill(int level, int skill, Race race, int dexterity) =>
        (level is >= 1 and <= 18 ? KrynnClassTables.ThiefSkillBase[level - 1][skill] : 0)
        + ((int)race is >= 0 and <= 6 ? KrynnClassTables.ThiefSkillRaceAdjust[(int)race][skill] : 0)
        + (skill < 5 && dexterity is >= 9 and <= 19 ? KrynnClassTables.ThiefSkillDexterityAdjust[dexterity - 9][skill] : 0);

    /// <summary>A thief skill as the character keeps it.</summary>
    // DECIDED (user, 2026-12-26): DKK classcal.pas:262-275 store a total below 0 in a Byte, which wraps to about 250; both games
    // store 0, as CoK does (replaces the earlier decision CC-D3).
    public static byte StoredThiefSkill(int value) => (byte)Math.Clamp(value, byte.MinValue, byte.MaxValue);
}
