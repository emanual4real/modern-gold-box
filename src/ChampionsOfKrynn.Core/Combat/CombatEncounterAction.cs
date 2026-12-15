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
    /// The action was taken by combatai.pas CombatAiControl (quick fight
    /// or a computer creature), not chosen from the player's menus. The
    /// view follows such actions by the AI's rules (combatai.pas:558-560,
    /// cbtacts.pas:416-428).
    /// </summary>
    public bool ComputerControlled { get; init; }

    /// <summary>
    /// For a fleeing computer creature's step (combatai.pas:499-503), the
    /// GDVars.inRange value that AiMoveStep's gfxEnabled test reads
    /// (line 444): the one left by an earlier AiMoveAttack pass
    /// (<see cref="CombatSession.AiInRange"/>). False for every other
    /// action, whose step follows the pass's own clear (line 515).
    /// </summary>
    public bool StaleInRange { get; init; }

    /// <summary>
    /// Session events recorded during the action that no command took into
    /// its own events (<see cref="CombatSession.TakeEvents"/>): a flee's
    /// "Got Away", and downs from spells, terrain and effects.
    /// </summary>
    public IReadOnlyList<CombatEvent> TrailingEvents { get; init; } = [];

    /// <summary>
    /// viewchar.pas:782-790: "uses an item" for a non-scroll item, printed
    /// before CastSpell; null for every other action.
    /// </summary>
    public CombatItemUsedEvent? ItemUse { get; init; }

    /// <summary>
    /// The action's events in source order: a move's attacks of
    /// opportunity, its step and step sound, and its guard attacks
    /// (<see cref="CombatMoveResult.Events"/>), then
    /// a sweep, a melee attack, a ranged attack, turn undead, or
    /// <see cref="ItemUse"/>, a spell's steps (<see cref="SpellEvents"/>)
    /// and CastSpell's clear of the item line, then the trailing session
    /// events.
    /// </summary>
    public IReadOnlyList<CombatEvent> Events =>
    [
        .. LeadingEvents,
        .. Movement?.Events ?? [],
        .. Sweep?.Events ?? [],
        .. Attack?.Events ?? [],
        .. Ranged?.Attack.Events ?? [],
        .. TurnUndead?.Events ?? [],
        .. ItemUse is { } used ? [used] : Array.Empty<CombatEvent>(),
        .. SpellEvents,
        .. ItemUse is null
            ? Array.Empty<CombatEvent>()
            : [new CombatItemLineClearedEvent()],
        .. TrailingEvents,
    ];

    /// <summary>
    /// The spell's events (<see cref="CombatSpellEffectResult.Events"/>).
    /// </summary>
    public IReadOnlyList<CombatEvent> SpellEvents => Spell?.Events ?? [];

    /// <summary>
    /// The action with the session's undrained events appended to its
    /// trailing events.
    /// </summary>
    public CombatEncounterAction WithSessionEvents(CombatSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var events = session.TakeEvents();
        return events.Count == 0
            ? this
            : this with { TrailingEvents = [.. TrailingEvents, .. events] };
    }
}
