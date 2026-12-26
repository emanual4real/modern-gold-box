namespace Krynn.Core.Characters;

/// <summary>The hit points a level is worth: CoK chargen.pas:RollFirstLevelHp and DKK viewchar.pas:AdjustLevelHitPoints.</summary>
public static class LevelHitPoints
{
    /// <summary>
    /// The classes in <paramref name="classMask"/> roll twice and keep the better, or give a fixed gain from their fixed-gain level;
    /// the sum and the Constitution bonus of the rolls are shared among <paramref name="divisor"/> classes.
    /// </summary>
    /// <returns>The hit points rolled (at least 1) and the Constitution bonus, which may be negative.</returns>
    // SOURCE DEFECT: CoK chargen.pas:1644-1647, DKK viewchar.pas:1318 a fixed gain replaces the running total rather than adding
    // to it; kept as it is.
    // DECIDED (user, 2026-12-26): CoK chargen.pas:1619 and 1651, DKK viewchar.pas:1287 and 1328 keep the Constitution bonus in a
    // Byte, so a negative bonus divided among classes gains about 127 hit points; the port divides it as a signed number.
    public static (int Rolled, int Bonus) Roll(
        IReadOnlyList<sbyte> levels,
        byte classMask,
        byte divisor,
        bool followsGoodGod,
        Func<int, sbyte> constitutionBonus,
        Func<byte, byte, int> roll)
    {
        ArgumentOutOfRangeException.ThrowIfZero(divisor);
        var total = 0;
        var bonus = 0;
        for (var index = 0; index < 8; index++)
        {
            var level = levels[index];
            if (level <= 0 || (KrynnClassTables.TrainingClassBits[index] & classMask) == 0)
            {
                continue;
            }

            if (level < KrynnClassTables.FirstFixedHpLevel[index])
            {
                var dice = level > 1 || (index == (int)CharacterClass.Cleric && !followsGoodGod)
                    ? (byte)1
                    : KrynnClassTables.FirstLevelHitDice[index];
                var first = roll(dice, KrynnClassTables.HitDieSides[index]);
                var second = roll(dice, KrynnClassTables.HitDieSides[index]);
                total += Math.Max(first, second);
                bonus += dice * constitutionBonus(index);
            }
            else
            {
                total = (CharacterClass)index switch
                {
                    CharacterClass.Fighter or CharacterClass.Paladin or CharacterClass.Knight => 3,
                    CharacterClass.Ranger or CharacterClass.Cleric or CharacterClass.Thief => 2,
                    CharacterClass.Mage => 1,
                    _ => total,
                };
            }
        }

        return (Math.Max(1, total / divisor), bonus / divisor);
    }
}
