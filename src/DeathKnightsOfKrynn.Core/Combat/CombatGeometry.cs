namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>charhlp.pas (DKK): DirTowardTarget, lines 1720-1756.</summary>
public static class CombatGeometry
{
    /// <summary>
    /// The compass direction (0 north, clockwise, to 7) from one cell to another: the first of north, east, south, west
    /// and the four diagonals whose cone holds the other creature. The cones are 618/256 and 106/256 of the cell offsets.
    /// </summary>
    // SOURCE DEFECT: charhlp.pas:1730-1750 adds 1 to the direction until a cone matches and has no check for running past
    // 7; the cones cover every offset, so it does not happen. C# stops with an exception instead of counting on.
    public static byte DirTowardTarget(int x1, int y1, int x2, int y2)
    {
        var deltaX = Math.Abs(x2 - x1);
        var deltaY = Math.Abs(y2 - y1);
        for (byte direction = 0; direction < 8; direction++)
        {
            var found = direction switch
            {
                0 => y2 <= y1 && 618 * deltaX / 256 <= deltaY,
                2 => x2 >= x1 && 106 * deltaX / 256 >= deltaY,
                4 => y2 >= y1 && 618 * deltaX / 256 <= deltaY,
                6 => x2 <= x1 && 106 * deltaX / 256 >= deltaY,
                1 => y2 < y1 && x2 > x1 && 618 * deltaX / 256 >= deltaY && 106 * deltaX / 256 <= deltaY,
                3 => y2 > y1 && x2 > x1 && 618 * deltaX / 256 >= deltaY && 106 * deltaX / 256 <= deltaY,
                5 => y2 > y1 && x2 < x1 && 618 * deltaX / 256 >= deltaY && 106 * deltaX / 256 <= deltaY,
                _ => y2 < y1 && x2 < x1 && 618 * deltaX / 256 >= deltaY && 106 * deltaX / 256 <= deltaY,
            };
            if (found)
            {
                return direction;
            }
        }

        throw new InvalidOperationException("No direction holds the target.");
    }

    /// <summary>charhlp.pas:DirTowardTarget between two creatures' icons' upper-left cells.</summary>
    public static byte DirTowardTarget(RoundCreature from, RoundCreature other) =>
        DirTowardTarget(from.X, from.Y, other.X, other.Y);
}
