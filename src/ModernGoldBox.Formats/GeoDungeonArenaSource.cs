using ModernGoldBox.Engine;

namespace ModernGoldBox.Formats;

/// <summary>
/// A dungeon map as the arena builder reads it (both games: View3D.GetBarrierType,
/// GetWallType and GetMapEvent, for cells inside the 16 by 16 map).
/// </summary>
public sealed class GeoDungeonArenaSource : IDungeonArenaSource
{
    private readonly GeoMap map;

    public GeoDungeonArenaSource(GeoMap map)
    {
        this.map = map ??
            throw new ArgumentNullException(nameof(map));
    }

    public byte GetBarrierType(
        int x,
        int y,
        GridDirection direction)
    {
        var offset = ValidatePosition(x, y);
        if (GetWallType(x, y, direction) == 0)
        {
            return 1;
        }

        return direction switch
        {
            GridDirection.North =>
                (byte)(map.Barriers.Span[offset] & 0x03),
            GridDirection.East =>
                (byte)((map.Barriers.Span[offset] & 0x0C) >> 2),
            GridDirection.South =>
                (byte)((map.Barriers.Span[offset] & 0x30) >> 4),
            GridDirection.West =>
                (byte)((map.Barriers.Span[offset] & 0xC0) >> 6),
            _ => throw new ArgumentOutOfRangeException(
                nameof(direction)),
        };
    }

    public byte GetWallType(
        int x,
        int y,
        GridDirection direction)
    {
        var offset = ValidatePosition(x, y);
        return direction switch
        {
            GridDirection.North =>
                (byte)(map.NorthEastWalls.Span[offset] >> 4),
            GridDirection.East =>
                (byte)(map.NorthEastWalls.Span[offset] & 0x0F),
            GridDirection.South =>
                (byte)(map.SouthWestWalls.Span[offset] >> 4),
            GridDirection.West =>
                (byte)(map.SouthWestWalls.Span[offset] & 0x0F),
            _ => throw new ArgumentOutOfRangeException(
                nameof(direction)),
        };
    }

    public byte GetMapEvent(int x, int y) =>
        map.Events.Span[ValidatePosition(x, y)];

    private static int ValidatePosition(int x, int y)
    {
        if (x is < 0 or > 15 ||
            y is < 0 or > 15)
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                "Dungeon map coordinates are 0 through 15.");
        }
        return checked(y * 16 + x);
    }
}
