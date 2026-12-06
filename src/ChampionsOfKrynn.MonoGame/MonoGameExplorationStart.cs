using ChampionsOfKrynn.Formats.Maps;

namespace ChampionsOfKrynn.MonoGame;

public sealed record MonoGameExplorationStart(
    GeoMap Map,
    int X,
    int Y,
    MapFacing Facing,
    string Label);
