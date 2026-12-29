namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The group of monsters a script adds to the coming fight, the same in Champions of Krynn (eclvm.pas, EclLoadMonster),
/// Death Knights of Krynn (eclvm.pas:446-472) and Pool of Radiance (OVL03.PAS:440-541).
/// </summary>
public static class MonsterGroupRules
{
    public const int MaximumMonsters = 63;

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
