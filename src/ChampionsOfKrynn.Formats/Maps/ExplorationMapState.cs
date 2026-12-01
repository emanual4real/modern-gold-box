namespace ChampionsOfKrynn.Formats.Maps;

public sealed class ExplorationMapState
{
    public ExplorationMapState(
        GeoMap map,
        int x,
        int y,
        MapFacing facing)
    {
        Map = map ?? throw new ArgumentNullException(nameof(map));
        X = WrapCoordinate(x);
        Y = WrapCoordinate(y);
        EnsureFacing(facing);
        Facing = facing;
        RefreshCell();
    }

    public GeoMap Map { get; }
    public int X { get; private set; }
    public int Y { get; private set; }
    public MapFacing Facing { get; private set; }
    public byte Event { get; private set; }
    public byte WallAhead { get; private set; }

    public void SetFacing(MapFacing facing)
    {
        EnsureFacing(facing);
        Facing = facing;
        WallAhead = GetWallType();
    }

    public void MoveForward()
    {
        (X, Y) = Facing switch
        {
            MapFacing.North => (X, WrapCoordinate(Y - 1)),
            MapFacing.East => (WrapCoordinate(X + 1), Y),
            MapFacing.South => (X, WrapCoordinate(Y + 1)),
            MapFacing.West => (WrapCoordinate(X - 1), Y),
            _ => throw new InvalidOperationException(),
        };
        RefreshCell();
    }

    public void RefreshCell()
    {
        var offset = Y * 16 + X;
        Event = Map.Events.Span[offset];
        WallAhead = GetWallType();
    }

    public byte GetWallType(MapFacing? facing = null)
    {
        var selected = facing ?? Facing;
        EnsureFacing(selected);
        var offset = Y * 16 + X;
        return selected switch
        {
            MapFacing.North => (byte)(
                Map.NorthEastWalls.Span[offset] >> 4),
            MapFacing.East => (byte)(
                Map.NorthEastWalls.Span[offset] & 0x0F),
            MapFacing.South => (byte)(
                Map.SouthWestWalls.Span[offset] >> 4),
            MapFacing.West => (byte)(
                Map.SouthWestWalls.Span[offset] & 0x0F),
            _ => throw new InvalidOperationException(),
        };
    }

    public byte GetBarrierType(MapFacing? facing = null)
    {
        var selected = facing ?? Facing;
        if (GetWallType(selected) == 0)
        {
            return 1;
        }

        var offset = Y * 16 + X;
        return selected switch
        {
            MapFacing.North => (byte)(
                Map.Barriers.Span[offset] & 0x03),
            MapFacing.East => (byte)(
                (Map.Barriers.Span[offset] & 0x0C) >> 2),
            MapFacing.South => (byte)(
                (Map.Barriers.Span[offset] & 0x30) >> 4),
            MapFacing.West => (byte)(
                (Map.Barriers.Span[offset] & 0xC0) >> 6),
            _ => throw new InvalidOperationException(),
        };
    }

    public byte MaximumOpenDistance()
    {
        var x = X;
        var y = Y;
        byte distance = 0;
        while (distance < 2 && GetWallType(x, y, Facing) == 0)
        {
            distance++;
            (x, y) = Facing switch
            {
                MapFacing.North => (x, WrapCoordinate(y - 1)),
                MapFacing.East => (WrapCoordinate(x + 1), y),
                MapFacing.South => (x, WrapCoordinate(y + 1)),
                MapFacing.West => (WrapCoordinate(x - 1), y),
                _ => throw new InvalidOperationException(),
            };
        }

        return distance;
    }

    private byte GetWallType(int x, int y, MapFacing facing)
    {
        var offset = WrapCoordinate(y) * 16 + WrapCoordinate(x);
        return facing switch
        {
            MapFacing.North => (byte)(
                Map.NorthEastWalls.Span[offset] >> 4),
            MapFacing.East => (byte)(
                Map.NorthEastWalls.Span[offset] & 0x0F),
            MapFacing.South => (byte)(
                Map.SouthWestWalls.Span[offset] >> 4),
            MapFacing.West => (byte)(
                Map.SouthWestWalls.Span[offset] & 0x0F),
            _ => throw new InvalidOperationException(),
        };
    }

    private static int WrapCoordinate(int coordinate) =>
        (coordinate & 15);

    private static void EnsureFacing(MapFacing facing)
    {
        if (!Enum.IsDefined(facing))
        {
            throw new ArgumentOutOfRangeException(
                nameof(facing),
                facing,
                "Exploration facing must be a cardinal direction.");
        }
    }
}
