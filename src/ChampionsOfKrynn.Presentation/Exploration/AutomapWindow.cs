using ChampionsOfKrynn.Formats.Maps;

namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>
/// The 11x11 automap that view3d.pas:DrawAutoMap (lines 87-122) puts in
/// the view inset: one 8x8 symbol per map cell, chosen by the cell's four
/// walls, and the party's arrow over its own cell.
/// </summary>
/// <param name="OriginX">The map column of the window's left edge.</param>
/// <param name="OriginY">The map row of the window's top edge.</param>
/// <param name="Symbols">The 121 symbol numbers, row by row.</param>
/// <param name="ArrowColumn">The party's window column.</param>
/// <param name="ArrowRow">The party's window row.</param>
/// <param name="ArrowSymbol">The arrow's symbol number.</param>
public sealed record AutomapWindow(
    int OriginX,
    int OriginY,
    IReadOnlyList<int> Symbols,
    int ArrowColumn,
    int ArrowRow,
    int ArrowSymbol)
{
    /// <summary>Cells across and down (lines 109-111).</summary>
    public const int Size = 11;

    /// <summary>
    /// The screen column and row of the window's first cell: Put8x8Sym at
    /// wallX + 3 - 1 into the view buffer (lines 118, 121), which
    /// blit.pas:FlushView (lines 814-822) puts one cell right of and one
    /// row below the screen origin.
    /// </summary>
    public const int ScreenColumn = 3;

    public const int ScreenRow = 3;

    /// <summary>view3d.pas, line 70: AUTOMAP_ARROW_SYM.</summary>
    public const int ArrowSymbolBase = 256;

    /// <summary>view3d.pas, line 72: AUTOMAP_WALL_SYM.</summary>
    public const int WallSymbolBase = 260;

    /// <summary>
    /// The first symbol of 8x8 set 4 (sym8x8.pas:Put8x8Sym, line 76), the
    /// set gameinit.pas:211 loads from 8x8 file 202.
    /// </summary>
    public const int SymbolSetFirst = 256;

    /// <summary>gameinit.pas:211: Load8x8Set(202, 4).</summary>
    public const byte SymbolFileId = 202;

    public int SymbolAt(int column, int row) =>
        Symbols[row * Size + column];

    public static AutomapWindow Build(ExplorationMapState map)
    {
        ArgumentNullException.ThrowIfNull(map);
        // Lines 101-108: the window starts five cells left of and above
        // the party, kept between 0 and 5 so it stays on the 16x16 map.
        var originX = Math.Clamp(map.X - 5, 0, 5);
        var originY = Math.Clamp(map.Y - 5, 0, 5);
        var symbols = new int[Size * Size];
        for (var wallY = 0; wallY < Size; wallY++)
        {
            var mapY = wallY + originY;
            for (var wallX = 0; wallX < Size; wallX++)
            {
                var mapX = wallX + originX;
                // Lines 112-117: +1 north, +2 east, +4 south, +8 west.
                var symbol = WallSymbolBase;
                if (map.GetWallType(mapX, mapY, MapFacing.North) > 0)
                {
                    symbol += 1;
                }
                if (map.GetWallType(mapX, mapY, MapFacing.East) > 0)
                {
                    symbol += 2;
                }
                if (map.GetWallType(mapX, mapY, MapFacing.South) > 0)
                {
                    symbol += 4;
                }
                if (map.GetWallType(mapX, mapY, MapFacing.West) > 0)
                {
                    symbol += 8;
                }
                symbols[wallY * Size + wallX] = symbol;
            }
        }
        // Line 121: facing div 2 picks one of four arrows.
        return new(
            originX,
            originY,
            symbols,
            map.X - originX,
            map.Y - originY,
            (int)map.Facing / 2 + ArrowSymbolBase);
    }
}
