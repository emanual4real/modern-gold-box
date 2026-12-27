using ModernGoldBox.Formats;

namespace ModernGoldBox.Presentation;

/// <summary>The 8x8 symbols of a loaded dungeon: those the games draw the view and the area map from.</summary>
public interface IDungeonViewArt
{
    /// <summary>The 64 pixels of a symbol, or null when none is loaded under that number.</summary>
    byte[]? Symbol(int number);

    /// <summary>The symbol at a cell of a wall type's definition; 0 draws nothing.</summary>
    int WallSymbol(int wallType, int cell);
}

/// <summary>
/// Where a game keeps the area map's symbols: the first of the sixteen wall combinations and the party's arrow facing
/// north.
/// </summary>
public readonly record struct AreaMapSymbols(int Walls, int Arrow);

/// <summary>
/// The walls of the 3D view and the area map, in the 11x11 cell window at cell 3,3. Each game draws its own backdrop
/// first.
/// </summary>
public static class DungeonViewRenderer
{
    public const int ViewCell = 3;
    public const int ViewCells = 11;
    private const int SymbolSize = 8;
    private const byte LightMagenta = 13;

    /// <summary>DKK view3d.pas:DrawWallSlice, lines 154-173; PoR OVL29.PAS:DrawWallPiece.</summary>
    public static void DrawWalls(IndexedCanvas canvas, IDungeonViewArt art, ExplorationViewport view)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(art);
        ArgumentNullException.ThrowIfNull(view);
        foreach (var slice in view.Slices)
        {
            var index = DungeonViewTables.SliceSymbolStart[slice.Form];
            for (var row = slice.Row; row < slice.Row + DungeonViewTables.SliceRows[slice.Form]; row++)
            {
                for (var column = slice.Column; column < slice.Column + DungeonViewTables.SliceColumns[slice.Form]; column++, index++)
                {
                    if (row is >= 0 and < ViewCells && column is >= 0 and < ViewCells)
                    {
                        var symbol = art.WallSymbol(slice.WallType, index);
                        if (symbol > 0)
                        {
                            Put(canvas, art, column, row, symbol, LightMagenta);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// DKK view3d.pas:DrawAutoMap (71-107) and PoR OVL29.PAS:DrawWallMap: the 11x11 cells around the party, each one of
    /// the sixteen wall-combination symbols (plus 1 for a north wall, 2 east, 4 south, 8 west), and the party's arrow
    /// (plus the facing over 2). Drawn opaque.
    /// </summary>
    public static void DrawAreaMap(
        IndexedCanvas canvas,
        IDungeonViewArt art,
        AreaMapSymbols symbols,
        Func<int, int, MapFacing, byte> wallType,
        int x,
        int y,
        MapFacing facing)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(art);
        ArgumentNullException.ThrowIfNull(wallType);
        var originX = Math.Clamp(x - 5, 0, 5);
        var originY = Math.Clamp(y - 5, 0, 5);
        for (var row = 0; row < ViewCells; row++)
        {
            for (var column = 0; column < ViewCells; column++)
            {
                var cellX = column + originX;
                var cellY = row + originY;
                var symbol = symbols.Walls;
                symbol += wallType(cellX, cellY, MapFacing.North) > 0 ? 1 : 0;
                symbol += wallType(cellX, cellY, MapFacing.East) > 0 ? 2 : 0;
                symbol += wallType(cellX, cellY, MapFacing.South) > 0 ? 4 : 0;
                symbol += wallType(cellX, cellY, MapFacing.West) > 0 ? 8 : 0;
                Put(canvas, art, column, row, symbol);
            }
        }
        Put(canvas, art, x - originX, y - originY, symbols.Arrow + ((int)facing >> 1));
    }

    private static void Put(IndexedCanvas canvas, IDungeonViewArt art, int column, int row, int symbol, byte? transparent = null)
    {
        if (art.Symbol(symbol) is { } pixels)
        {
            canvas.Draw(pixels, SymbolSize, SymbolSize,
                (column + ViewCell) * SymbolSize, (row + ViewCell) * SymbolSize, transparent);
        }
    }
}
