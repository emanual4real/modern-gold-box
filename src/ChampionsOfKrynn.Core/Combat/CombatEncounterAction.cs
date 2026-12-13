using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatEncounterAction(
    int Round,
    CharacterId Actor,
    CombatAiDecision Decision,
    CombatAttackResult? Attack = null,
    CombatMoveResult? Movement = null,
    CombatRangedAttackResult? Ranged = null,
    CombatSpellEffectResult? Spell = null,
    CombatTurnResult? TurnUndead = null,
    CombatFleeResult? Flee = null,
    CombatSweepAttackResult? Sweep = null,
    bool CastDelayed = false,
    IReadOnlyList<CharacterId>? Taunted = null)
{
    /// <summary>
    /// Events before the action itself: the side-panel print at the start
    /// of the actor's turn (combat.pas:208-210) or before a player's cast
    /// (cbtacts.pas:1276-1281).
    /// </summary>
    public IReadOnlyList<CombatEvent> LeadingEvents { get; init; } = [];

    /// <summary>
    /// The action's weapon-attack events in source order: attacks of
    /// opportunity and guard attacks made during a move (in the order
    /// they resolved), then a sweep, a melee attack or a ranged attack.
    /// Spells, turning, fleeing and effects do not record events yet.
    /// </summary>
    public IReadOnlyList<CombatEvent> Events =>
    [
        .. LeadingEvents,
        .. Movement?.Attacks.SelectMany(attack => attack.Result.Events) ?? [],
        .. Sweep?.Events ?? [],
        .. Attack?.Events ?? [],
        .. Ranged?.Attack.Events ?? [],
    ];
}
