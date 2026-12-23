namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>pathing.pas (DKK): the direction test and the sign helper. The stepper itself is ModernGoldBox.Core.GridPathStepper.</summary>
public static class PathingRules
{
    private const byte AnyDirection = 255;
    private const int Center = 8;
    private static readonly int[] DirectionX = [0, 1, 1, 1, 0, -1, -1, -1, 0];
    private static readonly int[] DirectionY = [-1, -1, 0, 1, 1, 1, 0, -1, 0];

    /// <summary>pathing.pas:SignOf: -1, 0 or 1.</summary>
    public static int SignOf(int v) => Math.Sign(v);

    /// <summary>
    /// pathing.pas:IsDirToward: whether a direction leads from one arena cell toward another (the target in the 90-degree cone around the
    /// cell one step away). False when a cell is off the 50x25 arena.
    /// </summary>
    // DECIDED (user, 2026-12-23, Keep; the source's unset or out-of-range read gets a defined result in C#): pathing.pas:IsDirToward leaves the result unset for a direction from 9 to 254; it reads False here.
    public static bool IsDirToward(int x, int y, int tx, int ty, byte dir)
    {
        if (x < 0 || x > 49 || y < 0 || y > 24 || tx < 0 || tx > 49 || ty < 0 || ty > 24)
        {
            return false;
        }
        var d = dir == AnyDirection ? Center : dir;
        if (d > Center)
        {
            return false;
        }
        var nx = x + DirectionX[d];
        var ny = y + DirectionY[d];
        if ((x == tx && y == ty) || (nx == tx && ny == ty))
        {
            return true;
        }
        return d switch
        {
            0 => (tx >= nx && ty <= nx - tx + ny) || (tx <= nx && ty <= tx - nx + ny),
            1 => (tx >= nx && ty <= nx - tx + ny) || (tx >= nx + ny - ty && ty <= ny),
            2 => (tx >= nx + ny - ty && ty <= ny) || (tx >= nx + ty - ny && ty >= ny),
            3 => (tx >= nx + ty - ny && ty >= ny) || (tx >= nx && ty >= tx - nx + ny),
            4 => (tx >= nx && ty >= tx - nx + ny) || (tx <= nx && ty >= nx - tx + ny),
            5 => (tx <= nx && ty >= nx - tx + ny) || (tx <= nx + ny - ty && ty >= ny),
            6 => (tx <= nx + ny - ty && ty >= ny) || (tx <= nx + ty - ny && ty <= ny),
            7 => (tx <= nx + ty - ny && ty <= ny) || (tx <= nx && ty <= tx - nx + ny),
            _ => true,
        };
    }
}
