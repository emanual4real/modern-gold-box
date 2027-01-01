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
    /// <summary>
    /// A monster's sprite over the 3D view, for one distance: placed by its origin and clipped to the 11 by 11 cell view.
    /// Color 0 is transparent and color 13 black (DKK portrait.pas:LoadAnimation 113-114 and Show3DSprite 136-147; PoR
    /// OVL28.PAS:Show3DSprite and SpriteRemapTo).
    /// </summary>
    public static void DrawSprite(IndexedCanvas canvas, DaxPicture frame)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(frame);
        const int left = 24, top = 24, size = 88, transparent = 0, remapped = 13;
        var pixels = frame.Frames[0];
        // The view's top left cell is 3; an origin counts from it.
        var x = (frame.OriginX + 3) * 8;
        var y = (frame.OriginY + 3) * 8;
        for (var row = 0; row < frame.Height; row++)
        {
            for (var column = 0; column < frame.PixelWidth; column++)
            {
                var px = x + column;
                var py = y + row;
                var color = pixels[row * frame.PixelWidth + column];
                if (color != transparent && px >= left && px < left + size && py >= top && py < top + size)
                {
                    canvas.Pixels[py * canvas.Width + px] = color == remapped ? (byte)0 : color;
                }
            }
        }
    }

    public static void DrawAreaMap(
        IndexedCanvas canvas,
        IDungeonViewArt art,
        AreaMapSymbols symbols,
        Func<int, int, MapFacing, byte> wallType,
        int x,
        int y,
        MapFacing facing,
        Func<int, int, bool>? isExplored = null,
        Func<int, int, MapFacing, AreaMapSide>? sides = null,
        byte exitColor = AreaMapDoorBars.Magenta)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(art);
        ArgumentNullException.ThrowIfNull(wallType);
        var originX = Math.Clamp(x - 5, 0, 5);
        var originY = Math.Clamp(y - 5, 0, 5);
        if (isExplored is not null)
        {
            // A cell left out must not keep what was drawn there before, such as the party's arrow.
            canvas.Fill(ViewCell * SymbolSize, ViewCell * SymbolSize, ViewCells * SymbolSize, ViewCells * SymbolSize, 0);
        }
        for (var row = 0; row < ViewCells; row++)
        {
            for (var column = 0; column < ViewCells; column++)
            {
                var cellX = column + originX;
                var cellY = row + originY;
                // Only the squares the party has stood in are drawn, its own always (user, CoK and PoR).
                if (isExplored is not null && (cellX != x || cellY != y) && !isExplored(cellX, cellY))
                {
                    continue;
                }
                var symbol = symbols.Walls;
                symbol += wallType(cellX, cellY, MapFacing.North) > 0 ? 1 : 0;
                symbol += wallType(cellX, cellY, MapFacing.East) > 0 ? 2 : 0;
                symbol += wallType(cellX, cellY, MapFacing.South) > 0 ? 4 : 0;
                symbol += wallType(cellX, cellY, MapFacing.West) > 0 ? 8 : 0;
                Put(canvas, art, column, row, symbol);
            }
        }
        Put(canvas, art, x - originX, y - originY, symbols.Arrow + ((int)facing >> 1));
        if (sides is null)
        {
            return;
        }

        // After the arrow, so that the party's own cell shows its doors.
        for (var row = 0; row < ViewCells; row++)
        {
            for (var column = 0; column < ViewCells; column++)
            {
                var cellX = column + originX;
                var cellY = row + originY;
                if (isExplored is null || (cellX == x && cellY == y) || isExplored(cellX, cellY))
                {
                    MarkDoors(canvas, column, row, side => sides(cellX, cellY, side), exitColor, side =>
                    {
                        var (dx, dy) = side switch
                        {
                            MapFacing.North => (0, -1),
                            MapFacing.East => (1, 0),
                            MapFacing.South => (0, 1),
                            _ => (-1, 0),
                        };
                        return column + dx is >= 0 and < ViewCells && row + dy is >= 0 and < ViewCells &&
                            (isExplored is null || (cellX + dx == x && cellY + dy == y) || isExplored(cellX + dx, cellY + dy));
                    });
                }
            }
        }
    }

    private static void MarkDoors(
        IndexedCanvas canvas, int column, int row, Func<MapFacing, AreaMapSide> sides, byte exitColor,
        Func<MapFacing, bool> neighbourDrawn)
    {
        var bit = 1;
        foreach (var facing in (ReadOnlySpan<MapFacing>)[MapFacing.North, MapFacing.East, MapFacing.South, MapFacing.West])
        {
            var side = sides(facing);
            if (side != AreaMapSide.Plain)
            {
                foreach (var (x, y, width, height) in AreaMapDoorBars.Of(bit, side is AreaMapSide.SecretDoor or AreaMapSide.SecretExit, column, row, ViewCells, neighbourDrawn(facing)))
                {
                    canvas.Fill((ViewCell + column) * SymbolSize + x, (ViewCell + row) * SymbolSize + y, width, height,
                        side is AreaMapSide.Exit or AreaMapSide.SecretExit ? exitColor : AreaMapDoorBars.Yellow);
                }
            }

            bit <<= 1;
        }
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
