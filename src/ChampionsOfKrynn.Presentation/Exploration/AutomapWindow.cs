using ChampionsOfKrynn.Formats.Maps;

namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>
/// The 11x11 automap that view3d.pas:DrawAutoMap (lines 87-122) puts in
/// the view inset: one 8x8 symbol per map cell, chosen by the cell's four
/// walls, and the party's arrow over its own cell. Cells the party has not
/// entered are left blank.
/// </summary>
/// <param name="OriginX">The map column of the window's left edge.</param>
/// <param name="OriginY">The map row of the window's top edge.</param>
/// <param name="Symbols">The 121 symbol numbers, row by row.</param>
/// <param name="ArrowColumn">The party's window column.</param>
/// <param name="ArrowRow">The party's window row.</param>
/// <param name="ArrowSymbol">The arrow's symbol number.</param>
/// <param name="Doors">
/// The doors of the 121 cells, row by row, as the wall symbol's bits.
/// </param>
public sealed record AutomapWindow(
    int OriginX,
    int OriginY,
    IReadOnlyList<int> Symbols,
    int ArrowColumn,
    int ArrowRow,
    int ArrowSymbol,
    IReadOnlyList<int> Doors)
{
    /// <summary>Cells across and down (lines 109-111).</summary>
    public const int Size = 11;

    /// <summary>The symbol of a cell that is not drawn.</summary>
    public const int UnexploredSymbol = 0;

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

    /// <param name="map">The current map and the party's position.</param>
    /// <param name="isExplored">
    /// Whether the party has entered a map cell, or null to draw every cell.
    /// The party's own cell is always drawn.
    /// </param>
    public int DoorsAt(int column, int row) =>
        Doors[row * Size + column];

    public static AutomapWindow Build(
        ExplorationMapState map,
        Func<int, int, bool>? isExplored = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        // Lines 101-108: the window starts five cells left of and above
        // the party, kept between 0 and 5 so it stays on the 16x16 map.
        var originX = Math.Clamp(map.X - 5, 0, 5);
        var originY = Math.Clamp(map.Y - 5, 0, 5);
        var symbols = new int[Size * Size];
        var doors = new int[Size * Size];
        for (var wallY = 0; wallY < Size; wallY++)
        {
            var mapY = wallY + originY;
            for (var wallX = 0; wallX < Size; wallX++)
            {
                var mapX = wallX + originX;
                // PORT DEFECT: view3d.pas:DrawAutoMap (lines 87-122; DKK
                // lines 71-111) draws every cell of the window. The user
                // chose to draw only the cells the party has entered.
                if (isExplored is not null &&
                    (mapX != map.X || mapY != map.Y) &&
                    !isExplored(mapX, mapY))
                {
                    symbols[wallY * Size + wallX] = UnexploredSymbol;
                    continue;
                }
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
                // PORT DEFECT: view3d.pas:DrawAutoMap (lines 112-117; DKK
                // lines 101-106) draws a door as a plain wall. The user
                // asked to tell them apart: a door is a wall side that the
                // barrier data does not hold solid (type not 0).
                doors[wallY * Size + wallX] =
                    (IsDoor(map, mapX, mapY, MapFacing.North) ? 1 : 0) |
                    (IsDoor(map, mapX, mapY, MapFacing.East) ? 2 : 0) |
                    (IsDoor(map, mapX, mapY, MapFacing.South) ? 4 : 0) |
                    (IsDoor(map, mapX, mapY, MapFacing.West) ? 8 : 0);
            }
        }
        // Line 121: facing div 2 picks one of four arrows.
        return new(
            originX,
            originY,
            symbols,
            map.X - originX,
            map.Y - originY,
            (int)map.Facing / 2 + ArrowSymbolBase,
            doors);
    }

    private static bool IsDoor(
        ExplorationMapState map,
        int x,
        int y,
        MapFacing facing) =>
        map.GetWallType(x, y, facing) > 0 &&
        map.GetBarrierType(x, y, facing) != 0;
}
