namespace ChampionsOfKrynn.Formats.Maps;

/// <summary>
/// The sides of map cells that lead to another area or overland when the
/// party walks through them. The CoK scripts decide this each in their own
/// way, so it is listed here from them.
/// </summary>
public static class AreaExits
{
    // Maps whose script loads another script when the party leaves the map.
    // Maps 97 and 98 are left out: their scripts block the edge.
    private static readonly HashSet<byte> EdgeMaps =
        [32, 34, 48, 49, 50, 64, 66, 67, 68, 80, 81, 82, 99];

    // The wall type that draws stairs, by map: each map's wall sets put the
    // stairs picture in one slot.
    private static readonly Dictionary<byte, byte> StairsWalls = new()
    {
        [48] = 1, [49] = 1, [57] = 8, [64] = 8, [66] = 1, [67] = 1,
        [68] = 8, [80] = 6, [81] = 1, [82] = 11, [96] = 1,
    };

    /// <summary>Whether a cell side has stairs.</summary>
    /// <param name="wallType">The side's wall type on the map.</param>
    public static bool IsStairs(
        byte mapId,
        int x,
        int y,
        MapFacing facing,
        int wallType) =>
        (StairsWalls.TryGetValue(mapId, out var stairs) && wallType == stairs) ||
        // Stairs down that are drawn as a dark passage: ECL1 script 33,
        // $8E52 (on map 32), and ECL3 script 82, $8CD4.
        (mapId, x, y, facing) is
            (32, 9, 0, MapFacing.North) or
            (82, 12, 0, MapFacing.North);

    public static bool Contains(byte mapId, int x, int y, MapFacing facing)
    {
        var onEdge = facing switch
        {
            MapFacing.North => y == 0,
            MapFacing.East => x == 15,
            MapFacing.South => y == 15,
            MapFacing.West => x == 0,
            _ => false,
        };

        // ECL3 script 81, $8170: leaving from this cell stays on the map.
        if (onEdge && (mapId, x, y) != (81, 15, 15))
        {
            return EdgeMaps.Contains(mapId);
        }

        // Exits inside a map: ECL2 script 64, $8226 (stairs to script 66),
        // and ECL3 script 97, $819C (to script 98).
        return (mapId, x, y, facing) is
            (64, 8, 14, MapFacing.South) or
            (97, 6, 8, MapFacing.North) or
            (97, 7, 8, MapFacing.North);
    }
}
