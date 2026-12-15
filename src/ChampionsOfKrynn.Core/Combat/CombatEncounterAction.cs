using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;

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
    /// The steps of a cast that CastSpell ended before its handler: an
    /// effect-74 miscast's cast line (magic.pas:935-941). Empty for every
    /// other action.
    /// </summary>
    public IReadOnlyList<CombatEvent> MiscastEvents { get; init; } = [];

    /// <summary>
    /// The action's events in source order: a move's attacks of
    /// opportunity, its step and step sound, and its guard attacks
    /// (<see cref="CombatMoveResult.Events"/>), then
    /// a sweep, a melee attack, a ranged attack, turn undead, or
    /// <see cref="ItemUse"/>, a miscast's or a spell's steps
    /// (<see cref="MiscastEvents"/>, <see cref="SpellEvents"/>) and
    /// CastSpell's clear of row 23 (magic.pas:984), then the trailing
    /// session events.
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
        .. MiscastEvents,
        .. SpellEvents,
        .. ItemUse is null && !HasCastLine
            ? Array.Empty<CombatEvent>()
            : [new CombatItemLineClearedEvent()],
        .. TrailingEvents,
    ];

    /// <summary>
    /// Whether CastSpell printed its cast line (magic.pas:938 or 944), so
    /// row 23 holds "Spell:" until line 984 clears it. Row 23 is cleared
    /// only when it holds that line or the item line; the source's clear
    /// of an empty row draws nothing.
    /// </summary>
    private bool HasCastLine =>
        MiscastEvents.Concat(SpellEvents).Any(combatEvent =>
            combatEvent is CombatSpellPresentationEvent
            {
                Presentation.Kind: SpellPresentationEventKind.CastMessage,
            });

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
