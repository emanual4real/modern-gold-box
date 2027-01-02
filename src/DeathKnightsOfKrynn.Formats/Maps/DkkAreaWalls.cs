using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Maps;

/// <summary>
/// What the area map needs to know of the DKK maps and the engine does not record: the walls the party can walk through,
/// the sides that lead to another area, and the stairs. Read from the map data, the wall pictures and the scripts.
/// Keyed by GEO map id; scripts 81 and 84 play on map 80.
/// </summary>
public static class DkkAreaWalls
{
    // The wall types of each map whose picture is a wall with no opening in it. A passable side of one is a secret door.
    private static readonly Dictionary<byte, byte[]> PlainWalls = new()
    {
        [34] = [2, 3], [50] = [5], [51] = [4], [67] = [12], [82] = [2, 3, 7], [83] = [3],
        [96] = [5], [98] = [5], [99] = [4, 5],
    };

    // The wall types of each map whose picture is an open arch or doorway, read from the wall pictures.
    private static readonly Dictionary<byte, byte[]> Arches = new()
    {
        [32] = [8], [33] = [1], [34] = [1], [36] = [1], [48] = [8], [49] = [1], [50] = [1, 2, 10], [51] = [1, 2],
        [64] = [8], [67] = [1], [80] = [1], [82] = [10], [96] = [1], [97] = [1], [98] = [1], [99] = [1],
    };

    // Maps whose script leaves the area when the party walks off the map.
    private static readonly HashSet<byte> EdgeMaps =
        [32, 34, 36, 48, 49, 50, 51, 64, 66, 67, 80, 82, 83, 96];

    /// <summary>
    /// The id a town's explored squares and revealed doors are kept under: its map's, except for Dulcimer (script 81), which
    /// plays on Cerberus's map 80 and is kept under 81, an id no GEO map has.
    /// </summary>
    public static byte ExploredId(byte mapId, byte scriptId) => (mapId, scriptId) is (80, 81) ? (byte)81 : mapId;

    /// <summary>Whether a passable side of this wall type looks like a wall.</summary>
    public static bool IsSecret(byte mapId, byte wallType) =>
        PlainWalls.TryGetValue(mapId, out var types) && types.Contains(wallType);

    /// <summary>Whether a passable side of this wall type is an open arch.</summary>
    public static bool IsArch(byte mapId, byte wallType) =>
        Arches.TryGetValue(mapId, out var types) && types.Contains(wallType);

    /// <summary>Whether walking through a door on this side leaves the area.</summary>
    public static bool IsExit(byte mapId, int x, int y, MapFacing facing)
    {
        var onEdge = facing switch
        {
            MapFacing.North => y == 0,
            MapFacing.East => x == 15,
            MapFacing.South => y == 15,
            MapFacing.West => x == 0,
            _ => false,
        };
        return (onEdge && EdgeMaps.Contains(mapId)) || IsScriptedExit(mapId, x, y, facing);
    }

    /// <summary>
    /// Whether a script takes the party out of the area from this side of its cell. Unlike an exit at the map's edge, it
    /// counts even where the map data has a solid wall.
    /// </summary>
    public static bool IsScriptedExit(byte mapId, int x, int y, MapFacing facing) =>
        // Exits the scripts take at one cell: ECL1 script 33 (events 14 and 15), ECL3 scripts 80, 81 and 84 (event 26), and
        // ECL3 script 99 (event 1). The gate on map 80 is a solid side in the map data.
        (mapId, x, y, facing) is
            (33, 0, 15, MapFacing.North) or
            (33, 15, 3, MapFacing.West) or
            (80, 15, 8, MapFacing.East) or
            (99, 7, 15, MapFacing.South);

    /// <summary>Whether a cell side has stairs, or a tunnel up or down.</summary>
    public static bool IsStairs(byte mapId, int x, int y, MapFacing facing) =>
        (mapId, x, y, facing) is
            // ECL1 script 34: the tunnel (events 13 and 15) and the stairs down (event 18).
            (34, 2, 11, MapFacing.West) or (34, 1, 11, MapFacing.East) or (34, 4, 7, MapFacing.East) or
            // ECL1 script 36: the tower stairs behind the doors of the event 14 cells.
            (36, 11, 3, MapFacing.East) or (36, 12, 3, MapFacing.West) or
            (36, 3, 6, MapFacing.East) or (36, 4, 6, MapFacing.West) or
            (36, 3, 9, MapFacing.East) or (36, 4, 9, MapFacing.West) or
            (36, 11, 12, MapFacing.East) or (36, 12, 12, MapFacing.West) or
            // ECL3 scripts 96, 97 and 98.
            (96, 14, 0, MapFacing.North) or
            (97, 8, 1, MapFacing.East) or (97, 8, 14, MapFacing.East) or
            (98, 8, 14, MapFacing.East);

    /// <summary>
    /// ECL3 script 99: whether a thief or elf has spotted the secret door on this side. The cells with events 3 to 10
    /// each check one side, and <paramref name="spotted"/> (the script's variable at $4CDE) has a bit for each.
    /// </summary>
    public static bool IsSpotted(byte mapId, int eventCode, MapFacing facing, ushort spotted)
    {
        var check = (eventCode & 63) - 3;
        if (mapId != 99 || check is < 0 or > 7)
        {
            return false;
        }

        MapFacing[] sides =
        [
            MapFacing.North, MapFacing.West, MapFacing.East, MapFacing.West,
            MapFacing.East, MapFacing.East, MapFacing.West, MapFacing.South,
        ];
        return sides[check] == facing && (spotted & (1 << check)) != 0;
    }
}
