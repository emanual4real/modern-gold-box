namespace ModernGoldBox.Core.Combat;

/// <summary>
/// types.pas (DKK):TCloudNode: a spell cloud on the arena, its own record counted down each round
/// (<see cref="CombatClouds.CountDown"/>). Both Krynn games keep their clouds this way (decision MG-5, user, 2026-12-24);
/// each game paints the covered cells on its own arena.
/// </summary>
public class CombatCloud
{
    /// <summary>A cloud that dispelling has marked to go at once.</summary>
    public const sbyte Dispelled = -1;

    // gdconsts.pas (DKK) patchDir: the center, then clockwise from east. A Stinking Cloud is the first 4 cells (CoK
    // cloudDirs: center, east, southeast, south), a Cloudkill all 9.
    private static readonly (int X, int Y)[] Patch =
        [(0, 0), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1)];

    /// <param name="cellCount">4 (Stinking Cloud) or 9 (Cloudkill).</param>
    public CombatCloud(int x, int y, int cellCount, byte casterLevel)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cellCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cellCount, Patch.Length);
        X = x;
        Y = y;
        CellCount = cellCount;
        CasterLevel = casterLevel;
        Countdown = unchecked((sbyte)casterLevel);
    }

    public int X { get; }

    public int Y { get; }

    public int CellCount { get; }

    /// <summary>covered[1..9]: where the cloud reached.</summary>
    public bool[] Covered { get; } = new bool[9];

    /// <summary>countdown: rounds left, starting at the caster level.</summary>
    public sbyte Countdown { get; set; }

    public byte CasterLevel { get; }

    /// <summary>The cell the cloud's cell <paramref name="index"/> (0 the center) lies on; it may be off the arena.</summary>
    public GridPoint Cell(int index) => new(X + Patch[index].X, Y + Patch[index].Y);
}

/// <summary>fxengine.pas (DKK) CountDownAreaEffects, lines 1127-1183: which clouds go.</summary>
public static class CombatClouds
{
    /// <summary>
    /// Removes the clouds that have run out and returns them in list order. With <paramref name="immediate"/> only
    /// dispelled clouds go and none count down; otherwise a cloud goes at 1 or less and the others count down by 1.
    /// </summary>
    public static IReadOnlyList<TCloud> CountDown<TCloud>(List<TCloud> clouds, bool immediate)
        where TCloud : CombatCloud
    {
        ArgumentNullException.ThrowIfNull(clouds);
        var removed = new List<TCloud>();
        foreach (var cloud in clouds)
        {
            if (immediate ? cloud.Countdown == CombatCloud.Dispelled : cloud.Countdown <= 1)
            {
                removed.Add(cloud);
            }
            else if (!immediate)
            {
                cloud.Countdown--;
            }
        }

        clouds.RemoveAll(removed.Contains);
        return removed;
    }
}
