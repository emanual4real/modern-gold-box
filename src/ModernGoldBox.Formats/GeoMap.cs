namespace ModernGoldBox.Formats;

public sealed record GeoMap(
    ReadOnlyMemory<byte> NorthEastWalls,
    ReadOnlyMemory<byte> SouthWestWalls,
    ReadOnlyMemory<byte> Events,
    ReadOnlyMemory<byte> Barriers)
{
    public const int Size = 16;

    /// <summary>The wall on one side of a cell on the map, 0 for none.</summary>
    public byte WallType(int x, int y, MapFacing facing)
    {
        var offset = Offset(x, y);
        return facing switch
        {
            MapFacing.North => (byte)(NorthEastWalls.Span[offset] >> 4),
            MapFacing.East => (byte)(NorthEastWalls.Span[offset] & 0x0F),
            MapFacing.South => (byte)(SouthWestWalls.Span[offset] >> 4),
            MapFacing.West => (byte)(SouthWestWalls.Span[offset] & 0x0F),
            _ => throw new ArgumentOutOfRangeException(nameof(facing), facing, "Not a compass point."),
        };
    }

    /// <summary>
    /// What stands in the way on one side of a cell: 1 where there is no wall,
    /// else the two barrier bits of that side (0 blocks the party).
    /// </summary>
    public byte BarrierType(int x, int y, MapFacing facing)
    {
        if (WallType(x, y, facing) == 0)
        {
            return 1;
        }
        var barriers = Barriers.Span[Offset(x, y)];
        return facing switch
        {
            MapFacing.West => (byte)((barriers & 0xC0) >> 6),
            MapFacing.South => (byte)((barriers & 0x30) >> 4),
            MapFacing.East => (byte)((barriers & 0x0C) >> 2),
            _ => (byte)(barriers & 0x03),
        };
    }

    /// <summary>The event of a cell on the map.</summary>
    public byte EventAt(int x, int y) => Events.Span[Offset(x, y)];

    private static int Offset(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)x, (uint)Size, nameof(x));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)y, (uint)Size, nameof(y));
        return y * Size + x;
    }
}
