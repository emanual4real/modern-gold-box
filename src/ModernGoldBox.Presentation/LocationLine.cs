namespace ModernGoldBox.Presentation;

/// <summary>
/// The position, facing and time under the party list, with what the party is doing: CoK charhlp.pas:PrintPositionAndTime
/// (1562-1598), DKK charhlp.pas:PrintMiscInfo (1547-1570) and Pool of Radiance's RES12.PAS:DrawPartyRoster.
/// </summary>
public static class LocationLine
{
    public const int Column = 17;
    public const int Row = 15;
    private const int LastColumn = 38;
    private const byte LightGreen = 10, Black = 0;

    // gdconsts.pas:dirNames.
    private static readonly string[] DirectionNames = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];

    /// <param name="direction">0 north, clockwise to 7 north-west.</param>
    /// <param name="positionHidden">The area keeps the coordinates to itself.</param>
    /// <param name="mark">Text straight after the time.</param>
    public static string Format(
        int x, int y, int direction, long hour, long minute, bool positionHidden = false, string mark = "",
        bool camping = false, bool searching = false)
    {
        var position = positionHidden ? "" : $"{x},{y} ";
        var note = camping ? " camping" : searching ? " search" : "";
        return $"{position}{DirectionNames[direction]} {hour:00}:{minute:00}{mark}{note}";
    }

    public static void Draw(IndexedCanvas canvas, CanvasText text, string line)
    {
        ArgumentNullException.ThrowIfNull(text);
        CanvasText.ClearRect(canvas, Column, Row, LastColumn, Row);
        text.DisplayString(canvas, Column, Row, LightGreen, Black, line);
    }
}
