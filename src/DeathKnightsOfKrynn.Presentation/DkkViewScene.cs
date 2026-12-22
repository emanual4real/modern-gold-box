using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>What the exploration view shows: the party's place and the world around it.</summary>
public sealed record DkkViewScene(
    GeoMap Map,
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
    bool Searching = false);
