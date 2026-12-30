namespace ModernGoldBox.Presentation;

/// <summary>What the area map marks on one side of a cell.</summary>
public enum AreaMapSide
{
    /// <summary>The wall symbol alone: no wall, a solid wall, or a secret door the party does not know of.</summary>
    Plain,

    /// <summary>A door.</summary>
    Door,

    /// <summary>A secret door the party knows of.</summary>
    SecretDoor,

    /// <summary>A door that leads to another area.</summary>
    Exit,

    /// <summary>A secret door the party knows of that leads to another area.</summary>
    SecretExit,
}

/// <summary>
/// The marks of the area map's doors, a port addition (user, CoK and PoR): a bar over the middle half of the side's wall
/// line, and for a secret door dots over the whole line.
/// </summary>
public static class AreaMapDoorBars
{
    /// <summary>A door's color.</summary>
    public const byte Yellow = 14;

    /// <summary>The color of a door to another area.</summary>
    public const byte Magenta = 13;

    private const int Cell = 8;

    /// <summary>
    /// The rectangles of one side's mark, in pixels from the cell's corner. <paramref name="side"/> is the wall symbol's
    /// bit: 1 north, 2 east, 4 south, 8 west.
    /// </summary>
    public static IEnumerable<(int X, int Y, int Width, int Height)> Of(int side, bool dotted)
    {
        var (x, y, width, height) = side switch
        {
            1 => (Cell / 4, 0, Cell / 2, 1),
            2 => (Cell - 1, Cell / 4, 1, Cell / 2),
            4 => (Cell / 4, Cell - 1, Cell / 2, 1),
            8 => (0, Cell / 4, 1, Cell / 2),
            _ => throw new ArgumentOutOfRangeException(nameof(side)),
        };
        if (!dotted)
        {
            yield return (x, y, width, height);
            yield break;
        }

        // Every other pixel of the line the bar lies on.
        for (var at = 0; at < Cell; at += 2)
        {
            yield return height == 1 ? (at, y, 1, 1) : (x, at, 1, 1);
        }
    }
}
