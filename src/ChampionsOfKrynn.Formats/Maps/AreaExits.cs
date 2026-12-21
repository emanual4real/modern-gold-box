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
