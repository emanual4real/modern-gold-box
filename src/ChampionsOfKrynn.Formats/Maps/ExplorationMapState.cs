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

    /// <summary>Raised after each step into a cell.</summary>
    public event Action? Stepped;

    public GeoMap Map { get; private set; }
    public int X { get; private set; }
    public int Y { get; private set; }
    public MapFacing Facing { get; private set; }
    public byte Event { get; private set; }
    public byte WallAhead { get; private set; }
    public bool LeaveMap { get; private set; }

    public void LoadMap(GeoMap map)
    {
        Map = map ?? throw new ArgumentNullException(nameof(map));
        RefreshCell();
    }

    public void SetFacing(MapFacing facing)
    {
        EnsureFacing(facing);
        Facing = facing;
        WallAhead = GetWallType();
    }

    /// <summary>
    /// Moves the party as a script write to $C04B/$C04C does
    /// (eclmenu.pas:WriteGbvm, lines 687-695): the cell's event and the
    /// wall ahead keep their old values until a refresh.
    /// </summary>
    // PORT DEFECT: eclmenu.pas:689, 693 keep any ShortInt in mapState, and
    // only GetMapEvent (view3d.pas:262-273) and GetWallType bring it back
    // onto the map, 16 becoming 0 and -1 becoming 15. The port brings the
    // coordinate onto the map the same way when it is written, so a later
    // read of $C04B/$C04C returns the corrected value.
    public void AssignPosition(int? x = null, int? y = null)
    {
        if (x is { } newX)
        {
            X = OntoMap(newX);
        }

        if (y is { } newY)
        {
            Y = OntoMap(newY);
        }
    }

    /// <summary>
    /// Turns the party as a script write to $C04D does
    /// (eclmenu.pas:WriteGbvm, lines 697-712), without refreshing the wall
    /// ahead.
    /// </summary>
    public void AssignFacing(MapFacing facing)
    {
        EnsureFacing(facing);
        Facing = facing;
    }

    public MapFacing TurnLeft()
    {
        return Turn(-2);
    }

    public MapFacing TurnRight()
    {
        return Turn(2);
    }

    public MapFacing TurnAround()
    {
        return Turn(4);
    }

    /// <summary>
    /// explore.pas:MoveForward (lines 229-259), run when Up is chosen in
    /// the map menu's Exit menu: clears the zone's leave-map flag, then,
    /// when the barrier ahead lets the party through (type not 0) and the
    /// step would leave the 16x16 map, clamps the position to the edge and
    /// sets the flag. The party is already on that edge, so the clamp
    /// leaves the position as it is; the step itself is
    /// ResolveMovement's (MovePartyForward3D, which wraps).
    /// </summary>
    /// <returns>The new leave-map flag.</returns>
    public bool CheckLeaveMap()
    {
        LeaveMap = false;
        if (GetBarrierType() == 0)
        {
            return false;
        }
        var (nextX, nextY) = Facing switch
        {
            MapFacing.North => (X, Y - 1),
            MapFacing.East => (X + 1, Y),
            MapFacing.South => (X, Y + 1),
            MapFacing.West => (X - 1, Y),
            _ => throw new InvalidOperationException(),
        };
        if (nextX is < 0 or > 15 || nextY is < 0 or > 15)
        {
            X = Math.Clamp(nextX, 0, 15);
            Y = Math.Clamp(nextY, 0, 15);
            LeaveMap = true;
        }
        return LeaveMap;
    }

    public ExplorationMoveResult TryMoveForward()
    {
        LeaveMap = false;
        if (GetBarrierType() == 0)
        {
            return new(false, false, X, Y, Event);
        }

        var (nextX, nextY) = Facing switch
        {
            MapFacing.North => (X, Y - 1),
            MapFacing.East => (X + 1, Y),
            MapFacing.South => (X, Y + 1),
            MapFacing.West => (X - 1, Y),
            _ => throw new InvalidOperationException(),
        };
        LeaveMap =
            nextX is < 0 or > 15 ||
            nextY is < 0 or > 15;
        if (LeaveMap)
        {
            X = Math.Clamp(nextX, 0, 15);
            Y = Math.Clamp(nextY, 0, 15);
            return new(false, true, X, Y, Event);
        }

        X = nextX;
        Y = nextY;
        RefreshCell();
        Stepped?.Invoke();
        return new(true, false, X, Y, Event);
    }

    public ExplorationMoveResult MoveForward()
    {
        LeaveMap = false;
        (X, Y) = Step(X, Y, Facing);
        RefreshCell();
        Stepped?.Invoke();
        return new(true, false, X, Y, Event);
    }

    public void RefreshCell()
    {
        var offset = Y * 16 + X;
        Event = Map.Events.Span[offset];
        WallAhead = GetWallType();
    }

    public void OpenBarrierAhead()
    {
        var barriers = Map.Barriers.ToArray();
        SetBarrierPassable(
            barriers,
            X,
            Y,
            Facing);
        var (nextX, nextY) = Step(X, Y, Facing);
        SetBarrierPassable(
            barriers,
            nextX,
            nextY,
            Opposite(Facing));
        Map = Map with { Barriers = barriers };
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

    public byte GetBarrierType(MapFacing? facing = null) =>
        GetBarrierType(X, Y, facing ?? Facing);

    public byte GetBarrierType(int x, int y, MapFacing facing)
    {
        if (GetWallType(x, y, facing) == 0)
        {
            return 1;
        }

        var offset = WrapCoordinate(y) * 16 + WrapCoordinate(x);
        return facing switch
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

    public byte GetWallType(
        int x,
        int y,
        MapFacing facing)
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

    // view3d.pas:GetMapEvent, lines 268-270: above 15 becomes 0 and below
    // 0 becomes 15.
    private static int OntoMap(int coordinate) =>
        coordinate > 15 ? 0 : coordinate < 0 ? 15 : coordinate;

    private static int WrapCoordinate(int coordinate) =>
        (coordinate & 15);

    private MapFacing Turn(int steps)
    {
        Facing = (MapFacing)((((int)Facing + steps) & 7));
        WallAhead = GetWallType();
        return Facing;
    }

    private static (int X, int Y) Step(
        int x,
        int y,
        MapFacing facing) =>
        facing switch
        {
            MapFacing.North => (x, WrapCoordinate(y - 1)),
            MapFacing.East => (WrapCoordinate(x + 1), y),
            MapFacing.South => (x, WrapCoordinate(y + 1)),
            MapFacing.West => (WrapCoordinate(x - 1), y),
            _ => throw new InvalidOperationException(),
        };

    private static MapFacing Opposite(MapFacing facing) =>
        facing switch
        {
            MapFacing.North => MapFacing.South,
            MapFacing.East => MapFacing.West,
            MapFacing.South => MapFacing.North,
            MapFacing.West => MapFacing.East,
            _ => throw new InvalidOperationException(),
        };

    private static void SetBarrierPassable(
        byte[] barriers,
        int x,
        int y,
        MapFacing facing)
    {
        var offset = WrapCoordinate(y) * 16 + WrapCoordinate(x);
        barriers[offset] = facing switch
        {
            MapFacing.North => (byte)(
                barriers[offset] & 0xFC | 0x01),
            MapFacing.East => (byte)(
                barriers[offset] & 0xF3 | 0x04),
            MapFacing.South => (byte)(
                barriers[offset] & 0xCF | 0x10),
            MapFacing.West => (byte)(
                barriers[offset] & 0x3F | 0x40),
            _ => throw new InvalidOperationException(),
        };
    }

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
