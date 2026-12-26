using ModernGoldBox.Core.Characters;
using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatEncounterCoordinator
{
    private readonly CombatAiPolicy ai;
    private readonly CombatMoralePolicy morale = new();
    private readonly CombatAiStepService aiSteps;
    private readonly CombatTargetAcquisitionService targetAcquisition;
    private readonly CombatAiItemSelectionService itemSelection;
    private readonly bool itemUseAvailable;
    private readonly CombatMoveCommand move;
    private readonly CombatAttackCommand attack;
    private readonly CombatRangedAttackCommand ranged;
    private readonly CombatSpellCommand? spell;
    private readonly CombatSpellEffectDispatcher? spellEffects;
    private readonly CombatTurnUndeadCommand? turnUndead;
    private readonly CombatFleeCommand flee;
    private readonly Func<CombatantState, Item?> ammunition;
    private readonly CombatSpellCatalog? spells;
    private readonly CombatAiEquipmentService? equipment;
    private readonly CombatWeaponCatalog? weapons;

    public CombatEncounterCoordinator(
        CombatAttackCommand attack,
        CombatSpellCatalog? spells = null,
        CombatTurnUndeadCommand? turnUndead = null,
        Func<CombatantState, Item?>? ammunition = null,
        BaseItemCatalog? baseItems = null,
        CombatWeaponCatalog? weapons = null)
    {
        this.attack = attack ?? throw new ArgumentNullException(nameof(attack));
        if (weapons is not null && baseItems is null)
        {
            throw new ArgumentException(
                "The weapon catalog requires a base-item catalog.");
        }
        ai = new(attack.Random);
        aiSteps = new(attack.Random);
        targetAcquisition = new(attack.Random);
        itemSelection = new(attack.Random);
        this.spells = spells;
        move = new(attack);
        ranged = new(attack);
        flee = new(attack.Random);
        itemUseAvailable = false;
        if (spells is not null)
        {
            var itemUse = baseItems is null
                ? null
                : new ItemUseService(
                    new ItemInventoryService(
                        new CharacterInventoryCalculator(baseItems)));
            spell = new(spells, attack.Random, itemUse);
            spellEffects = new(spells, attack.Random);
            itemUseAvailable = itemUse is not null;
        }

        this.turnUndead = turnUndead;
        this.ammunition = ammunition ?? (_ => null);
        equipment = baseItems is null || weapons is null
            ? null
            : new(baseItems);
        this.weapons = weapons;
    }

    public CombatEncounterResult Run(
        CombatSession session,
        CombatEncounterOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        options ??= new();
        session.WeaponCatalog ??= weapons;
        if (options.PartyFacing is > 7)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "The party facing must be a source direction from 0 through 7.");
        }
        var actions = new List<CombatEncounterAction>();
        var rounds = new List<CombatRoundResult>();
        session.Start(checked((byte)options.HostileHitPointPercent));
        CombatRoundResult? finalRound = null;
        while (session.Round < options.MaximumRounds)
        {
            session.BeginRound(
                session.Round == 0 ? options.SurpriseMask : (byte)0);
            while (session.Current is { } current)
            {
                actions.AddRange(TakeTurn(
                    session,
                    current,
                    options,
                    prepare: true));
                session.AdvanceTurn();
            }

            finalRound = session.EndRound();
            rounds.Add(finalRound);
            if (finalRound.Complete)
            {
                break;
            }
        }

        if (finalRound is null)
        {
            throw new InvalidOperationException("The combat did not run any rounds.");
        }

        var end = session.EndAndCleanup(
            finalRound.Outcome == CombatOutcome.Continuing
                ? CombatOutcome.RoundLimit
                : finalRound.Outcome);
        return new(end, actions, rounds);
    }

    public IReadOnlyList<CombatEncounterAction> RunCurrentTurn(
        CombatSession session,
        CombatEncounterOptions? options = null,
        bool prepare = true)
    {
        var turn = BeginTurn(session, options, prepare);
        var actions = new List<CombatEncounterAction>();
        while (turn.Next() is { } action)
        {
            actions.Add(action);
        }
        return actions;
    }

    /// <summary>
    /// Starts the current creature's computer-controlled turn without
    /// running it: each <see cref="CombatAiTurn.Next"/> runs one pass.
    /// </summary>
    public CombatAiTurn BeginTurn(
        CombatSession session,
        CombatEncounterOptions? options = null,
        bool prepare = true)
    {
        ArgumentNullException.ThrowIfNull(session);
        options ??= new();
        var current = session.Current ??
            throw new InvalidOperationException(
                "The combat has no current combatant.");
        return new(
            this,
            session,
            current,
            options,
            prepare);
    }

    private List<CombatEncounterAction> TakeTurn(
        CombatSession session,
        CombatantState current,
        CombatEncounterOptions options,
        bool prepare)
    {
        var turn = new CombatAiTurn(
            this,
            session,
            current,
            options,
            prepare);
        var actions = new List<CombatEncounterAction>();
        while (turn.Next() is { } action)
        {
            actions.Add(action);
        }
        return actions;
    }

    /// <summary>
    /// One creature's turn under the computer (combat.pas:196-217
    /// CreatureAction, then combatai.pas:67-113 CombatAiControl): the
    /// turn's opening, then up to 20 policy passes while it has
    /// initiative, stopping at a queued cast.
    /// </summary>
    internal IEnumerable<CombatEncounterAction> RunTurn(CombatAiTurn turn)
    {
        var session = turn.Session;
        var current = turn.Creature;
        // combat.pas:208-210: panelDirty := 1 and CombatPrintCreatureInfo
        // as the creature's turn begins.
        IReadOnlyList<CombatEvent> leading =
        [
            new CombatCreatureInfoEvent(
                CombatCreatureInfoSnapshot.Capture(current)),
        ];
        var first = true;
        CombatEncounterAction Lead(CombatEncounterAction action)
        {
            action = action with { ComputerControlled = true };
            if (!first)
            {
                return action;
            }
            first = false;
            return action with
            {
                LeadingEvents = [.. leading, .. action.LeadingEvents],
            };
        }

        if (turn.Prepare && !session.PrepareTurn(current).CanAct)
        {
            yield return Lead(EndActions(
                    session,
                    current,
                    new(CombatAiIntent.Done))
                .WithSessionEvents(session));
            yield break;
        }

        if (Open(turn))
        {
            // combatai.pas:91-92: the turn ends after its opening.
            var opening = session.TakeEvents();
            if (opening.Count > 0)
            {
                leading = [.. leading, .. opening];
                yield return Lead(new(
                    session.Round,
                    current.Character.Identity.Id,
                    new(CombatAiIntent.Done)));
            }
            yield break;
        }
        leading = [.. leading, .. session.TakeEvents()];

        var navigation = new CombatAiNavigation(
            targetAcquisition,
            FinishAiTurn);
        for (var policyIteration = 1;
             policyIteration <= 20 &&
             current.Initiative > 0 &&
             current.Initiative != CombatSession.TurnFinishedInitiative;
             policyIteration++)
        {
            var action = ExecuteTurn(
                    turn,
                    navigation,
                    firstPass: policyIteration == 1)
                .WithSessionEvents(session);
            yield return Lead(action);
            if (current.QueuedSpell is not null)
            {
                break;
            }
        }

        // combatai.pas:505-506: a creature returned to manual control
        // (initiative TURN_FINISHED_INITIATIVE) stops without finishing
        // the round. combatai.pas:101-102: a spell SelectSpellToCast began
        // ends the turn with actionComplete True and no FinishRound, so a
        // delayed cast keeps its initiative and spellCast (cbtacts.pas:
        // 1288-1300) and resolves when its turn comes back (lines 95-98).
        // Before 2026-12-15 the port ran FinishAiTurn here, whose guard or
        // EndActions cleared the queued spell, so no delayed computer cast
        // ever resolved.
        if (current.QueuedSpell is null &&
            current.Initiative > 0 &&
            current.Initiative != CombatSession.TurnFinishedInitiative)
        {
            FinishAiTurn(current);
        }
    }

    /// <summary>
    /// combatai.pas:72-92, CombatAiControl's opening: CheckKeystroke, the
    /// approach pattern, CheckMorale (skipped once the key ended the
    /// turn) and "flees in panic". Returns true when the turn is over.
    /// </summary>
    private bool Open(CombatAiTurn turn)
    {
        var session = turn.Session;
        var current = turn.Creature;
        var complete = turn.CheckKeystroke();
        // Lines 73-74 clear the bottom line and message window; the
        // presentation starts each action with them clear.
        if (!current.IsInPlay)
        {
            // Lines 75-76.
            current.EndActions();
            complete = true;
        }
        CombatAiPolicy.RollStance(current, attack.Random);
        if (!complete)
        {
            complete = CheckMorale(turn);
        }
        if (current.Fleeing && !current.Panicked)
        {
            // Lines 89-90.
            session.RecordEvent(new CombatCreatureMessageEvent(
                current.Character.Identity.Id,
                "flees in panic",
                Pause: true));
        }
        return complete;
    }

    /// <summary>
    /// combatai.pas:659-702 CheckMorale. Returns true on surrender.
    /// </summary>
    private bool CheckMorale(CombatAiTurn turn)
    {
        var session = turn.Session;
        var current = turn.Creature;
        var result = morale.Check(
            current,
            turn.HostileHitPointPercent,
            turn.Options.HostileMoraleBase,
            GetFastestEnemyMovement(session, current),
            session.PartyMovementModifier);
        if (current.Panicked)
        {
            // Line 670.
            session.RecordEvent(new CombatCreatureMessageEvent(
                current.Character.Identity.Id,
                "is forced to flee",
                Pause: true));
        }
        if (result.Outcome != CombatMoraleOutcome.Surrenders)
        {
            return false;
        }
        // Lines 699-701.
        session.PutOutOfPlayWithStatus(
            current,
            CreatureStatus.Unconscious,
            // DECIDED (user, 2026-12-26): DKK's lowercase wording (DKK gdconsts.pas:1023-1095) in both games; CoK writes
            // 'Surrenders' (combatai.pas:701).
            "surrenders");
        current.EndActions();
        return true;
    }

    public CombatEncounterAction ExecutePlayerSpell(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        SpellId spell,
        SpellCastSource? source = null,
        IReadOnlyList<CombatantState>? pickedTargets = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        return ExecuteSpell(
            session,
            caster,
            new(
                source?.Kind == SpellCastSourceKind.Item
                    ? CombatAiIntent.UseItem
                    : CombatAiIntent.CastSpell,
                target.Character.Identity.Id,
                spell,
                source?.Item),
            source,
            pickedTargets ?? NoComputerPicks);
    }

    /// <summary>
    /// Whether the spell waits for a cast delay (cbtacts.pas:1284). The
    /// player begins such a spell with <see cref="BeginPlayerDelayedSpell"/>,
    /// with no aim; the aim comes when the spell resolves.
    /// </summary>
    public bool IsSpellDelayed(SpellId spellId) =>
        spell?.IsDelayed(spellId) ?? false;

    /// <summary>
    /// cbtacts.pas:1283-1300 CastSpellCombat for a player's spell with a
    /// cast delay: 'Begins Casting' and the delay, with no aim
    /// (CastSpell, and with it the aim menu, runs when the spell
    /// resolves).
    /// </summary>
    public CombatEncounterAction BeginPlayerDelayedSpell(
        CombatSession session,
        CombatantState caster,
        SpellId spellId,
        SpellCastSource? source = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        var command = RequireSpellCommand();
        var cast = command.BeginDelayed(
            session,
            caster,
            spellId,
            source);
        return new(
            session.Round,
            caster.Character.Identity.Id,
            new(
                source?.Kind == SpellCastSourceKind.Item
                    ? CombatAiIntent.UseItem
                    : CombatAiIntent.CastSpell,
                caster.Character.Identity.Id,
                spellId,
                source?.Item),
            CastDelayed: cast.Delayed);
    }

    /// <summary>
    /// combat.pas:238-242 ManualControl: a manually played creature with
    /// spellCast set clears it and runs CastSpell(spellId, 0, 1, done),
    /// then EndActions. This is CastSpell's start, before the aim menu:
    /// the effect-74 miscast (magic.pas:935-941). Returns the miscast
    /// action, which ends the turn, or null when the player goes on to
    /// aim (<see cref="CompleteQueuedPlayerSpell"/>,
    /// <see cref="CompleteQueuedPlayerSpellAt"/> or
    /// <see cref="AbortQueuedPlayerSpell"/>).
    /// </summary>
    public CombatEncounterAction? ResumeQueuedPlayerSpell(
        CombatSession session,
        CombatantState caster)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        var queuedSpell = caster.QueuedSpell ??
            throw new InvalidOperationException(
                "The combatant has no pending spell to complete.");
        var miscast = RequireSpellCommand().ResumeQueued(session, caster);
        return miscast is null
            ? null
            : WithMiscast(
                new(
                    session.Round,
                    caster.Character.Identity.Id,
                    new(
                        CombatAiIntent.CastSpell,
                        caster.Character.Identity.Id,
                        queuedSpell)),
                miscast);
    }

    /// <summary>
    /// The rest of ManualControl's CastSpell for a queued spell aimed at a
    /// creature (and the picks the aim menu made), then the handler.
    /// <paramref name="fireShieldChoice"/> carries Fire Shield's answer
    /// (magic.pas:2182), which the handler asks for.
    /// </summary>
    public CombatEncounterAction CompleteQueuedPlayerSpell(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        IReadOnlyList<CombatantState>? pickedTargets = null,
        FireShieldChoice? fireShieldChoice = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        var command = RequireSpellCommand();
        var queuedSpell = caster.QueuedSpell ??
            throw new InvalidOperationException(
                "The combatant has no pending spell to complete.");
        var completed = command.Complete(
            session,
            caster,
            target,
            pickedTargets,
            fireShieldChoice);
        var effect = spellEffects!.Dispatch(session, completed);
        return new(
            session.Round,
            caster.Character.Identity.Id,
            new(CombatAiIntent.CastSpell, completed.Target, queuedSpell),
            Spell: effect);
    }

    /// <summary>
    /// <see cref="CompleteQueuedPlayerSpell"/> for a queued spell aimed at
    /// a cell with the manual cursor.
    /// </summary>
    public CombatEncounterAction CompleteQueuedPlayerSpellAt(
        CombatSession session,
        CombatantState caster,
        CombatPosition targetPosition)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        var command = RequireSpellCommand();
        var queuedSpell = caster.QueuedSpell ??
            throw new InvalidOperationException(
                "The combatant has no pending spell to complete.");
        var completed = command.CompleteAtPosition(
            session,
            caster,
            targetPosition);
        var effect = spellEffects!.Dispatch(session, completed);
        return new(
            session.Round,
            caster.Character.Identity.Id,
            new(CombatAiIntent.CastSpell, completed.Target, queuedSpell),
            Spell: effect);
    }

    /// <summary>
    /// magic.pas:983-988: Yes to 'Abort Spell? ' after leaving the aim
    /// menu prints 'Spell Aborted' and loses the spell; ManualControl's
    /// EndActions ends the turn.
    /// </summary>
    public CombatEncounterAction AbortQueuedPlayerSpell(
        CombatSession session,
        CombatantState caster)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        var queuedSpell = caster.QueuedSpell ??
            throw new InvalidOperationException(
                "The combatant has no pending spell to complete.");
        RequireSpellCommand().AbortQueued(session, caster);
        return new(
            session.Round,
            caster.Character.Identity.Id,
            new(
                CombatAiIntent.CastSpell,
                caster.Character.Identity.Id,
                queuedSpell));
    }

    private CombatSpellCommand RequireSpellCommand() =>
        spell is not null && spellEffects is not null
            ? spell
            : throw new InvalidOperationException(
                "Spell actions require a spell catalog.");

    // The player's picks were made in the aim menu; an empty marker keeps
    // the computer's pick loop out of a player's single-pick cast.
    private static readonly IReadOnlyList<CombatantState> NoComputerPicks =
        Array.Empty<CombatantState>();

    public CombatEncounterAction ExecutePlayerSpellAt(
        CombatSession session,
        CombatantState caster,
        CombatPosition targetPosition,
        SpellId spellId,
        SpellCastSource? source = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        if (spell is null || spellEffects is null)
        {
            throw new InvalidOperationException(
                "Spell actions require a spell catalog.");
        }
        var cast = spell.IsDelayed(spellId)
            ? spell.BeginDelayed(session, caster, spellId, source)
            : spell.BeginAtPosition(
                session,
                caster,
                targetPosition,
                spellId,
                source);
        var effect =
            cast.Succeeded && cast.Completed
                ? spellEffects.Dispatch(session, cast)
                : null;
        return WithItemUse(WithMiscast(new(
            session.Round,
            caster.Character.Identity.Id,
            new(
                source?.Kind == SpellCastSourceKind.Item
                    ? CombatAiIntent.UseItem
                    : CombatAiIntent.CastSpell,
                cast.Target,
                spellId,
                source?.Item),
            Spell: effect,
            CastDelayed: cast.Delayed), cast));
    }

    /// <summary>
    /// magic.pas:935-941: an effect-74 miscast prints its cast line
    /// (PrintCastSpellMsg) and CastSpell ends without the handler.
    /// </summary>
    private static CombatEncounterAction WithMiscast(
        CombatEncounterAction action,
        CombatSpellCastOutcome cast) =>
        !cast.Succeeded &&
        !cast.Completed &&
        cast.PresentationEvents is { Count: > 0 } presentation
            ? action with
            {
                MiscastEvents = presentation
                    .Select(step =>
                        (CombatEvent)new CombatSpellPresentationEvent(step))
                    .ToArray(),
            }
            : action;

    /// <summary>
    /// viewchar.pas:782-790 UseItem: a non-scroll item (usingItemFlag set
    /// at line 773) prints "uses an item" before CastSpell. A cast the
    /// port delays prints "Begins Casting" instead (see the PORT DEFECT in
    /// <see cref="CombatSpellCommand"/>).
    /// </summary>
    private static CombatEncounterAction WithItemUse(
        CombatEncounterAction action) =>
        action.Decision.Intent == CombatAiIntent.UseItem &&
        !action.CastDelayed &&
        action.Decision.Item is { } item &&
        !ScrollCastingRules.IsReadable(item)
            ? action with { ItemUse = new(action.Actor, item) }
            : action;

    /// <summary>
    /// Whether the port can cast <paramref name="spellId"/> in combat. Every
    /// spell cast goes through <see cref="CombatSpellCatalog.Get"/>, which
    /// throws for a spell without a profile, so the AI must not choose one.
    /// With no catalog the coordinator cannot cast at all.
    /// </summary>
    /// <remarks>
    /// A camp-only profile (combatOk 0, CombatAllowed false) counts as
    /// none. The AI's memorized spells never reach one: its priority bands
    /// stop above aiPriority 0 (combatai.pas:245-301). An item's spell
    /// does (<see cref="HasItemProfile"/>).
    /// </remarks>
    private bool HasCombatProfile(SpellId spellId) =>
        spells is not null &&
        spells.TryGet(spellId, out var profile) &&
        profile.CombatAllowed;

    /// <summary>
    /// Whether the port can cast the spell of an equipped item. Unlike a
    /// memorized spell, a camp-only one counts: viewchar.pas:760-824
    /// UseItem never reads combatOk. combatai.pas:199-243 SelectItemToUse
    /// reaches one only for item effect 67 or 75, whose priority check
    /// reads spell 44 or 52 (effect less 23; the SOURCE DEFECT noted in
    /// <see cref="CombatAiItemSelectionService"/>); every camp-only spell
    /// below 57 has aiPriority 0, which its priority bands never accept.
    /// </summary>
    private bool HasItemProfile(SpellId spellId) =>
        spells is not null && spells.TryGet(spellId, out _);

    private CombatEncounterAction ExecuteTurn(
        CombatAiTurn turn,
        CombatAiNavigation navigation,
        bool firstPass)
    {
        var session = turn.Session;
        var actor = turn.Creature;
        var options = turn.Options with { MagicEnabled = turn.MagicEnabled };
        var hostileHitPointPercent = turn.HostileHitPointPercent;
        if (spell is not null &&
            itemUseAvailable &&
            itemSelection.Select(
                actor,
                session.Combatants.Any(candidate =>
                    candidate.IsInPlay &&
                    candidate.Side != actor.Side),
                options.AntiMagic,
                (candidate, priority) => AcceptsItemSpell(session, actor, candidate, priority),
                HasItemProfile) is { } selectedItem)
        {
            return ExecuteItem(
                session,
                actor,
                selectedItem);
        }

        if (actor.QueuedSpell is { } queuedSpell)
        {
            return ResumeComputerSpell(session, actor, queuedSpell);
        }

        if (firstPass &&
            turn.Prepare &&
            equipment is not null &&
            weapons is not null)
        {
            var targetIsUndead =
                actor.TargetId is { } targetId &&
                session.Combatants
                    .FirstOrDefault(candidate =>
                        candidate.Character.Identity.Id ==
                        targetId)?.UndeadLevel > 0;
            var adjacentEnemy =
                session.Combatants.Any(candidate =>
                    candidate.IsInPlay &&
                    candidate.Side != actor.Side &&
                    CombatPositionGeometry.ChebyshevDistance(
                        actor.Position,
                        candidate.Position) == 1);
            var swap = equipment.Apply(
                actor,
                adjacentEnemy,
                targetIsUndead);
            if (swap.Changed)
            {
                session.ConfigurePrimaryWeapon(
                    actor.Character.Identity.Id,
                    weapons);
            }
        }
        var decision = ai.Decide(
            session,
            actor,
            hostileHitPointPercent,
            availableSpell: null,
            canTurnUndead:
                options.AllowTurnUndead && turnUndead is not null,
            magicEnabled: options.MagicEnabled,
            triggerConditionFourteen: !turn.ConditionFourteenTriggered,
            hasCombatProfile: HasCombatProfile);
        // combatai.pas:490: AiMoveAttack fires condition 14 once on entry,
        // not on each of its up-to-20 passes.
        turn.ConditionFourteenTriggered = true;
        if (!turn.WeaponLoopChecked &&
            decision.Intent is not (
                CombatAiIntent.CastSpell or
                CombatAiIntent.TurnUndead or
                CombatAiIntent.UseItem))
        {
            // combatai.pas:104-105: CheckKeystroke after equipping, before
            // the move/attack loop.
            turn.WeaponLoopChecked = true;
            if (turn.CheckKeystroke())
            {
                return new(
                    session.Round,
                    actor.Character.Identity.Id,
                    new(CombatAiIntent.Done));
            }
        }
        if (decision.Intent is CombatAiIntent.Move or CombatAiIntent.Flee &&
            turn.CheckKeystroke())
        {
            if (decision.Intent == CombatAiIntent.Move)
            {
                // combatai.pas:515: the approach step's pass cleared
                // inRange before AiMoveStep read the key (line 542).
                session.AiInRange = false;
            }
            // combatai.pas:384-385: AiMoveStep checks the keyboard first
            // and returns without a step when Space took control.
            return new(
                session.Round,
                actor.Character.Identity.Id,
                new(CombatAiIntent.Done));
        }
        // combatai.pas:492-493: AiMoveAttack lets a party creature bandage
        // before any pass, a fleeing creature's steps included.
        // PORT DEFECT: the source bandages before AiMoveStep's
        // CheckKeystroke (line 384); here the Move/Flee key check above
        // comes first.
        if (actor.Side == CombatSide.Player &&
            decision.Intent is CombatAiIntent.MeleeAttack
                or CombatAiIntent.RangedAttack
                or CombatAiIntent.Move
                or CombatAiIntent.Flee
                or CombatAiIntent.Guard &&
            BandageDyingService.Process(
                session.Combatants,
                applyBandage: true).Bandaged is not null)
        {
            return EndActions(
                session,
                actor,
                new(CombatAiIntent.Done));
        }
        // combatai.pas:515-569: an AiMoveAttack pass leaves inRange True
        // when it attacks (a sweep included; for a ranged weapon line 569
        // stores FindDamagingRangedWeapon, which found the weapon the
        // attack uses) and False when it steps toward a target or
        // finishes the round. A flee step (lines 499-503) runs before the
        // pass's clear and keeps the earlier value; actions outside
        // AiMoveAttack (items, spells, turn undead) do not touch it.
        switch (decision.Intent)
        {
            case CombatAiIntent.MeleeAttack:
            case CombatAiIntent.RangedAttack:
                session.AiInRange = true;
                break;
            case CombatAiIntent.Move:
            case CombatAiIntent.Guard:
                session.AiInRange = false;
                break;
        }
        return decision.Intent switch
        {
            CombatAiIntent.Flee => options.PartyFacing is { } partyFacing
                ? ExecuteFleeStep(
                    session,
                    actor,
                    decision,
                    partyFacing,
                    navigation) with
                {
                    StaleInRange = session.AiInRange,
                }
                : new(
                    session.Round,
                    actor.Character.Identity.Id,
                    decision,
                    Flee: flee.Execute(session, actor)),
            CombatAiIntent.Surrender => EndActions(
                session,
                actor,
                decision),
            CombatAiIntent.TurnUndead => ExecuteTurnUndead(
                session,
                actor,
                decision),
            CombatAiIntent.MeleeAttack => ExecuteMelee(
                session,
                actor,
                decision),
            CombatAiIntent.RangedAttack => ExecuteRanged(
                session,
                actor,
                decision),
            CombatAiIntent.CastSpell => ExecuteSpell(
                session,
                actor,
                decision,
                computerCaster: true),
            CombatAiIntent.Move => ExecuteMove(
                session,
                actor,
                decision,
                navigation),
            CombatAiIntent.Guard => ExecuteGuard(
                session,
                actor,
                decision),
            _ => EndActions(session, actor, decision),
        };
    }

    private CombatEncounterAction ExecuteMelee(
        CombatSession session,
        CombatantState actor,
        CombatAiDecision decision)
    {
        var target = session.GetCombatant(RequireTarget(decision));
        // combatai.pas:563: SweepAttack is tried before every in-range
        // attack, whatever is readied (cbtacts.pas:648 sweeps with no
        // weapon argument).
        var sweep = attack.ExecuteSweep(session, actor, target);
        if (sweep is not null)
        {
            return new(
                session.Round,
                actor.Character.Identity.Id,
                decision,
                Sweep: sweep);
        }

        var result = actor.PrimaryWeapon is null
            ? attack.Execute(session, actor, target, 1)
            : attack.ExecuteEquipped(session, actor, target);
        return new(
            session.Round,
            actor.Character.Identity.Id,
            decision,
            Attack: result);
    }

    private CombatEncounterAction ExecuteRanged(
        CombatSession session,
        CombatantState actor,
        CombatAiDecision decision)
    {
        var target = session.GetCombatant(RequireTarget(decision));
        var result = ranged.Execute(
            session,
            actor,
            target,
            ammunition(actor));
        // cbtacts.pas:946-948: RemoveItem and RecalcStats leave nothing
        // readied, so later attacks use the resolved weapon.
        if (result.ItemRemoved && weapons is not null)
        {
            session.ConfigurePrimaryWeapon(
                actor.Character.Identity.Id,
                weapons);
        }
        return new(
            session.Round,
            actor.Character.Identity.Id,
            decision,
            Ranged: result);
    }

    private CombatEncounterAction ExecuteSpell(
        CombatSession session,
        CombatantState actor,
        CombatAiDecision decision,
        SpellCastSource? source = null,
        IReadOnlyList<CombatantState>? pickedTargets = null,
        bool computerCaster = false)
    {
        if (spell is null || spellEffects is null)
        {
            throw new InvalidOperationException("Spell actions require a spell catalog.");
        }

        var spellId = decision.Spell ??
            throw new InvalidOperationException(
                "The spell decision requires an ID.");
        if (spell.IsDelayed(spellId))
        {
            // cbtacts.pas:1288-1300: a delayed spell is not aimed until it
            // resolves (ResumeComputerSpell), so no picks are made here.
            var delayed = spell.BeginDelayed(
                session,
                actor,
                spellId,
                source,
                computerCaster);
            return new(
                session.Round,
                actor.Character.Identity.Id,
                decision,
                CastDelayed: delayed.Delayed);
        }
        if (ReferenceEquals(pickedTargets, NoComputerPicks))
        {
            pickedTargets = null;
        }
        if (computerCaster && AimsAtCell(spellId))
        {
            var (cast, effected) = CastAtComputerCell(session, actor, spellId, source);
            return WithItemUse(WithMiscast(new(
                session.Round,
                actor.Character.Identity.Id,
                decision with { Target = cast.Target },
                Spell: effected), cast));
        }
        CombatantState target;
        if (computerCaster)
        {
            // magic.pas:946: CastSpell picks its own targets; the target
            // the AI locked (any range, terrain ignored) is not used.
            var firstPick = FirstComputerPick(session, actor, spellId, source);
            var picks = firstPick is null
                ? null
                : SelectComputerPicks(
                    session,
                    actor,
                    firstPick,
                    spellId,
                    source);
            if (firstPick is null || picks is { Cast: false })
            {
                var aborted = spell.AbortImmediate(
                    session,
                    actor,
                    spellId,
                    source);
                return WithMiscast(
                    new(session.Round, actor.Character.Identity.Id, decision),
                    aborted);
            }
            target = picks?.AimTarget ?? firstPick;
            pickedTargets = picks?.Targets;
            decision = decision with { Target = target.Character.Identity.Id };
        }
        else
        {
            target = session.GetCombatant(RequireTarget(decision));
        }
        var spellResult = spell.Begin(
            session,
            actor,
            target,
            spellId,
            source,
            pickedTargets,
            computerCaster);
        var effect = spellResult.Succeeded && spellResult.Completed
            ? spellEffects.Dispatch(session, spellResult)
            : null;
        return WithItemUse(WithMiscast(new(
            session.Round,
            actor.Character.Identity.Id,
            decision,
            Spell: effect,
            CastDelayed: spellResult.Delayed), spellResult));
    }

    /// <summary>
    /// cbtacts.pas:1114-1248 SelectCombatTargets for a computer caster of
    /// a spell that takes several picks (area type 5, or (area and 3) + 1
    /// above 1). <paramref name="firstPick"/> is the first
    /// SelectSpellTarget; each later pick is SelectSpellTarget's computer
    /// branch (lines 1074-1098): the caster for a non-offensive spell,
    /// else AcquireTarget(range, relaxed 0, forceNew 1), refused when the
    /// pick is helpless and the spell's effect is in helplessFx
    /// (gdconsts.pas:561-562: 51, 52, 53, 31). Returns null for a spell
    /// that takes one pick.
    /// </summary>
    private CombatSpellTargetSelection? SelectComputerPicks(
        CombatSession session,
        CombatantState actor,
        CombatantState firstPick,
        SpellId spellId,
        SpellCastSource? source)
    {
        var definition = KnownSpellDefinitions.Find(spellId);
        if (definition is null ||
            !CombatSpellTargetSelection.UsesPicks(definition) ||
            CombatSpellTargetSelection.SeparatePickCount(definition) == 1)
        {
            return null;
        }
        var usedItem = source?.Kind == SpellCastSourceKind.Item;
        var selection = CombatSpellTargetSelection.Begin(
            definition,
            actor,
            computer: true,
            attack.Random,
            definition.Id.ChampionsNumber == 79
                ? CasterLevelRules.Calculate(
                    actor.Character,
                    definition,
                    usedItem: usedItem,
            moon: session.RobeMoon)
                : 0);
        var pick = firstPick;
        while (!selection.Complete)
        {
            if (pick is null)
            {
                selection.Cancel();
                break;
            }
            selection.Offer(pick);
            if (selection.Complete)
            {
                break;
            }
            pick = ComputerSpellPick(session, actor, definition, usedItem);
        }
        return selection;
    }

    /// <summary>
    /// combatai.pas:95-98: a computer creature with spellCast set runs
    /// CastSpell(spellCast, 1, 1), then EndActions. CastSpell
    /// (magic.pas:907-990) rolls the effect-74 miscast (lines 935-941),
    /// then SelectCombatTargets(spell, ai) picks the targets now, after
    /// the delay (line 946): the caster for an area of 0 (cbtacts.pas:
    /// 1131-1135), else SelectSpellTarget's computer branch
    /// (lines 1074-1101) and, for a spell taking several picks, the
    /// further picks. With no pick (b nonzero) it prints 'Spell Aborted'
    /// and loses the spell (lines 983-988).
    /// </summary>
    private CombatEncounterAction ResumeComputerSpell(
        CombatSession session,
        CombatantState actor,
        SpellId queuedSpell)
    {
        var command = RequireSpellCommand();
        var source = actor.QueuedSpellSource ?? SpellCastSource.Memorized;
        var actorId = actor.Character.Identity.Id;
        if (command.ResumeQueued(session, actor) is { } miscast)
        {
            return WithMiscast(
                new(
                    session.Round,
                    actorId,
                    new(CombatAiIntent.CastSpell, actorId, queuedSpell)),
                miscast);
        }

        if (AimsAtCell(queuedSpell))
        {
            // DECIDED (user, 2026-12-24, CB-8e): see ComputerSpells.AimArea.
            if (new ChampionsComputerSpells(session, attack.Random, source.Kind == SpellCastSourceKind.Item)
                .AimArea(actor, queuedSpell) is not { } cell)
            {
                command.AbortQueued(session, actor);
                return new(
                    session.Round,
                    actorId,
                    new(CombatAiIntent.CastSpell, actorId, queuedSpell));
            }

            var placed = command.CompleteAtPosition(session, actor, cell, computerCaster: true);
            return new(
                session.Round,
                actorId,
                new(CombatAiIntent.CastSpell, placed.Target, queuedSpell),
                Spell: spellEffects!.Dispatch(session, placed));
        }

        var firstPick = FirstComputerPick(
            session,
            actor,
            queuedSpell,
            source);

        var picks = firstPick is null
            ? null
            : SelectComputerPicks(
                session,
                actor,
                firstPick,
                queuedSpell,
                source);
        if (firstPick is null || picks is { Cast: false })
        {
            command.AbortQueued(session, actor);
            return new(
                session.Round,
                actorId,
                new(CombatAiIntent.CastSpell, actorId, queuedSpell));
        }

        var completed = command.Complete(
            session,
            actor,
            picks?.AimTarget ?? firstPick,
            picks?.Targets);
        var effect = spellEffects!.Dispatch(session, completed);
        return new(
            session.Round,
            actorId,
            new(CombatAiIntent.CastSpell, completed.Target, queuedSpell),
            Spell: effect);
    }

    /// <summary>
    /// SelectCombatTargets' first pick for a computer caster: the caster
    /// for an area of 0 (cbtacts.pas:1131-1135), else SelectSpellTarget's
    /// computer branch (lines 1074-1101). Null when it finds no target.
    /// </summary>
    private CombatantState? FirstComputerPick(
        CombatSession session,
        CombatantState actor,
        SpellId spellId,
        SpellCastSource? source)
    {
        var definition = KnownSpellDefinitions.Find(spellId);
        if (definition is null || (definition.Area & 0x0F) == 0)
        {
            return actor;
        }
        if (definition.Id.ChampionsNumber == 3)
        {
            // cbtacts.pas:1077-1078: Cure Light Wounds takes
            // FindCureTarget's pick.
            return ChampionsComputerSpells.FindCureTarget(session, actor);
        }
        return ComputerSpellPick(session, actor, definition, source?.Kind == SpellCastSourceKind.Item);
    }

    /// <summary>
    /// SelectSpellTarget's computer branch for a spell other than Cure Light Wounds. A spell that picks creatures takes DKK's
    /// PickSpellTarget, allies for a friendly one (decisions CB-8d and CH-12).
    /// </summary>
    private static bool AimsAtCell(SpellId spell) =>
        KnownSpellDefinitions.Find(spell) is { } definition && ComputerSpells.AimsAtCell(definition.Area);

    // DECIDED (user, 2026-12-24, CB-8e): the computer casts an area spell at the cell ComputerSpells.AimArea picks (DKK cbtacts.pas:2063),
    // and loses it ('Spell Aborted') when there is none; CoK (cbtacts.pas:1074-1098) aimed at one random enemy, or the caster.
    private (CombatSpellCastOutcome Cast, CombatSpellEffectResult? Effect) CastAtComputerCell(
        CombatSession session,
        CombatantState actor,
        SpellId spellId,
        SpellCastSource? source)
    {
        var spells = new ChampionsComputerSpells(session, attack.Random, source?.Kind == SpellCastSourceKind.Item);
        if (spells.AimArea(actor, spellId) is not { } cell)
        {
            return (spell!.AbortImmediate(session, actor, spellId, source), null);
        }

        var cast = spell!.BeginAtPosition(session, actor, cell, spellId, source, computerCaster: true);
        return (cast, cast.Succeeded && cast.Completed ? spellEffects!.Dispatch(session, cast) : null);
    }

    private CombatantState? ComputerSpellPick(CombatSession session, CombatantState actor, SpellDefinition definition, bool castByItem) =>
        ComputerSpells.PickTarget(
            new ChampionsComputerSpells(session, attack.Random, castByItem), actor, (byte)definition.Id.Kind);

    // combatai.pas:DecideCastSpell's place (CB-8a, 8d): at least this priority, and worth casting now.
    private bool AcceptsItemSpell(CombatSession session, CombatantState actor, SpellId spell, int minimumPriority)
    {
        var spells = new ChampionsComputerSpells(session, attack.Random, castByItem: true);
        var row = spells.Spell((byte)spell.Kind);
        return row.AiPriority >= minimumPriority && ComputerSpells.WorthCasting(spells, actor, (byte)spell.Kind);
    }

    private CombatEncounterAction ExecuteItem(
        CombatSession session,
        CombatantState actor,
        CombatAiItemSelection selection)
    {
        var itemSource = SpellCastSource.FromItem(selection.Item);
        if (spell!.IsDelayed(selection.Spell))
        {
            // cbtacts.pas:1288-1300 (see the item PORT DEFECT in
            // CombatSpellCommand.Queue): no aim until the spell resolves.
            var delayed = spell.BeginDelayed(
                session,
                actor,
                selection.Spell,
                itemSource);
            return new(
                session.Round,
                actor.Character.Identity.Id,
                ItemDecision(actor, selection),
                CastDelayed: delayed.Delayed);
        }
        if (AimsAtCell(selection.Spell))
        {
            var (cast, effected) = CastAtComputerCell(session, actor, selection.Spell, itemSource);
            if (!HasCombatProfile(selection.Spell))
            {
                actor.EndActions();
            }
            return WithItemUse(WithMiscast(new(
                session.Round,
                actor.Character.Identity.Id,
                ItemDecision(actor, selection, session.GetCombatant(cast.Target)),
                Spell: effected), cast));
        }
        // viewchar.pas:795-806: UseItem's CastSpell picks as a computer
        // cast does (cbtacts.pas:1074-1101).
        var target = FirstComputerPick(
            session,
            actor,
            selection.Spell,
            itemSource);
        var picks = target is null
            ? null
            : SelectComputerPicks(
                session,
                actor,
                target,
                selection.Spell,
                itemSource);
        if (target is null || picks is { Cast: false })
        {
            var aborted = spell.AbortImmediate(
                session,
                actor,
                selection.Spell,
                itemSource);
            return WithItemUse(WithMiscast(
                new(
                    session.Round,
                    actor.Character.Identity.Id,
                    ItemDecision(actor, selection)),
                aborted));
        }
        var spellResult = spell!.Begin(
            session,
            actor,
            picks?.AimTarget ?? target,
            selection.Spell,
            itemSource,
            picks?.Targets);
        var effect = spellResult.Succeeded && spellResult.Completed
            ? spellEffects!.Dispatch(session, spellResult)
            : null;
        if (!HasCombatProfile(selection.Spell))
        {
            // combatai.pas:95-96: EndActions follows SelectItemToUse
            // whatever it cast. UseItem skips its own for a camp-only
            // spell (viewchar.pas:807-809), so it runs here.
            actor.EndActions();
        }
        return WithItemUse(WithMiscast(new(
            session.Round,
            actor.Character.Identity.Id,
            ItemDecision(actor, selection, target),
            Spell: effect,
            CastDelayed: spellResult.Delayed), spellResult));
    }

    private static CombatAiDecision ItemDecision(
        CombatantState actor,
        CombatAiItemSelection selection,
        CombatantState? target = null) =>
        new(
            CombatAiIntent.UseItem,
            (target ?? actor).Character.Identity.Id,
            selection.Spell,
            selection.Item);

    private CombatEncounterAction ExecuteMove(
        CombatSession session,
        CombatantState actor,
        CombatAiDecision decision,
        CombatAiNavigation navigation)
    {
        var target = session.GetCombatant(RequireTarget(decision));
        var direction =
            (byte)CombatPositionGeometry.DirectionToward(
                actor.Position,
                target.Position);
        CombatAiStepResult? step = null;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var candidate = aiSteps.Check(
                session,
                actor,
                attempt,
                direction);
            if (candidate.CanStep)
            {
                step = candidate;
                break;
            }
        }
        return TakeStep(session, actor, decision, step, navigation);
    }

    private CombatEncounterAction ExecuteFleeStep(
        CombatSession session,
        CombatantState actor,
        CombatAiDecision decision,
        byte partyFacing,
        CombatAiNavigation navigation)
    {
        if (actor.Movement / 2 == 0)
        {
            // combatai.pas:386 and 458-459: AiMoveStep finishes the round
            // when less than a whole step of movement is left. The
            // approach step's gate is CombatAiPolicy's Movement / 2 test.
            FinishAiTurn(actor);
            return new(
                session.Round,
                actor.Character.Identity.Id,
                decision,
                Movement: new(false, []));
        }
        actor.AiStance =
            (byte)attack.Random.Next(1, 2);
        // DECIDED (user, 2026-12-24, CB-13): DKK adds 1 (combatai.pas:311-382, DKK); CoK's AiMoveStep (combatai.pas:371-461) does not.
        var direction = unchecked((byte)(
            partyFacing -
            ((partyFacing + 2) % 4) / 2 + 1));
        if (actor.Side == CombatSide.Player)
        {
            direction = (byte)(direction + 4);
        }
        direction = (byte)(direction % 8);
        CombatAiStepResult? step = null;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var candidate = aiSteps.Check(
                session,
                actor,
                attempt,
                direction);
            if (candidate.LeavesMap)
            {
                return new(
                    session.Round,
                    actor.Character.Identity.Id,
                    decision,
                    Flee: flee.Execute(session, actor));
            }
            if (candidate.CanStep)
            {
                step = candidate;
                break;
            }
        }
        return TakeStep(session, actor, decision, step, navigation);
    }

    /// <summary>
    /// combatai.pas:421-457: the stuck handling settles the step
    /// (<see cref="CombatAiNavigation.Resolve"/>); a step back the way the
    /// creature came is counted as stuck but still taken unless that
    /// completes the action.
    /// </summary>
    private CombatEncounterAction TakeStep(
        CombatSession session,
        CombatantState actor,
        CombatAiDecision decision,
        CombatAiStepResult? step,
        CombatAiNavigation navigation)
    {
        if (!navigation.Resolve(session, actor, step) ||
            step?.Destination is not { } destination)
        {
            return new(
                session.Round,
                actor.Character.Identity.Id,
                decision,
                Movement: new(false, []));
        }

        var result = move.Execute(
            session,
            actor.Character.Identity.Id,
            destination);
        if (!result.Moved)
        {
            actor.TryGuard();
        }

        return new(
            session.Round,
            actor.Character.Identity.Id,
            decision,
            Movement: result);
    }

    private CombatEncounterAction ExecuteTurnUndead(
        CombatSession session,
        CombatantState actor,
        CombatAiDecision decision)
    {
        if (turnUndead is null)
        {
            throw new InvalidOperationException("Turning undead requires a table command.");
        }

        var result = turnUndead.Execute(session, actor);
        return new(
            session.Round,
            actor.Character.Identity.Id,
            decision,
            TurnUndead: result);
    }

    private static CombatEncounterAction ExecuteGuard(
        CombatSession session,
        CombatantState actor,
        CombatAiDecision decision)
    {
        actor.TryGuard();
        return new(session.Round, actor.Character.Identity.Id, decision);
    }

    private static CombatEncounterAction EndActions(
        CombatSession session,
        CombatantState actor,
        CombatAiDecision decision)
    {
        actor.EndActions();
        return new(session.Round, actor.Character.Identity.Id, decision);
    }

    private static void FinishAiTurn(CombatantState actor)
    {
        if (CombatActionPolicy.IsHelpless(actor) ||
            actor.PrimaryWeapon is { Ranged: true } ||
            !actor.TryGuard())
        {
            actor.EndActions();
        }
    }

    private static CharacterId RequireTarget(CombatAiDecision decision) =>
        decision.Target ??
        throw new InvalidOperationException("The combat decision requires a target.");

    private static CombatPosition SelectStep(
        CombatPosition from,
        CombatPosition to)
    {
        var x = from.X + Math.Sign(to.X - from.X);
        var y = from.Y + Math.Sign(to.Y - from.Y);
        return new(
            Math.Clamp(x, 0, CombatPosition.MaximumX),
            Math.Clamp(y, 0, CombatPosition.MaximumY));
    }

    private static int GetFastestEnemyMovement(
        CombatSession session,
        CombatantState actor) =>
        session.Combatants
            .Where(combatant =>
                combatant.IsInPlay &&
                combatant.Side != actor.Side)
            .Select(combatant =>
                combatant.CalculateMovementRate(
                    session.PartyMovementModifier) / 2)
            .DefaultIfEmpty()
            .Max();
}
