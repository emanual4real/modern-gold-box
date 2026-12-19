namespace ChampionsOfKrynn.Core.Exploration;

public sealed class OverlandMovementState
{
    public const int MaximumX = 37;
    public const int MaximumY = 14;

    private readonly IOverlandPositionStore position;

    public OverlandMovementState(
        int x,
        int y,
        OverlandFacing facing = OverlandFacing.North)
        : this(new OverlandPositionFields(), facing)
    {
        X = ClampX(x);
        Y = ClampY(y);
        PreviousX = X;
        PreviousY = Y;
    }

    /// <summary>
    /// An overland cursor kept in <paramref name="position"/>, such as the
    /// zone-0 words partyX and partyY, which the scripts also write. The
    /// stored position is taken as it is, unclamped, as the source draws
    /// and steps from it (mapcurs.pas:29-41; explore.pas:294-302).
    /// </summary>
    public OverlandMovementState(
        IOverlandPositionStore position,
        OverlandFacing facing = OverlandFacing.North)
    {
        this.position = position ??
            throw new ArgumentNullException(nameof(position));
        Facing = facing;
        PreviousX = position.X;
        PreviousY = position.Y;
    }

    public int X
    {
        get => position.X;
        private set => position.X = value;
    }

    public int Y
    {
        get => position.Y;
        private set => position.Y = value;
    }

    public int PreviousX { get; private set; }
    public int PreviousY { get; private set; }
    public OverlandFacing Facing { get; private set; }

    public OverlandMoveResult Move(OverlandFacing facing)
    {
        Facing = facing;
        PreviousX = X;
        PreviousY = Y;
        var (deltaX, deltaY) = facing switch
        {
            OverlandFacing.North => (0, -1),
            OverlandFacing.NorthEast => (1, -1),
            OverlandFacing.East => (1, 0),
            OverlandFacing.SouthEast => (1, 1),
            OverlandFacing.South => (0, 1),
            OverlandFacing.SouthWest => (-1, 1),
            OverlandFacing.West => (-1, 0),
            OverlandFacing.NorthWest => (-1, -1),
            _ => throw new ArgumentOutOfRangeException(
                nameof(facing),
                facing,
                "Overland facing must be cardinal."),
        };
        // explore.pas:296-301: the Word plus the delta is stored in a
        // ShortInt (range checks off, TPC.CFG /$R-), then clamped.
        X = ClampX(unchecked((sbyte)(X + deltaX)));
        Y = ClampY(unchecked((sbyte)(Y + deltaY)));
        return new(
            X != PreviousX || Y != PreviousY,
            PreviousX,
            PreviousY,
            X,
            Y,
            12);
    }

    /// <summary>
    /// Moves the party as a script write to $C04B/$C04C does on the
    /// overland map (eclmenu.pas:WriteGbvm, lines 687-695).
    /// </summary>
    // PORT DEFECT: eclmenu.pas:689, 693 store any ShortInt in mapState; the
    // port keeps the overland position on the map, as Move does.
    public void AssignPosition(int? x = null, int? y = null)
    {
        if (x is { } newX)
        {
            X = ClampX(newX);
        }

        if (y is { } newY)
        {
            Y = ClampY(newY);
        }
    }

    /// <summary>
    /// Turns the party as a script write to $C04D does
    /// (eclmenu.pas:WriteGbvm, lines 697-712).
    /// </summary>
    public void AssignFacing(OverlandFacing facing) =>
        Facing = facing;

    private static int ClampX(int value) =>
        Math.Clamp(value, 0, MaximumX);

    private static int ClampY(int value) =>
        Math.Clamp(value, 0, MaximumY);
}
