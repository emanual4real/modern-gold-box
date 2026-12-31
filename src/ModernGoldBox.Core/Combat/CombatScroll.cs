namespace ModernGoldBox.Core.Combat;

/// <summary>cbtmap.pas:ScrollView and ViewCoordsValid: how the 7 by 7 view moves over the arena.</summary>
public static class CombatScroll
{
    /// <summary>The cell beside one in a direction (gdconsts.pas:directionX and directionY).</summary>
    public static (int X, int Y) Beside(int x, int y, GridDirection direction)
    {
        ReadOnlySpan<sbyte> across = [0, 1, 1, 1, 0, -1, -1, -1];
        ReadOnlySpan<sbyte> down = [-1, -1, 0, 1, 1, 1, 0, -1];
        return (x + across[(int)direction & 7], y + down[(int)direction & 7]);
    }

    /// <summary>CbtMap.ViewCoordsValid: a cell of the 7 by 7 view.</summary>
    public static bool ViewCoordsValid(int x, int y) => x is >= 0 and <= 6 && y is >= 0 and <= 6;

    /// <summary>
    /// Whether the view is rebuilt for a cell: it is more than <paramref name="delta"/> cells from the middle on either axis. A delta of
    /// 255 always rebuilds.
    /// </summary>
    public static bool Moves(int originX, int originY, int x, int y, byte delta) =>
        delta == 255 || Math.Abs(x - (originX + 3)) > delta || Math.Abs(y - (originY + 3)) > delta;

    /// <summary>
    /// The view's upper-left cell after scrolling toward a cell: each axis whose coordinate lies outside the box moves its middle to the
    /// cell, kept 3 cells inside the arena.
    /// </summary>
    public static (int X, int Y) Toward(int originX, int originY, int x, int y, byte delta)
    {
        if (!Moves(originX, originY, x, y, delta))
        {
            return (originX, originY);
        }

        var reach = delta == 255 ? 0 : delta;
        return (Axis(originX + 3, x, reach, 46) - 3, Axis(originY + 3, y, reach, 21) - 3);
    }

    private static int Axis(int middle, int target, int reach, int highest)
    {
        if (target < middle - reach)
        {
            while (target < middle && middle > 3)
            {
                middle--;
            }
        }
        else if (target > middle + reach)
        {
            while (target > middle && middle < highest)
            {
                middle++;
            }
        }

        return middle;
    }
}
