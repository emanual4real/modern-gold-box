using ChampionsOfKrynn.Formats.Presentation;

namespace ChampionsOfKrynn.MonoGame;

public sealed record MonoGameCombatSpriteResources(
    Func<byte, DaxPicture>? HeadLoader,
    Func<byte, DaxPicture>? BodyLoader,
    Func<byte, DaxPicture>? EnemyLoader,
    Func<byte, DaxPicture>? GenericLoader);
