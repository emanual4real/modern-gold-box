using ModernGoldBox.Formats;

namespace PoolOfRadiance.Formats.Maps;

/// <summary>
/// The walls of Pool of Radiance's maps that the party can walk through. The map data holds them as it holds any door,
/// so they are listed here from the area notes of the decompilation (tools/maps/areas: illusion_ids, illusion_edges).
/// </summary>
public static class PoolSecretWalls
{
    // By GEO block, the wall types that look like a wall: the castle (3 to 5), Kobold Caves (13), Sokal Keep (21) and the
    // pyramid (22, 23).
    private static readonly Dictionary<byte, byte[]> WallTypes = new()
    {
        [3] = [4], [4] = [4], [5] = [4], [13] = [1, 2, 10], [21] = [4], [22] = [4], [23] = [4],
    };

    public static bool Contains(byte mapId, int x, int y, MapFacing facing, byte wallType) =>
        (WallTypes.TryGetValue(mapId, out var types) && types.Contains(wallType)) ||
        // Tyranthraxus' tower (7): one side, seen from either of its cells.
        (mapId, x, y, facing) is (7, 5, 7, MapFacing.North) or (7, 5, 6, MapFacing.South);
}
