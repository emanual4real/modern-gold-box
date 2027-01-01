using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// What the exploration view shows: the party's place and the world around it. <see cref="Map"/> is null on the overland map, where only
/// the place (position, facing, time, moons) is known; the 3D view needs a map.
/// </summary>
public sealed record DkkViewScene(
    GeoMap? Map,
    int X,
    int Y,
    MapFacing Facing,
    byte Event,
    byte SkyA,
    byte SkyB,
    int Hour,
    IReadOnlyList<int> MoonPhases,
    byte ScriptId,
    int MinuteTens = 0,
    int Minute = 0,
    bool AutomapLocked = false,
    bool Searching = false,
    bool AutomapOn = false,
    byte MapId = 0,
    ExploredCells? Explored = null,
    ushort SpottedDoors = 0);
