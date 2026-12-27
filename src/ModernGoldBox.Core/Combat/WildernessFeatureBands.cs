namespace ModernGoldBox.Core.Combat;

/// <summary>
/// How often each of the five kinds of feature is scattered over a wilderness arena
/// (combatst.pas:ScatterFeatures, CoK 463-475, DKK 418-430). The tiles each kind places are the game's.
/// </summary>
public static class WildernessFeatureBands
{
    /// <summary>
    /// The chances, in percent, for a terrain class: its bits score the ground, and the score picks a row. Null for a score
    /// outside every row, which scatters nothing.
    /// </summary>
    public static (int First, int Second, int Third, int Fourth, int Fifth)? For(byte terrainClass)
    {
        var score = 50;
        if ((terrainClass & 0x10) != 0)
        {
            score += 10;
        }

        if ((terrainClass & 0x20) != 0)
        {
            score += 30;
        }

        if ((terrainClass & 0x40) != 0)
        {
            score += 20;
        }

        if ((terrainClass & 0x04) != 0)
        {
            score -= 10;
        }

        if ((terrainClass & 0x02) != 0)
        {
            score -= 20;
        }

        if ((terrainClass & 0x80) != 0)
        {
            score -= 50;
        }

        return score switch
        {
            >= -30 and <= 9 => (0, 0, 0, 30, 15),
            >= 10 and <= 29 => (0, 1, 5, 20, 10),
            >= 30 and <= 69 => (0, 2, 5, 10, 5),
            >= 70 and <= 89 => (10, 2, 10, 10, 1),
            >= 90 and <= 110 => (15, 5, 15, 10, 1),
            _ => null,
        };
    }
}
