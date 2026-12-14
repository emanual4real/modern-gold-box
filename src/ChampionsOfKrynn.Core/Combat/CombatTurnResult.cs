using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatTurnResult(
    int Roll,
    int Affected,
    bool AnyTurned,
    IReadOnlyList<CharacterId> Turned,
    IReadOnlyList<CharacterId> Destroyed)
{
    /// <summary>
    /// cbtacts.pas:690-733 TurnUndead's messages, prints, removals and
    /// downs in source order.
    /// </summary>
    public IReadOnlyList<CombatEvent> Events { get; init; } = [];
}
