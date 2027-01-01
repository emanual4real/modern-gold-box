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
/// line, and for a secret door dots over the whole line. Each is three pixels thick, centered on the wall. Between two drawn
/// cells the wall is two pixels, and the extra pixel is on the right or below, whichever cell marks it.
/// </summary>
public static class AreaMapDoorBars
{
    /// <summary>A door's color.</summary>
    public const byte Yellow = 14;

    /// <summary>The color of a door to another area.</summary>
    public const byte Magenta = 13;

    private const int Cell = 8;
    private const int Thickness = 3;

    /// <summary>
    /// The rectangles of one side's mark, in pixels from the cell's corner; they may lie partly in the next cell.
    /// <paramref name="side"/> is the wall symbol's bit: 1 north, 2 east, 4 south, 8 west. <paramref name="column"/> and
    /// <paramref name="row"/> are the cell's place in a window of <paramref name="cells"/> cells square, whose edge clips
    /// the mark. <paramref name="neighbourDrawn"/> says whether the cell across the side is on the map, so that its wall line
    /// is there too.
    /// </summary>
    public static IEnumerable<(int X, int Y, int Width, int Height)> Of(
        int side, bool dotted, int column, int row, int cells, bool neighbourDrawn)
    {
        var (start, length) = dotted ? (0, Cell) : (Cell / 4, Cell / 2);
        // North and west lines are this cell's pixel 0; south and east its pixel 7, or 8 (the neighbor's 0) when both show.
        var line = side is 2 or 4 ? Cell - (neighbourDrawn ? 1 : 2) : -1;
        var (x, y, width, height) = side switch
        {
            1 or 4 => (start, line, length, Thickness),
            2 or 8 => (line, start, Thickness, length),
            _ => throw new ArgumentOutOfRangeException(nameof(side)),
        };

        // Clip to the window.
        var left = Math.Max(x, -column * Cell);
        var top = Math.Max(y, -row * Cell);
        width = Math.Min(x + width, (cells - column) * Cell) - left;
        height = Math.Min(y + height, (cells - row) * Cell) - top;
        if (!dotted)
        {
            yield return (left, top, width, height);
            yield break;
        }

        // Every other pixel along the line.
        for (var at = 0; at < Cell; at += 2)
        {
            yield return side is 1 or 4 ? (at, top, 1, height) : (left, at, width, 1);
        }
    }
}
