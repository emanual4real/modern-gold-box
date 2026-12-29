namespace PoolOfRadiance.Core.Exploration;

/// <summary>What a step on the map of the land came to.</summary>
public enum LandStep
{
    Moved,
    Blocked,
    River,
}

/// <summary>A tile of the map window: a square of the first or the second bank of 24x24 pictures.</summary>
public readonly record struct LandTile(bool SecondBank, int Index);

/// <summary>
/// The map of the land (OVL27.PAS:DrawAreaView, OVL26.PAS:ShowAreaView and DrawPartyMarker, OVL14.PAS:CheckMapCell): one
/// grid of 44 by 36 squares, shown as three pages 16 squares wide whose first columns are 13 apart. The party's column is
/// counted within its page. <c>word</c> reads the script's variables by address.
/// </summary>
public static partial class LandMap
{
    /// <summary>The window is this many squares wide and high.</summary>
    public const int WindowSize = 5;

    /// <summary>The script words that hold the party's column and row (OVL14.PAS, VarMapX and VarMapY).</summary>
    public const ushort ColumnAddress = 0x49C3, RowAddress = 0x49C4;

    private const int Width = 44, Height = 36, PageWidth = 16, PageStep = 13;
    private const byte Empty = 0x4E;
    // GameVars words 251, 418 and 435.
    private const ushort HideCoordinatesAddress = 0x49FB, RiverGateAddress = 0x4AA2, AreaDoorsAddress = 0x4AB3;

    /// <summary>The first column of a page (0 to 2) on the grid (POOLVARS.PAS:1999, MapBaseX).</summary>
    public static int PageColumn(int page) => page * PageStep;

    /// <summary>Whether the location line shows where the party is.</summary>
    public static bool ShowsPosition(Func<ushort, ushort> word) => word(HideCoordinatesAddress) == 0;

    /// <summary>The square of the grid at the window's top left, two up and left of the party where the grid allows.</summary>
    public static (int Column, int Row) Window(int page, int column, int row) =>
        (Math.Clamp(PageColumn(page) + column - 2, 0, Width - WindowSize), Math.Clamp(row - 2, 0, Height - WindowSize));

    /// <summary>The window's square the party's marker is on (OVL26.PAS:48-70).</summary>
    public static (int Column, int Row) Marker(int page, int column, int row)
    {
        return (Cell(PageColumn(page) + column, Width), Cell(row, Height));

        static int Cell(int at, int length) =>
            at < 2 ? Math.Max(0, at) : at < length - 2 ? 2 : at < length - 1 ? 3 : 4;
    }

    /// <summary>The square of the grid the party stands on, which says what a fight's arena holds (OVL10.PAS:614-620).</summary>
    public static byte Block(int page, int column, int row) => Code(PageColumn(page) + column, row);

    /// <summary>Game word 435 is 255: the ruins' tiles count as plain ground in a fight (OVL10.PAS:221-226).</summary>
    public static bool RuinsGone(Func<ushort, ushort> word) => word(AreaDoorsAddress) == 0xFF;

    /// <summary>The picture of a square of the grid, which the script's variables can change (OVL27.PAS:49-100).</summary>
    public static LandTile Tile(int column, int row, Func<ushort, ushort> word)
    {
        ArgumentNullException.ThrowIfNull(word);
        var code = unchecked((byte)(Code(column, row) - 1));
        // POOLVARS.PAS:1081-1091, SpecialBlocks, and the variables of each (GameVars words 396, 466, 380, 415 and 416).
        int? special = (column, row) switch
        {
            (12, 31) when word(0x4A8C) != 255 => 2,
            (25, 11) when word(0x4AD2) != 0 || (word(0x4A7C) & 8) != 0 || word(0x4A9F) == 0 => 1,
            (32, 15) when (word(0x4AA0) & 2) == 0 => 165,
            (33, 23) => 157,
            (37, 8) when (word(0x4AA0) & 1) == 0 => 147,
            (19, 16) when word(AreaDoorsAddress) > 253 => 247,
            (25, 27) when word(AreaDoorsAddress) > 253 => 256,
            _ => null,
        };
        if (special is { } picture)
        {
            code = (byte)(picture - 1);
        }
        return new(code > 127, code & 127);
    }

    /// <summary>
    /// A step from a square of a page towards a facing (0 north, 2 east, 4 south, 6 west), kept on the page
    /// (OVL14.PAS:302-330, CheckMapCell). The river lets nobody by until its variable is set.
    /// </summary>
    public static (LandStep Result, int Column, int Row) Step(
        int page, int column, int row, int facing, Func<ushort, ushort> word)
    {
        ArgumentNullException.ThrowIfNull(word);
        var toColumn = Math.Clamp(column + (facing == 2 ? 1 : facing == 6 ? -1 : 0), 0, PageWidth - 1);
        var toRow = Math.Clamp(row + (facing == 4 ? 1 : facing == 0 ? -1 : 0), 0, Height - 1);
        return Code(PageColumn(page) + toColumn, toRow) switch
        {
            Empty or (>= 0x7E and <= 0x80) or (>= 0x82 and <= 0x84) or (>= 0xA8 and <= 0xAC) or
                (>= 0xAE and <= 0xB3) or 0xBC or (>= 0xDD and <= 0xDE) or (>= 0xE1 and <= 0xE9) or 0xF5 =>
                (LandStep.Blocked, column, row),
            (>= 0x66 and <= 0x6C) or 0x72 when word(RiverGateAddress) == 0 => (LandStep.River, column, row),
            _ => (LandStep.Moved, toColumn, toRow),
        };
    }

    // POOLVARS.PAS:1003-1006, DoorBlockCodesFirst and DoorBlockCodesSecond: the river's tiles, bit 7 the second bank.
    private static ReadOnlySpan<byte> Water => [101, 102, 103, 104, 105, 106, 107, 113, 224, 225, 226];
    private static ReadOnlySpan<byte> Banks =>
        [86, 87, 88, 89, 108, 109, 110, 111, 112, 114, 115, 116, 117, 118, 119, 223, 243, 245];

    /// <summary>The script has cleared the river, so its tiles show clean (OVL17.PAS:689).</summary>
    public static bool RiverIsClean(Func<ushort, ushort> word) => word(RiverGateAddress) != 0;

    /// <summary>
    /// The river is to be seen clearing: at an area step on the second page, the script has asked for it and not yet let
    /// the party into the river (OVL03.PAS:2270-2271).
    /// </summary>
    public static bool RiverClears(int page, Func<ushort, ushort> word) =>
        page == 1 && word(AreaDoorsAddress) == 0xFE && word(RiverGateAddress) == 0;

    /// <summary>
    /// The color a pixel of a tile has once the river is clean: its grey turns green, and in the water itself black turns
    /// blue (POOLVARS.PAS:1008-1012 and OVL18.PAS:AnimateAreaDoors). Other tiles keep their colors.
    /// </summary>
    public static byte CleanColor(LandTile tile, byte color)
    {
        var code = (byte)(tile.Index | (tile.SecondBank ? 128 : 0));
        if (Water.Contains(code))
        {
            return color switch { 0 => 1, 7 => 2, _ => color };
        }
        return color == 7 && Banks.Contains(code) ? (byte)2 : color;
    }

    private static byte Code(int column, int row) => Cells[(row * Width) + column];
}
