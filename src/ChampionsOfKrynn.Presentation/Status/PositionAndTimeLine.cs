namespace ChampionsOfKrynn.Presentation.Status;

/// <summary>
/// The text of charhlp.pas:PrintPositionAndTime, lines 1562-1598, drawn
/// light green at column 17, row 15 of the view frame.
/// Unimplemented: the debug marker of lines 1591-1592; the port has no
/// debug mode.
/// </summary>
public static class PositionAndTimeLine
{
    public const int Column = 17;
    public const int Row = 15;

    // gdconsts.pas:dirNames, lines 419-420.
    private static readonly string[] DirectionNames =
    [
        "N", "NE", "E", "SE", "S", "SW", "W", "NW",
    ];

    public static string Format(
        int mapX,
        int mapY,
        byte facing,
        byte facingOffset,
        bool view3d,
        bool areaLocked,
        long hours,
        long minutes,
        PositionAndTimeSuffix suffix)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(hours);
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        // Lines 1583-1588: the direction index is a Byte, so the sum
        // wraps, and only one 8 is taken off.
        var directionIndex = view3d
            ? unchecked((byte)(facingOffset * 2 + facing))
            : unchecked((byte)(facing + facingOffset));
        if (directionIndex >= 8)
        {
            directionIndex -= 8;
        }
        if (directionIndex >= DirectionNames.Length)
        {
            // The source then reads past dirNames; there is no defined
            // text to reproduce.
            throw new ArgumentOutOfRangeException(
                nameof(facingOffset),
                $"Facing {facing} with offset {facingOffset} has no direction name.");
        }
        // Lines 1581-1582: Uint8Str of the map coordinates.
        var coordinates = areaLocked
            ? string.Empty
            : $"{unchecked((byte)mapX)},{unchecked((byte)mapY)} ";
        // Lines 1575-1580: each part is padded to at least two digits.
        var text =
            $"{coordinates}{DirectionNames[directionIndex]} " +
            $"{hours:00}:{minutes:00}";
        return suffix switch
        {
            PositionAndTimeSuffix.Camping => text + " camping",
            PositionAndTimeSuffix.Search => text + " search",
            _ => text,
        };
    }
}
