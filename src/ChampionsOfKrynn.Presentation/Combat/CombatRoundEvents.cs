using ChampionsOfKrynn.Core.Combat.Events;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// Events recorded as a round ended, shown after the first
/// <paramref name="ActionCount"/> actions.
/// </summary>
public sealed record CombatRoundEvents(
    int ActionCount,
    IReadOnlyList<CombatEvent> Events);
