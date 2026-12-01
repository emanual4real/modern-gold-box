using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatTurnResult(
    int Roll,
    int Affected,
    bool AnyTurned,
    IReadOnlyList<CharacterId> Turned,
    IReadOnlyList<CharacterId> Destroyed);
