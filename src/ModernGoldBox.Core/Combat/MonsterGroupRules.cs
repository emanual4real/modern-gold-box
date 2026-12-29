namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The group of monsters a script adds to the coming fight, the same in Champions of Krynn (eclvm.pas, EclLoadMonster),
/// Death Knights of Krynn (eclvm.pas:446-472) and Pool of Radiance (OVL03.PAS:440-541).
/// </summary>
public static class MonsterGroupRules
{
    public const int MaximumMonsters = 63;

    /// <summary>
    /// An enemy's hit points at a difficulty from 1 (Novice) to 5 (Champion): scaled by (difficulty + 1) / 4 as it is loaded,
    /// and both 1 if either becomes 0; any other difficulty changes nothing. Champions of Krynn (eclvm.pas:258-265) and
    /// Death Knights of Krynn (eclvm.pas:405-415); Pool of Radiance takes it from them.
    /// </summary>
    // SOURCE DEFECT: CoK eclvm.pas:259-260 and DKK eclvm.pas:410-413 store the product back in the Byte hit points, so at
    // difficulty 5 an enemy with more than 170 wraps (255 becomes 126). Kept.
    public static (byte Current, byte Maximum) HitPoints(byte current, byte maximum, int difficulty)
    {
        if (difficulty is < 1 or > 5)
        {
            return (current, maximum);
        }
        var scaledCurrent = unchecked((byte)(current * (difficulty + 1) / 4));
        var scaledMaximum = unchecked((byte)(maximum * (difficulty + 1) / 4));
        return scaledCurrent == 0 || scaledMaximum == 0 ? ((byte)1, (byte)1) : (scaledCurrent, scaledMaximum);
    }

    /// <summary>How many join: at least one, and no more than there is room for.</summary>
    public static int Size(int requested, int loaded) =>
        loaded >= MaximumMonsters ? 0 : Math.Clamp(requested, 1, MaximumMonsters - loaded);

    /// <summary>The loaded monster and its copies.</summary>
    /// <param name="copy">Copies the monster. The games link a copy's items and effects newest first, so it reverses
    /// them.</param>
    public static IReadOnlyList<T> Group<T>(T first, int size, Func<T, T> copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        var group = new List<T> { first };
        while (group.Count < size)
        {
            group.Add(copy(first));
        }
        return group;
    }
}
