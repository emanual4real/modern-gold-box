using ChampionsOfKrynn.Core.Combat.Events;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatSweepAttackResult(
    IReadOnlyList<(CombatantState Target, CombatAttackResult Result)> Attacks)
{
    /// <summary>
    /// cbtacts.pas:636-650 SweepAttack: "sweeps", then each target's attack
    /// events in order.
    /// </summary>
    public IReadOnlyList<CombatEvent> Events { get; init; } = [];
}
