using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

public sealed class DungeonViewRendererTests
{
    // Each symbol is filled with its own number modulo 256.
    private sealed class Art(Func<int, int, int>? walls = null) : IDungeonViewArt
    {
        public byte[]? Symbol(int number) => Enumerable.Repeat((byte)number, 64).ToArray();

        public int WallSymbol(int wallType, int cell) => walls?.Invoke(wallType, cell) ?? 0;
    }

    private static byte CellColor(IndexedCanvas canvas, int column, int row) => canvas[(column + 3) * 8, (row + 3) * 8];

    // view3d.pas:DrawWallSlice, lines 154-173 (PoR OVL29.PAS:DrawWallPiece): form 1 is one column of four cells from
    // symbol 2 of the definition.
    [Fact]
    public void ASliceDrawsItsCellsInOrder()
    {
        var canvas = new IndexedCanvas(320, 200);

        DungeonViewRenderer.DrawWalls(canvas, new Art((_, cell) => cell + 20),
            new ExplorationViewport(0, 0, 0, 0, [new ExplorationWallSlice(1, 1, 4, 3)]));

        Assert.Equal([22, 23, 24, 25], Enumerable.Range(3, 4).Select(row => (int)CellColor(canvas, 4, row)));
        Assert.Equal(0, CellColor(canvas, 5, 3));
    }

    // The same lines: cells outside the 11x11 view are not drawn, but still count.
    [Fact]
    public void ACellOutsideTheViewIsSkipped()
    {
        var canvas = new IndexedCanvas(320, 200);

        // Form 0 is one column of two cells; the first is above the view.
        DungeonViewRenderer.DrawWalls(canvas, new Art((_, cell) => cell + 20),
            new ExplorationViewport(0, 0, 0, 0, [new ExplorationWallSlice(1, 0, 0, -1)]));

        Assert.Equal(21, CellColor(canvas, 0, 0));
        Assert.Equal(0, canvas[24, 16]);
    }

    // view3d.pas:DrawAutoMap, lines 71-107 (PoR OVL29.PAS:DrawWallMap, whose symbols are 260 and 256).
    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(8, 8, 5, 5)]
    [InlineData(15, 15, 10, 10)]
    public void TheAreaMapKeepsItsWindowOnTheMap(int x, int y, int column, int row)
    {
        var canvas = new IndexedCanvas(320, 200);

        DungeonViewRenderer.DrawAreaMap(canvas, new Art(), new AreaMapSymbols(32, 64),
            (_, _, _) => 0, x, y, MapFacing.South);

        Assert.Equal(66, CellColor(canvas, column, row));
    }

    [Fact]
    public void AnAreaMapCellAddsABitForEachWalledSide()
    {
        var canvas = new IndexedCanvas(320, 200);

        DungeonViewRenderer.DrawAreaMap(canvas, new Art(), new AreaMapSymbols(32, 64),
            (cellX, cellY, side) => (byte)(cellX == 1 && cellY == 0 && side is MapFacing.East or MapFacing.West ? 1 : 0),
            0, 0, MapFacing.North);

        Assert.Equal(32 + 2 + 8, CellColor(canvas, 1, 0));
        Assert.Equal(32, CellColor(canvas, 2, 0));
    }

    // DECIDED (user, CoK and PoR): the map draws only the squares the party has stood in, its own always.
    [Fact]
    public void AnAreaMapLeavesOutTheSquaresNotExplored()
    {
        var canvas = new IndexedCanvas(320, 200);

        DungeonViewRenderer.DrawAreaMap(canvas, new Art(), new AreaMapSymbols(32, 64),
            (_, _, _) => 0, 0, 0, MapFacing.North, (x, y) => (x, y) == (2, 0));

        Assert.Equal((64, 0, 32), (CellColor(canvas, 0, 0), CellColor(canvas, 1, 0), CellColor(canvas, 2, 0)));
    }

    // The party's square left behind unexplored must not keep its arrow on the next drawing.
    [Fact]
    public void AnAreaMapRedrawnKeepsNoArrowInASquareLeftOut()
    {
        var canvas = new IndexedCanvas(320, 200);
        void Draw(int x) => DungeonViewRenderer.DrawAreaMap(canvas, new Art(), new AreaMapSymbols(32, 64),
            (_, _, _) => 0, x, 0, MapFacing.North, (_, _) => false);

        Draw(0);
        Draw(1);

        Assert.Equal((0, 64), (CellColor(canvas, 0, 0), CellColor(canvas, 1, 0)));
    }

    // DECIDED (user, CoK and PoR): a door is a yellow bar over the middle of its side, a known secret door dots along it.
    [Fact]
    public void TheAreaMapMarksDoorsAndKnownSecretDoors()
    {
        var canvas = new IndexedCanvas(320, 200);

        DungeonViewRenderer.DrawAreaMap(canvas, new Art(), new AreaMapSymbols(32, 64),
            (_, _, _) => 0, 0, 0, MapFacing.North, sides: (x, y, side) => (x, y, side) switch
            {
                (2, 0, MapFacing.North) => AreaMapSide.Door,
                (3, 0, MapFacing.North) => AreaMapSide.SecretDoor,
                (4, 0, MapFacing.North) => AreaMapSide.Exit,
                (5, 0, MapFacing.North) => AreaMapSide.SecretExit,
                _ => AreaMapSide.Plain,
            });

        byte Top(int column, int pixel) => canvas[(column + 3) * 8 + pixel, 3 * 8];
        Assert.Equal((32, 14, 14, 32), (Top(2, 0), Top(2, 2), Top(2, 5), Top(2, 6)));
        Assert.Equal((14, 32, 14, 32), (Top(3, 0), Top(3, 1), Top(3, 6), Top(3, 7)));
        Assert.Equal((32, 13, 13, 32), (Top(4, 0), Top(4, 2), Top(4, 5), Top(4, 6)));
        Assert.Equal((13, 32, 13, 32), (Top(5, 0), Top(5, 1), Top(5, 6), Top(5, 7)));
    }

    // DKK portrait.pas:LoadAnimation (113-114) and Show3DSprite (136-147): the origin counts from view cell 3, color 0 is clear,
    // color 13 is black, and nothing is drawn outside the 11 cell view.
    [Fact]
    public void ASpriteIsPlacedByItsOriginAndClippedToTheView()
    {
        var canvas = new IndexedCanvas(320, 200);
        canvas.Clear(7);
        var pixels = new byte[8 * 8];
        pixels[0] = 4;
        pixels[1] = 13;

        ModernGoldBox.Presentation.DungeonViewRenderer.DrawSprite(canvas, new(8, 1, 1, 2, [pixels]));
        ModernGoldBox.Presentation.DungeonViewRenderer.DrawSprite(canvas, new(8, 1, 11, 0, [pixels]));

        Assert.Equal((4, 0, 7), (canvas.Pixels[40 * 320 + 32], canvas.Pixels[40 * 320 + 33], canvas.Pixels[40 * 320 + 34]));
        Assert.Equal(7, canvas.Pixels[24 * 320 + 112]);
    }
}
