using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Presentation.Exploration;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class AutomapWindowTests
{
    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(4, 5, 0, 0)]
    [InlineData(8, 6, 3, 1)]
    [InlineData(10, 10, 5, 5)]
    [InlineData(15, 15, 5, 5)]
    public void TheWindowStartsFiveCellsBackAndStaysOnTheMap(
        int x,
        int y,
        int originX,
        int originY)
    {
        // view3d.pas:DrawAutoMap, lines 101-108: origin x - 5 and y - 5,
        // kept between 0 and 5; the party's window cell is what is left.
        var window = AutomapWindow.Build(
            new ExplorationMapState(OpenMap(), x, y, MapFacing.North));

        Assert.Equal((originX, originY), (window.OriginX, window.OriginY));
        Assert.Equal((x - originX, y - originY), (window.ArrowColumn, window.ArrowRow));
        Assert.Equal(AutomapWindow.Size * AutomapWindow.Size, window.Symbols.Count);
    }

    [Theory]
    [InlineData(MapFacing.North, 256)]
    [InlineData(MapFacing.East, 257)]
    [InlineData(MapFacing.South, 258)]
    [InlineData(MapFacing.West, 259)]
    public void TheArrowIsChosenByFacingDivTwo(MapFacing facing, int symbol)
    {
        // Line 121: facing div 2 + AUTOMAP_ARROW_SYM (256, line 70).
        var window = AutomapWindow.Build(
            new ExplorationMapState(OpenMap(), 3, 3, facing));

        Assert.Equal(symbol, window.ArrowSymbol);
    }

    [Fact]
    public void EachCellAddsItsWallsToTheWallSymbol()
    {
        // Lines 112-117: AUTOMAP_WALL_SYM (260, line 72) + 1 north, + 2
        // east, + 4 south, + 8 west, read with view3d.pas:GetWallType
        // (wallsNE high nibble north, low east; wallsSW high south, low
        // west, lines 254-257).
        var northEast = new byte[256];
        var southWest = new byte[256];
        northEast[2 * 16 + 1] = 0x10; // (1,2) north
        northEast[2 * 16 + 2] = 0x03; // (2,2) east
        southWest[2 * 16 + 3] = 0x20; // (3,2) south
        southWest[2 * 16 + 4] = 0x01; // (4,2) west
        northEast[3 * 16 + 5] = 0x11; // (5,3) north and east
        southWest[3 * 16 + 5] = 0x11; // (5,3) south and west
        var map = new GeoMap(northEast, southWest, new byte[256], new byte[256]);

        var window = AutomapWindow.Build(
            new ExplorationMapState(map, 0, 0, MapFacing.North));

        Assert.Equal(260, window.SymbolAt(0, 2));
        Assert.Equal(261, window.SymbolAt(1, 2));
        Assert.Equal(262, window.SymbolAt(2, 2));
        Assert.Equal(264, window.SymbolAt(3, 2));
        Assert.Equal(268, window.SymbolAt(4, 2));
        Assert.Equal(275, window.SymbolAt(5, 3));
    }

    [Fact]
    public void TheWindowReadsTheMapFromItsOrigin()
    {
        // Lines 110-112: map cell = window cell + origin.
        var northEast = new byte[256];
        northEast[15 * 16 + 15] = 0x10;
        var map = new GeoMap(northEast, new byte[256], new byte[256], new byte[256]);

        var window = AutomapWindow.Build(
            new ExplorationMapState(map, 15, 15, MapFacing.North));

        Assert.Equal(261, window.SymbolAt(10, 10));
        Assert.Equal((10, 10), (window.ArrowColumn, window.ArrowRow));
    }

    [Fact]
    public void OnlyExploredCellsAndThePartyCellAreDrawn()
    {
        // User decision 2026-12-21: cells the party has not entered are
        // blank.
        var map = new ExplorationMapState(OpenMap(), 2, 2, MapFacing.North);

        var window = AutomapWindow.Build(map, (x, y) => (x, y) == (3, 2));

        Assert.Equal(AutomapWindow.WallSymbolBase, window.SymbolAt(2, 2));
        Assert.Equal(AutomapWindow.WallSymbolBase, window.SymbolAt(3, 2));
        Assert.Equal(AutomapWindow.UnexploredSymbol, window.SymbolAt(1, 2));
    }

    [Fact]
    public void AWallThePartyCanPassOrUnlockIsADoor()
    {
        // User request 2026-12-21. Barrier bits, two per side: north low,
        // then east, south, west; 0 is solid.
        var northEast = new byte[256];
        var barriers = new byte[256];
        northEast[2 * 16 + 1] = 0x11; // (1,2) walls north and east
        barriers[2 * 16 + 1] = 0x08; // east locked, north solid
        barriers[2 * 16 + 2] = 0xFF; // (2,2) has no wall
        var map = new GeoMap(northEast, new byte[256], new byte[256], barriers);

        var window = AutomapWindow.Build(
            new ExplorationMapState(map, 0, 0, MapFacing.North));

        Assert.Equal(2, window.DoorsAt(1, 2));
        Assert.Equal(0, window.DoorsAt(2, 2));
    }

    [Fact]
    public void ASecretDoorIsAWallUntilThePartyKnowsOfIt()
    {
        // User request 2026-12-21.
        var northEast = new byte[256];
        var barriers = new byte[256];
        northEast[2 * 16 + 1] = 0x11; // (1,2) walls north and east
        barriers[2 * 16 + 1] = 0x05; // both passable
        var map = new ExplorationMapState(
            new GeoMap(northEast, new byte[256], new byte[256], barriers),
            0,
            0,
            MapFacing.North);

        var hidden = AutomapWindow.Build(
            map,
            secretDoor: (_, _, side) => side == MapFacing.East ? false : null);
        var found = AutomapWindow.Build(
            map,
            secretDoor: (_, _, side) => side == MapFacing.East ? true : null);

        Assert.Equal((1, 0), (hidden.DoorsAt(1, 2), hidden.SecretDoorsAt(1, 2)));
        Assert.Equal((1, 2), (found.DoorsAt(1, 2), found.SecretDoorsAt(1, 2)));
        Assert.Equal(hidden.SymbolAt(1, 2), found.SymbolAt(1, 2));
    }

    [Theory]
    [InlineData(48, 3, 0, MapFacing.North, true)]
    [InlineData(48, 3, 0, MapFacing.South, false)]
    [InlineData(64, 8, 14, MapFacing.South, true)]
    [InlineData(81, 15, 15, MapFacing.East, false)]
    [InlineData(97, 1, 0, MapFacing.North, false)]
    public void ExitsAreTheScriptsWaysOut(
        int mapId,
        int x,
        int y,
        MapFacing facing,
        bool exit)
    {
        Assert.Equal(exit, AreaExits.Contains((byte)mapId, x, y, facing));
    }

    [Theory]
    [InlineData(49, 0, 4, MapFacing.West, 1, true)]
    [InlineData(49, 0, 4, MapFacing.South, 5, false)]
    [InlineData(64, 8, 14, MapFacing.South, 8, true)]
    [InlineData(82, 12, 0, MapFacing.North, 6, true)]
    [InlineData(32, 9, 0, MapFacing.North, 2, true)]
    [InlineData(34, 1, 1, MapFacing.North, 1, false)]
    public void StairsAreTheWallsDrawnAsStairs(
        int mapId,
        int x,
        int y,
        MapFacing facing,
        int wallType,
        bool stairs)
    {
        Assert.Equal(
            stairs,
            AreaExits.IsStairs((byte)mapId, x, y, facing, wallType));
    }

    [Fact]
    public void TheWindowSitsInTheViewInset()
    {
        // Put8x8Sym(wallX + 3 - 1, ...) into the view buffer (line 118),
        // which blit.pas:FlushView (lines 814-822) puts one cell right and
        // down; the symbols are 8x8 set 4 from file 202
        // (gameinit.pas:211; sym8x8.pas:76).
        Assert.Equal((3, 3), (AutomapWindow.ScreenColumn, AutomapWindow.ScreenRow));
        Assert.Equal(202, AutomapWindow.SymbolFileId);
        Assert.Equal(256, AutomapWindow.SymbolSetFirst);
    }

    private static GeoMap OpenMap() =>
        new(new byte[256], new byte[256], new byte[256], new byte[256]);
}
