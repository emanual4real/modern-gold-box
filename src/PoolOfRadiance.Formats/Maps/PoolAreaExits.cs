using ModernGoldBox.Formats;

namespace PoolOfRadiance.Formats.Maps;

/// <summary>
/// The sides of Pool of Radiance's map cells that lead to another area. Each area script decides this its own way, so it
/// is listed here from them: what the step entry does when the party has walked off the map, and the exits the area notes
/// of the decompilation give elsewhere (tools/maps/areas: exits).
/// </summary>
public static class PoolAreaExits
{
    private const string All = "NESW";

    // By GEO block, the edges of the map that leave the area.
    private static readonly Dictionary<byte, string> Edges = new()
    {
        [0] = All, [1] = All, [2] = "NEW", [3] = "ES", [4] = "SW", [5] = "NW", [6] = All, [9] = All, [10] = All,
        [14] = "NES", [15] = All, [17] = All, [18] = All, [20] = All, [21] = All, [24] = "E", [28] = All, [29] = All,
        [31] = "NEW",
    };

    public static bool Contains(byte mapId, int x, int y, MapFacing facing)
    {
        var (onEdge, edge) = facing switch
        {
            MapFacing.North => (y == 0, 'N'),
            MapFacing.East => (x == 15, 'E'),
            MapFacing.South => (y == 15, 'S'),
            MapFacing.West => (x == 0, 'W'),
            _ => (false, ' '),
        };
        return (onEdge && Edges.TryGetValue(mapId, out var edges) && edges.Contains(edge)) ||
            // The ruined castle's way out (16) and a door inside Tyranthraxus' tower (7).
            (mapId, x, y, facing) is (16, 8, 15, MapFacing.South) or (7, 5, 7, MapFacing.West);
    }
}
