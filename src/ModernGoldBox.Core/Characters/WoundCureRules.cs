namespace ModernGoldBox.Core.Characters;

/// <summary>The hit points of a temple's wound cures (CoK temple.pas:135-185, DKK 47-80; Pool of Radiance OVL04.PAS:CureWounds).</summary>
public static class WoundCureRules
{
    /// <summary>
    /// Cure 1 (light, 1d8), 2 (serious, 2d8 + 1) or 3 (critical, 3d8 + 3). <paramref name="roll"/> takes the number of dice
    /// and their sides.
    /// </summary>
    public static int Amount(int kind, Func<byte, byte, int> roll)
    {
        ArgumentNullException.ThrowIfNull(roll);
        return kind switch
        {
            1 => roll(1, 8),
            2 => roll(2, 8) + 1,
            3 => roll(3, 8) + 3,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown wound cure."),
        };
    }
}
