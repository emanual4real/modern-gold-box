namespace ChampionsOfKrynn.Core.Combat;

public static class CombatGeometry
{
    public static int ChebyshevDistance(
        CombatPosition first,
        CombatPosition second) =>
        Math.Max(
            Math.Abs(first.X - second.X),
            Math.Abs(first.Y - second.Y));

    public static CombatFacing DirectionToward(
        CombatPosition from,
        CombatPosition to)
    {
        var x1 = from.X;
        var y1 = from.Y;
        var x2 = to.X;
        var y2 = to.Y;
        if (x1 == x2 && y1 == y2)
        {
            return CombatFacing.North;
        }

        var deltaX = Math.Abs(x2 - x1);
        var deltaY = Math.Abs(y2 - y1);
        foreach (var direction in Enum.GetValues<CombatFacing>())
        {
            var steep = 618 * deltaX / 256;
            var shallow = 106 * deltaX / 256;
            var found = direction switch
            {
                CombatFacing.North =>
                    y2 <= y1 && steep <= deltaY,
                CombatFacing.East =>
                    x2 >= x1 && shallow >= deltaY,
                CombatFacing.South =>
                    y2 >= y1 && steep <= deltaY,
                CombatFacing.West =>
                    x2 <= x1 && shallow >= deltaY,
                CombatFacing.NorthEast =>
                    y2 < y1 && x2 > x1 &&
                    steep >= deltaY && shallow <= deltaY,
                CombatFacing.SouthEast =>
                    y2 > y1 && x2 > x1 &&
                    steep >= deltaY && shallow <= deltaY,
                CombatFacing.SouthWest =>
                    y2 > y1 && x2 < x1 &&
                    steep >= deltaY && shallow <= deltaY,
                CombatFacing.NorthWest =>
                    y2 < y1 && x2 < x1 &&
                    steep >= deltaY && shallow <= deltaY,
                _ => false,
            };
            if (found)
            {
                return direction;
            }
        }

        throw new InvalidOperationException(
            "The direction could not be resolved.");
    }

    public static CombatFacing Opposite(CombatFacing facing) =>
        (CombatFacing)(((byte)facing + 4) & 7);

    public static byte FacingAngle(CombatFacing first, CombatFacing second)
    {
        var difference = ((byte)second - (byte)first + 8) & 7;
        return checked((byte)Math.Min(difference, 8 - difference));
    }
}
