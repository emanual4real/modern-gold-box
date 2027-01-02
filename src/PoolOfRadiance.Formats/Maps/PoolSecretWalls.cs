using ModernGoldBox.Formats;

namespace PoolOfRadiance.Formats.Maps;

/// <summary>
/// The walls of Pool of Radiance's maps that the party can walk through. The map data holds them as it holds any door,
/// so they are listed here from the wall graphics and the area notes of the decompilation (tools/maps/areas: illusion_ids, illusion_edges).
/// </summary>
public static class PoolSecretWalls
{
    // By GEO block, the wall types that look like a wall: the castle (3 to 5), Kobold Caves (13), Sokal Keep (21) and the
    // pyramid (22, 23).
    private static readonly Dictionary<byte, byte[]> WallTypes = new()
    {
        [3] = [4], [4] = [4], [5] = [4], [13] = [1, 2, 10], [21] = [4], [22] = [4], [23] = [4],
    };

    // Single sides that are drawn without a door in an area where the wall type otherwise blocks, checked against the wall
    // graphics each area's script loads. Where the far side of one is a wall too, it is listed with it.
    private static readonly HashSet<(byte MapId, int X, int Y, MapFacing Facing)> Sides =
    [
        // New Phlan (0).
        (0, 1, 13, MapFacing.South), (0, 1, 14, MapFacing.North),
        // The buccaneer base (1): the animal pen's gate, drawn as its fence.
        (1, 11, 6, MapFacing.East), (1, 12, 6, MapFacing.West),
        // The textile house (2): through the vines, the hidden gate east, and the door Skullcrusher tells of.
        (2, 13, 2, MapFacing.East), (2, 14, 2, MapFacing.West), (2, 15, 3, MapFacing.East),
        (2, 11, 14, MapFacing.East), (2, 12, 14, MapFacing.West),
        // The castle's north-west quarter (3).
        (3, 12, 14, MapFacing.South), (3, 13, 14, MapFacing.South),
        // Tyranthraxus' tower (7): one side, seen from either of its cells.
        (7, 5, 7, MapFacing.North), (7, 5, 6, MapFacing.South),
        // The graveyard (10): the black marble crypt.
        (10, 15, 1, MapFacing.North), (10, 15, 0, MapFacing.South),
        // Podal Plaza (18): one way.
        (18, 5, 14, MapFacing.North),
        // The slums (20): the treasure room.
        (20, 1, 0, MapFacing.West), (20, 0, 0, MapFacing.East),
        // Sokal Keep (21).
        (21, 6, 1, MapFacing.North), (21, 6, 0, MapFacing.South),
        // The Zhentil outpost (28): each one way.
        (28, 2, 0, MapFacing.South), (28, 11, 11, MapFacing.East),
        // The hidden catacombs (32).
        (32, 4, 5, MapFacing.East), (32, 5, 5, MapFacing.West), (32, 5, 7, MapFacing.South), (32, 5, 8, MapFacing.North),
        (32, 7, 7, MapFacing.South), (32, 7, 8, MapFacing.North),
    ];

    public static bool Contains(byte mapId, int x, int y, MapFacing facing, byte wallType) =>
        (WallTypes.TryGetValue(mapId, out var types) && types.Contains(wallType)) || Sides.Contains((mapId, x, y, facing));
}
