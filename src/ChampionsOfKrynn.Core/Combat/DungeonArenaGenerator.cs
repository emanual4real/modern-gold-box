using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class DungeonArenaGenerator
{
    public const byte WallOpen = 0;
    public const byte WallSolid = 1;
    public const byte WallDoor = 3;

    private readonly IRandom random;

    public DungeonArenaGenerator(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public CombatArenaState Generate(
        IDungeonArenaSource source,
        int partyX,
        int partyY)
    {
        ArgumentNullException.ThrowIfNull(source);
        ValidateMapCoordinate(partyX, nameof(partyX));
        ValidateMapCoordinate(partyY, nameof(partyY));
        var arena = new CombatArenaState(23);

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
        CombatArenaState arena,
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
        CombatArenaState arena,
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
        CombatArenaState arena,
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
                WallDoor => 13,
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
        CombatArenaState arena,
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
                WallDoor => east == WallOpen &&
                    eastNeighborWall != WallOpen
                        ? (byte)24
                        : (byte)1,
                _ => east == WallOpen
                    ? eastNeighborWall != WallOpen
                        ? (byte)11
                        : (byte)7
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
        CombatArenaState arena,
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
                    SourceCombatTerrainCatalog
                        .Get(arena.GetTerrainId(new(x, y)))
                        .TileId != 22 ||
                    (GetMapEvent(source, cellX, cellY) & 0x40) == 0 ||
                    !corridorOk ||
                    Roll(1, 10) > 5)
                {
                    continue;
                }

                arena.SetTerrainId(new(x, y), 26);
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
                        SourceCombatTerrainCatalog
                            .Get(arena.GetTerrainId(
                                new(neighborX, neighborY)))
                            .TileId == 22 &&
                        Roll(1, 10) <= 9)
                    {
                        arena.SetTerrainId(
                            new(neighborX, neighborY),
                            27);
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
        CombatArenaState arena,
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
            arena.SetTerrainId(
                new(x, y),
                checked((byte)(terrainId + 1)));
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
        x is >= 0 and <= CombatPosition.MaximumX &&
        y is >= 0 and <= CombatPosition.MaximumY;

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
