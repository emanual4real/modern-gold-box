using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Core.Items;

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
    IEclCreatureCatalog? CreatureCatalog = null,
    BaseItemCatalog? ItemCatalog = null,
    Func<byte, IReadOnlyList<Item>>?
        FixedTreasureLoader = null,
    DaxPicture? CursorPicture = null,
    DaxPicture? DungeonCombatTiles = null,
    DaxPicture? WildernessCombatTiles = null,
    DaxPicture? RandomCombatTiles = null,
    MonoGameCombatSpriteResources? CombatSprites = null,
    Func<byte, DaxSpriteAnimation>? SpriteLoader = null,
    Func<byte, DaxPicture>? HeadLoader = null,
    Func<byte, DaxPicture>? BodyLoader = null,
    Func<byte, DaxPicture>? SkyLoader = null,
    GameDisk? Disk = null);
