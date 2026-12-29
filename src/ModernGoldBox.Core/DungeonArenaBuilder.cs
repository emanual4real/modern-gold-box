namespace ModernGoldBox.Core;

/// <summary>
/// The terrain ids and rules that differ between the games' dungeon arenas.
/// An id is what the games store in an arena cell: the tile plus one.
/// </summary>
/// <param name="FillTerrain">What the arena holds before the map cells are drawn: CoK floor (23), DKK wall (22).</param>
/// <param name="NorthWestDoorPassageTile">
/// The north-west corner tile when the north is open, the west is a door and
/// both neighbouring passages are open: CoK 13, DKK 0 (CS-7).
/// </param>
/// <param name="NorthEastDoorOpenTile">
/// The north-east corner tile when the north is open, the wall above is a door,
/// the east is open and the east neighbour's wall is open: CoK 1, DKK 7 (CS-7).
/// </param>
/// <param name="IsFloor">True for the stored id of open floor, the cells a feature may replace.</param>
/// <param name="NorthEastWallOpenTile">
/// The north-east corner tile when the north is open, the wall above is solid, the east is open and the east neighbour's
/// wall is open: the Krynn games 7, Pool of Radiance 3 (OVL10.PAS, DrawNorthEastCorner).
/// </param>
public sealed record DungeonArenaProfile(
    byte FillTerrain,
    byte NorthWestDoorPassageTile,
    byte NorthEastDoorOpenTile,
    Func<byte, bool> IsFloor,
    byte NorthEastWallOpenTile = 7);

/// <summary>
/// Builds the 50 by 25 combat arena of a dungeon: the 13 by 5 map cells around
/// the party, each drawn into a skewed six-by-five block from its four classified
/// edges, then terrain features. Pool of Radiance and both Krynn games build it the same way
/// (CoK combatst.pas:336-495, DKK combatst.pas:77-278) apart from the
/// <see cref="DungeonArenaProfile"/>.
/// </summary>
public sealed class DungeonArenaBuilder
{
    public const int Width = 50;
    public const int Height = 25;
    public const byte WallOpen = 0;
    public const byte WallSolid = 1;
    public const byte WallDoor = 3;

    private readonly IRandom random;
    private readonly DungeonArenaProfile profile;

    public DungeonArenaBuilder(IRandom random, DungeonArenaProfile profile)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        this.profile = profile ??
            throw new ArgumentNullException(nameof(profile));
    }

    /// <returns>The cells, a row at a time (index = y * <see cref="Width"/> + x).</returns>
    public byte[] Build(
        IDungeonArenaSource source,
        int partyX,
        int partyY)
    {
        ArgumentNullException.ThrowIfNull(source);
        ValidateMapCoordinate(partyX, nameof(partyX));
        ValidateMapCoordinate(partyY, nameof(partyY));
        var arena = new byte[Width * Height];
        Array.Fill(arena, profile.FillTerrain);

        for (var mapOffsetY = -2;
             mapOffsetY <= 2;
             mapOffsetY++)
        {
            for (var mapOffsetX = -6;
                 mapOffsetX <= 6;
                 mapOffsetX++)
            {
                var cellX = partyX + mapOffsetX;
                var cellY = partyY + mapOffsetY;
                var west = WallBetween(
                    source,
                    cellX,
                    cellY,
                    GridDirection.West,
                    partyY);
                var north = WallBetween(
                    source,
                    cellX,
                    cellY,
                    GridDirection.North,
                    partyY);
                var east = WallBetween(
                    source,
                    cellX,
                    cellY,
                    GridDirection.East,
                    partyY);
                var south = WallBetween(
                    source,
                    cellX,
                    cellY,
                    GridDirection.South,
                    partyY);
                DrawFloorWestWall(
                    arena,
                    mapOffsetX,
                    mapOffsetY,
                    west);
                DrawNorthWall(
                    arena,
                    mapOffsetX,
                    mapOffsetY,
                    north);
                FillCornerNorthWest(
                    source,
                    arena,
                    mapOffsetX,
                    mapOffsetY,
                    cellX,
                    cellY,
                    north,
                    west,
                    partyY);
                FillCornerNorthEast(
                    source,
                    arena,
                    mapOffsetX,
                    mapOffsetY,
                    cellX,
                    cellY,
                    north,
                    east,
                    partyY);
                DecorateCell(
                    source,
                    arena,
                    mapOffsetX,
                    mapOffsetY,
                    cellX,
                    cellY,
                    north,
                    east,
                    south,
                    west);
            }
        }

        return arena;
    }

    public byte WallBetween(
        IDungeonArenaSource source,
        int x,
        int y,
        GridDirection direction,
        int partyY)
    {
        ArgumentNullException.ThrowIfNull(source);
        ValidateCardinal(direction);
        var opposite = Opposite(direction);
        var near = GetWallKind(
            source,
            x,
            y,
            direction,
            partyY);
        var (deltaX, deltaY) = DirectionDelta(direction);
        var far = GetWallKind(
            source,
            x + deltaX,
            y + deltaY,
            opposite,
            partyY);
        return checked((byte)(near | far));
    }

    private static byte GetWallKind(
        IDungeonArenaSource source,
        int x,
        int y,
        GridDirection direction,
        int partyY)
    {
        if (x is >= 0 and <= 15 &&
            y is >= 0 and <= 15)
        {
            if (source.GetBarrierType(x, y, direction) == 0)
            {
                return WallSolid;
            }
            return source.GetWallType(x, y, direction) == 0
                ? WallOpen
                : WallDoor;
        }

        return y == partyY &&
            direction is GridDirection.East or GridDirection.West
                ? WallOpen
                : WallSolid;
    }

    private static void DrawFloorWestWall(
        byte[] arena,
        int mapOffsetX,
        int mapOffsetY,
        byte west)
    {
        for (var row = 2; row <= 4; row++)
        {
            for (var column = 0; column <= 5; column++)
            {
                PlotCell(
                    arena,
                    mapOffsetX,
                    mapOffsetY,
                    column,
                    row,
                    22);
            }
        }

        if (west == WallSolid)
        {
            for (var row = 2; row <= 4; row++)
            {
                PlotCell(
                    arena,
                    mapOffsetX,
                    mapOffsetY,
                    row - 1,
                    row,
                    4);
                PlotCell(
                    arena,
                    mapOffsetX,
                    mapOffsetY,
                    row,
                    row,
                    3);
                PlotCell(
                    arena,
                    mapOffsetX,
                    mapOffsetY,
                    row + 1,
                    row,
                    13);
            }
        }
        else if (west == WallDoor)
        {
            PlotCell(
                arena,
                mapOffsetX,
                mapOffsetY,
                1,
                2,
                8);
            PlotCell(
                arena,
                mapOffsetX,
                mapOffsetY,
                5,
                4,
                0);
        }
    }

    private static void DrawNorthWall(
        byte[] arena,
        int mapOffsetX,
        int mapOffsetY,
        byte north)
    {
        var terrain = north == WallSolid ? (byte)5 : (byte)22;
        PlotCell(arena, mapOffsetX, mapOffsetY, 3, 0, terrain);
        PlotCell(arena, mapOffsetX, mapOffsetY, 4, 0, terrain);
        terrain = north == WallSolid ? (byte)10 : (byte)22;
        PlotCell(arena, mapOffsetX, mapOffsetY, 3, 1, terrain);
        PlotCell(arena, mapOffsetX, mapOffsetY, 4, 1, terrain);
    }

    private void FillCornerNorthWest(
        IDungeonArenaSource source,
        byte[] arena,
        int mapOffsetX,
        int mapOffsetY,
        int cellX,
        int cellY,
        byte north,
        byte west,
        int partyY)
    {
        var passageOpen =
            WallBetween(
                source,
                cellX,
                cellY - 1,
                GridDirection.West,
                partyY) == WallOpen &&
            WallBetween(
                source,
                cellX - 1,
                cellY,
                GridDirection.North,
                partyY) == WallOpen;
        byte topLeft;
        byte topRight;
        byte bottomLeft;
        byte bottomRight;

        if (north == WallOpen)
        {
            topLeft = west switch
            {
                WallOpen => 22,
                WallDoor => passageOpen ? profile.NorthWestDoorPassageTile : (byte)13,
                _ => passageOpen ? (byte)0 : (byte)13,
            };
        }
        else if (west == WallOpen)
        {
            topLeft = passageOpen ? (byte)15 : (byte)5;
        }
        else
        {
            topLeft = passageOpen ? (byte)18 : (byte)2;
        }

        topRight = north switch
        {
            WallOpen => 22,
            WallDoor => 17,
            _ => 5,
        };

        bottomLeft = west switch
        {
            WallOpen => north == WallOpen
                ? (byte)22
                : passageOpen ? (byte)16 : (byte)10,
            WallDoor => passageOpen ? (byte)20 : (byte)7,
            _ => passageOpen ? (byte)1 : (byte)3,
        };

        if (west is WallOpen or WallDoor)
        {
            bottomRight = north switch
            {
                WallOpen => 22,
                WallDoor => 23,
                _ => 10,
            };
        }
        else
        {
            bottomRight = north switch
            {
                WallOpen => 13,
                WallDoor => 21,
                _ => 6,
            };
        }

        PlotCell(arena, mapOffsetX, mapOffsetY, 1, 0, topLeft);
        PlotCell(arena, mapOffsetX, mapOffsetY, 2, 0, topRight);
        PlotCell(arena, mapOffsetX, mapOffsetY, 1, 1, bottomLeft);
        PlotCell(arena, mapOffsetX, mapOffsetY, 2, 1, bottomRight);
    }

    private void FillCornerNorthEast(
        IDungeonArenaSource source,
        byte[] arena,
        int mapOffsetX,
        int mapOffsetY,
        int cellX,
        int cellY,
        byte north,
        byte east,
        int partyY)
    {
        var northNeighborWall = WallBetween(
            source,
            cellX,
            cellY - 1,
            GridDirection.East,
            partyY);
        var eastNeighborWall = WallBetween(
            source,
            cellX + 1,
            cellY,
            GridDirection.North,
            partyY);
        var passageOpen =
            northNeighborWall == WallOpen &&
            eastNeighborWall == WallOpen;

        byte topLeft = north switch
        {
            WallOpen => northNeighborWall == WallSolid
                ? (byte)4
                : (byte)22,
            WallDoor => 15,
            _ => 5,
        };

        byte topRight;
        if (north == WallOpen)
        {
            topRight = northNeighborWall switch
            {
                WallOpen => 22,
                WallDoor => east == WallOpen
                    ? eastNeighborWall != WallOpen
                        ? (byte)24
                        : profile.NorthEastDoorOpenTile
                    : (byte)1,
                _ => east == WallOpen
                    ? eastNeighborWall != WallOpen
                        ? (byte)11
                        : profile.NorthEastWallOpenTile
                    : (byte)3,
            };
        }
        else
        {
            topRight = east != WallOpen
                ? (byte)9
                : eastNeighborWall != WallOpen
                    ? (byte)5
                    : passageOpen ? (byte)17 : (byte)19;
        }

        byte bottomLeft = north switch
        {
            WallOpen => 22,
            WallDoor => 16,
            _ => 10,
        };

        byte bottomRight;
        if (north == WallOpen)
        {
            bottomRight = northNeighborWall == WallOpen
                ? (byte)22
                : east != WallOpen
                    ? (byte)4
                    : eastNeighborWall == WallOpen
                        ? (byte)8
                        : (byte)12;
        }
        else
        {
            bottomRight = east != WallOpen
                ? (byte)14
                : eastNeighborWall == WallOpen
                    ? (byte)23
                    : (byte)10;
        }

        PlotCell(arena, mapOffsetX, mapOffsetY, 5, 0, topLeft);
        PlotCell(arena, mapOffsetX, mapOffsetY, 6, 0, topRight);
        PlotCell(arena, mapOffsetX, mapOffsetY, 5, 1, bottomLeft);
        PlotCell(arena, mapOffsetX, mapOffsetY, 6, 1, bottomRight);
    }

    private void DecorateCell(
        IDungeonArenaSource source,
        byte[] arena,
        int mapOffsetX,
        int mapOffsetY,
        int cellX,
        int cellY,
        byte north,
        byte east,
        byte south,
        byte west)
    {
        var corridorOk =
            (north == WallSolid ||
             east == WallSolid ||
             south == WallSolid ||
             west == WallSolid) &&
            (north != WallSolid ||
             south != WallSolid ||
             east == WallSolid &&
             west == WallSolid) &&
            (east != WallSolid ||
             west != WallSolid ||
             north == WallSolid &&
             south == WallSolid) &&
            north != WallDoor &&
            east != WallDoor &&
            south != WallDoor &&
            west != WallDoor;

        for (var columnOffset = 2;
             columnOffset <= 3;
             columnOffset++)
        {
            for (var rowOffset = 2;
                 rowOffset <= 4;
                 rowOffset++)
            {
                var x = mapOffsetX * 6 +
                    mapOffsetY * 5 +
                    21 +
                    columnOffset +
                    rowOffset;
                var y = mapOffsetY * 5 +
                    10 +
                    rowOffset;
                if (!InArena(x, y) ||
                    !profile.IsFloor(arena[Index(x, y)]) ||
                    (GetMapEvent(source, cellX, cellY) & 0x40) == 0 ||
                    !corridorOk ||
                    Roll(1, 10) > 5)
                {
                    continue;
                }

                arena[Index(x, y)] = 26;
                var neighborOffsets =
                    new[]
                    {
                        (0, -1),
                        (1, 0),
                        (0, 1),
                        (-1, 0),
                    };
                foreach (var (deltaX, deltaY) in neighborOffsets)
                {
                    var neighborX = x + deltaX;
                    var neighborY = y + deltaY;
                    if (InArena(neighborX, neighborY) &&
                        profile.IsFloor(arena[Index(neighborX, neighborY)]) &&
                        Roll(1, 10) <= 9)
                    {
                        arena[Index(neighborX, neighborY)] = 27;
                    }
                }
            }
        }
    }

    private static byte GetMapEvent(
        IDungeonArenaSource source,
        int x,
        int y) =>
        x is >= 0 and <= 15 &&
        y is >= 0 and <= 15
            ? source.GetMapEvent(x, y)
            : (byte)0;

    private static void PlotCell(
        byte[] arena,
        int mapOffsetX,
        int mapOffsetY,
        int columnOffset,
        int rowOffset,
        byte terrainId)
    {
        var x = mapOffsetX * 6 +
            mapOffsetY * 5 +
            21 +
            columnOffset;
        var y = mapOffsetY * 5 +
            10 +
            rowOffset;
        if (InArena(x, y))
        {
            arena[Index(x, y)] = checked((byte)(terrainId + 1));
        }
    }

    private int Roll(byte count, byte sides)
    {
        var total = 0;
        for (var die = 0; die < count; die++)
        {
            total += random.Next(1, sides);
        }
        return total;
    }

    private static bool InArena(int x, int y) =>
        x is >= 0 and < Width &&
        y is >= 0 and < Height;

    private static int Index(int x, int y) => y * Width + x;

    private static GridDirection Opposite(GridDirection direction) =>
        (GridDirection)(((int)direction + 4) % 8);

    private static (int X, int Y) DirectionDelta(
        GridDirection direction) =>
        direction switch
        {
            GridDirection.North => (0, -1),
            GridDirection.East => (1, 0),
            GridDirection.South => (0, 1),
            GridDirection.West => (-1, 0),
            _ => throw new ArgumentOutOfRangeException(
                nameof(direction)),
        };

    private static void ValidateCardinal(GridDirection direction)
    {
        if (direction is not (
                GridDirection.North or
                GridDirection.East or
                GridDirection.South or
                GridDirection.West))
        {
            throw new ArgumentOutOfRangeException(
                nameof(direction));
        }
    }

    private static void ValidateMapCoordinate(
        int value,
        string name)
    {
        if (value is < 0 or > 15)
        {
            throw new ArgumentOutOfRangeException(name);
        }
    }
}
