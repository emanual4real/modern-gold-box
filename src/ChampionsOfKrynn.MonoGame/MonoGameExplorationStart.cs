using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.MonoGame;

public sealed record MonoGameExplorationStart(
    GeoMap Map,
    int X,
    int Y,
    MapFacing Facing,
    string Label,
    EclScript? SceneScript = null,
    Func<byte, GeoMap>? MapLoader = null,
    Func<byte, DaxPicture>? PictureLoader = null,
    Func<byte, EclScript>? ScriptLoader = null,
    Func<byte, WallSetDefinition>? WallSetLoader = null,
    Func<byte, DaxPicture>? SymbolLoader = null,
    IEclCreatureCatalog? CreatureCatalog = null);
