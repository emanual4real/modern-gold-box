using ModernGoldBox.Core;

namespace Krynn.Core.Combat;

/// <summary>
/// Combat-grid direction math the Krynn games share (charhlp.pas DirTowardTarget in CoK, line 1743, and DKK, line 1720:
/// the same cone test with the same constants, c_dir.pas OCTANT_STEEP 618 and OCTANT_SHALLOW 106).
/// </summary>
public static class CombatGeometry
{
    /// <summary>c_dir.pas OCTANT_STEEP: the slope of the cone edges toward the diagonals, over 256.</summary>
    private const int Steep = 618;

    /// <summary>c_dir.pas OCTANT_SHALLOW.</summary>
    private const int Shallow = 106;

    /// <summary>The larger of the two axis distances between two cells.</summary>
    public static int ChebyshevDistance(int x1, int y1, int x2, int y2) =>
        Math.Max(Math.Abs(x1 - x2), Math.Abs(y1 - y2));

    /// <summary>The facing from (x1, y1) toward (x2, y2); north for the same cell.</summary>
    public static GridDirection DirectionToward(int x1, int y1, int x2, int y2)
    {
        var deltaX = Math.Abs(x2 - x1);
        var deltaY = Math.Abs(y2 - y1);
        var steep = Steep * deltaX / 256;
        var shallow = Shallow * deltaX / 256;
        foreach (var direction in Enum.GetValues<GridDirection>())
        {
            var found = direction switch
            {
                GridDirection.North => y2 <= y1 && steep <= deltaY,
                GridDirection.East => x2 >= x1 && shallow >= deltaY,
                GridDirection.South => y2 >= y1 && steep <= deltaY,
                GridDirection.West => x2 <= x1 && shallow >= deltaY,
                GridDirection.NorthEast => y2 < y1 && x2 > x1 && steep >= deltaY && shallow <= deltaY,
                GridDirection.SouthEast => y2 > y1 && x2 > x1 && steep >= deltaY && shallow <= deltaY,
                GridDirection.SouthWest => y2 > y1 && x2 < x1 && steep >= deltaY && shallow <= deltaY,
                GridDirection.NorthWest => y2 < y1 && x2 < x1 && steep >= deltaY && shallow <= deltaY,
                _ => false,
            };
            if (found)
            {
                return direction;
            }
        }

        // SOURCE DEFECT: charhlp.pas:1743-1784 (CoK) and 1720-1755 (DKK) add 1 to the direction until a cone matches and
        // have no check for running past 7; the cones cover every offset, so it does not happen. C# stops with an
        // exception instead of counting on (a difference the move from Pascal requires: the loop would read past the table).
        throw new InvalidOperationException("The direction could not be resolved.");
    }

    public static GridDirection Opposite(GridDirection facing) => (GridDirection)(((byte)facing + 4) & 7);

    /// <summary>The angle between two facings, 0 to 4.</summary>
    public static byte FacingAngle(GridDirection first, GridDirection second)
    {
        var difference = ((byte)second - (byte)first + 8) & 7;
        return checked((byte)Math.Min(difference, 8 - difference));
    }
}
