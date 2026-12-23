using Krynn.Core.Combat;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// charhlp.pas (DKK): DirTowardTarget, lines 1720-1756, as DKK's byte directions. The cone test is the shared
/// <see cref="CombatGeometry.DirectionToward"/>; the SOURCE DEFECT note on it applies here too (1730-1750).
/// </summary>
public static class CombatDirections
{
    /// <summary>The compass direction (0 north, clockwise, to 7) from one cell to another.</summary>
    public static byte DirTowardTarget(int x1, int y1, int x2, int y2) =>
        (byte)CombatGeometry.DirectionToward(x1, y1, x2, y2);

    public static byte DirTowardTarget(RoundCreature from, RoundCreature other) =>
        DirTowardTarget(from.X, from.Y, other.X, other.Y);
}
