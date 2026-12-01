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
        var deltaX = to.X - from.X;
        var deltaY = to.Y - from.Y;
        if (deltaX == 0 && deltaY == 0)
        {
            throw new ArgumentException("A direction requires distinct positions.");
        }

        var x = Math.Sign(deltaX);
        var y = Math.Sign(deltaY);
        return (x, y) switch
        {
            (0, -1) => CombatFacing.North,
            (1, -1) => CombatFacing.NorthEast,
            (1, 0) => CombatFacing.East,
            (1, 1) => CombatFacing.SouthEast,
            (0, 1) => CombatFacing.South,
            (-1, 1) => CombatFacing.SouthWest,
            (-1, 0) => CombatFacing.West,
            (-1, -1) => CombatFacing.NorthWest,
            _ => throw new InvalidOperationException("The direction could not be resolved."),
        };
    }

    public static CombatFacing Opposite(CombatFacing facing) =>
        (CombatFacing)(((byte)facing + 4) & 7);

    public static byte FacingAngle(CombatFacing first, CombatFacing second)
    {
        var difference = ((byte)second - (byte)first + 8) & 7;
        return checked((byte)Math.Min(difference, 8 - difference));
    }
}
