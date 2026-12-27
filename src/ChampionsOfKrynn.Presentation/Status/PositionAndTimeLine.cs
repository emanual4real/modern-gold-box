using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Status;

/// <summary>
/// The text of charhlp.pas:PrintPositionAndTime, lines 1562-1598, drawn
/// light green at column 17, row 15 of the view frame.
/// Unimplemented: the debug marker of lines 1591-1592; the port has no
/// debug mode.
/// </summary>
public static class PositionAndTimeLine
{
    public const int Column = LocationLine.Column;
    public const int Row = LocationLine.Row;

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
        if (directionIndex >= 8)
        {
            // The source then reads past dirNames; there is no defined
            // text to reproduce.
            throw new ArgumentOutOfRangeException(
                nameof(facingOffset),
                $"Facing {facing} with offset {facingOffset} has no direction name.");
        }
        // Lines 1575-1582: the map coordinates as Uint8Str, the hour and minute padded to two digits.
        return LocationLine.Format(
            unchecked((byte)mapX), unchecked((byte)mapY), directionIndex, hours, minutes, areaLocked,
            camping: suffix == PositionAndTimeSuffix.Camping, searching: suffix == PositionAndTimeSuffix.Search);
    }
}
