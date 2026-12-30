namespace ModernGoldBox.Core.Characters;

/// <summary>
/// The hit point rules of a level: CoK chargen.pas:RollFirstLevelHp and DKK viewchar.pas:AdjustLevelHitPoints and
/// ClassConHpBonus. Pool of Radiance uses them too (see its HitPoints).
/// </summary>
public static class HitDieRules
{
    /// <summary>The dice are rolled twice and the better total is kept.</summary>
    public static int BetterOfTwo(byte dice, byte sides, Func<byte, byte, int> roll)
    {
        ArgumentNullException.ThrowIfNull(roll);
        var first = roll(dice, sides);
        var second = roll(dice, sides);
        return Math.Max(first, second);
    }

    /// <summary>
    /// The Constitution bonus of one hit die: -2 to +2 for every class, and more above 16 for a fighting class. A score
    /// outside 3..25 gives nothing.
    /// </summary>
    public static sbyte ConstitutionBonus(int constitution, bool fightingClass)
    {
        var bonus = constitution switch
        {
            3 => -2,
            >= 4 and <= 6 => -1,
            15 => 1,
            >= 16 and <= 25 => 2,
            _ => 0,
        };
        if (fightingClass)
        {
            bonus += constitution switch
            {
                17 => 1,
                18 => 2,
                19 or 20 => 3,
                >= 21 and <= 23 => 4,
                24 or 25 => 5,
                _ => 0,
            };
        }

        return (sbyte)bonus;
    }
}
