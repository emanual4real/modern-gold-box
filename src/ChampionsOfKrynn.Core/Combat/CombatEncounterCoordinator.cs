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
    private readonly CombatAiSpellDecisionService itemSpellDecision;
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
        itemSpellDecision = new(attack.Random);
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
        if (current.Fleeing && !current.Turned)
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
        if (current.Turned)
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
            "Surrenders");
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
    /// combat.pas:238-242 ManualControl: a manually played creature with
    /// spellCast set resolves it at once, CastSpell(spellId, 0, 1, done),
    /// then EndActions. The presentation calls this for Fire Shield, whose
    /// handler asks the player Hot or Cold (magic.pas:2182) and so needs
    /// the answer before it runs.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT: every other queued spell of a manual creature still
    /// resolves through <see cref="RunCurrentTurn"/>, which runs the
    /// computer turn's opening (keystroke check, stance, CheckMorale,
    /// combatai.pas:72-92) and SelectItemToUse before the spell
    /// (combatai.pas:93-98); ManualControl runs none of them.
    /// </remarks>
    public CombatEncounterAction CompleteQueuedPlayerSpell(
        CombatSession session,
        CombatantState caster,
        FireShieldChoice fireShieldChoice)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        if (spell is null || spellEffects is null)
        {
            throw new InvalidOperationException(
                "Spell actions require a spell catalog.");
        }
        var queuedSpell = caster.QueuedSpell ??
            throw new InvalidOperationException(
                "The combatant has no pending spell to complete.");
        var completed = spell.Complete(session, caster, fireShieldChoice);
        var effect = spellEffects.Dispatch(session, completed);
        return new(
            session.Round,
            caster.Character.Identity.Id,
            new(CombatAiIntent.CastSpell, completed.Target, queuedSpell),
            Spell: effect);
    }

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
        var cast = spell.BeginAtPosition(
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
    private bool HasCombatProfile(SpellId spellId) =>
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
                (candidate, priority) =>
                    itemSpellDecision.Decide(
                        session,
                        actor,
                        candidate,
                        priority,
                        castByItem: true),
                HasCombatProfile) is { } selectedItem)
        {
            return ExecuteItem(
                session,
                actor,
                selectedItem);
        }

        if (actor.QueuedSpell is { } queuedSpell)
        {
            var completed = spell?.Complete(session, actor) ??
                throw new InvalidOperationException(
                    "A pending spell cannot complete without a spell command.");
            var effect = spellEffects!.Dispatch(session, completed);
            return new(
                session.Round,
                actor.Character.Identity.Id,
                new(CombatAiIntent.CastSpell, completed.Target, queuedSpell),
                Spell: effect);
        }

        if (firstPass &&
            turn.Prepare &&
            equipment is not null &&
            weapons is not null)
        {
            var targetIsUndead =
                actor.Target is { } targetId &&
                session.Combatants
                    .FirstOrDefault(candidate =>
                        candidate.Character.Identity.Id ==
                        targetId)?.UndeadLevel > 0;
            var adjacentEnemy =
                session.Combatants.Any(candidate =>
                    candidate.IsInPlay &&
                    candidate.Side != actor.Side &&
                    CombatGeometry.ChebyshevDistance(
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

        var target = session.GetCombatant(RequireTarget(decision));
        var spellId = decision.Spell ??
            throw new InvalidOperationException(
                "The spell decision requires an ID.");
        if (ReferenceEquals(pickedTargets, NoComputerPicks))
        {
            pickedTargets = null;
        }
        else if (pickedTargets is null &&
                 SelectComputerPicks(
                     session,
                     actor,
                     target,
                     spellId,
                     source) is { } computerPicks)
        {
            pickedTargets = computerPicks.Targets;
            target = computerPicks.AimTarget;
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
    /// above 1). The AI's chosen target stands for the first
    /// SelectSpellTarget; each later pick is SelectSpellTarget's computer
    /// branch (lines 1074-1098): the caster for a non-offensive spell,
    /// else AcquireTarget(range, relaxed 0, forceNew 1), refused when the
    /// pick is helpless and the spell's effect is in helplessFx
    /// (gdconsts.pas:561-562: 51, 52, 53, 31). Returns null for a spell
    /// that takes one pick.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT: the source makes every pick, the first included, when
    /// the spell resolves (magic.pas:946, after any casting delay); the
    /// port picks when the cast begins and keeps the AI's chosen target as
    /// the first pick.
    /// </remarks>
    private CombatSpellTargetSelection? SelectComputerPicks(
        CombatSession session,
        CombatantState actor,
        CombatantState firstPick,
        SpellId spellId,
        SpellCastSource? source)
    {
        var definition = KnownSpellDefinitions.All.FirstOrDefault(
            candidate => candidate.Id == spellId);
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
            definition.Id.Value == 79
                ? CasterLevelRules.Calculate(
                    actor.Character,
                    definition,
                    usedItem: usedItem)
                : 0);
        var range = MagicSpellRules.CalculateSpellRange(
            actor.Character,
            definition,
            castByItem: usedItem);
        var acquisition = new CombatTargetAcquisitionService(attack.Random);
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
            pick = ComputerSpellPick(
                session,
                actor,
                definition,
                range,
                acquisition);
        }
        return selection;
    }

    /// <summary>cbtacts.pas:1074-1098, SelectSpellTarget's computer branch
    /// for a spell other than Cure Light Wounds.</summary>
    private static CombatantState? ComputerSpellPick(
        CombatSession session,
        CombatantState actor,
        SpellDefinition definition,
        int range,
        CombatTargetAcquisitionService acquisition)
    {
        if (definition.Offensive == 0)
        {
            return actor;
        }
        if (!acquisition.Acquire(
                session,
                actor,
                range,
                relaxed: false,
                forceNew: true) ||
            actor.Target is not { } targetId)
        {
            return null;
        }
        var candidate = session.GetCombatant(targetId);
        // Port guard: CombatSpellCommand.Begin checks each pick's line of
        // sight, which AcquireTarget's range scan does not; a pick it would
        // refuse ends the picks as a failed SelectSpellTarget does.
        if (!session.WalkLine(
                actor.Character.Identity.Id,
                candidate.Position,
                range).Reached)
        {
            return null;
        }
        return CombatActionPolicy.IsHelpless(candidate) &&
            definition.Effect is 51 or 52 or 53 or 31
                ? null
                : candidate;
    }

    private CombatEncounterAction ExecuteItem(
        CombatSession session,
        CombatantState actor,
        CombatAiItemSelection selection)
    {
        var target = itemSpellDecision.SelectTarget(
                session,
                actor,
                selection.Spell) ??
            throw new InvalidOperationException(
                "The selected item spell has no available target.");
        var itemSource = SpellCastSource.FromItem(selection.Item);
        var picks = SelectComputerPicks(
            session,
            actor,
            target,
            selection.Spell,
            itemSource);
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
        return WithItemUse(WithMiscast(new(
            session.Round,
            actor.Character.Identity.Id,
            new(
                CombatAiIntent.UseItem,
                target.Character.Identity.Id,
                selection.Spell,
                selection.Item),
            Spell: effect,
            CastDelayed: spellResult.Delayed), spellResult));
    }

    private CombatEncounterAction ExecuteMove(
        CombatSession session,
        CombatantState actor,
        CombatAiDecision decision,
        CombatAiNavigation navigation)
    {
        var target = session.GetCombatant(RequireTarget(decision));
        var direction =
            (byte)CombatGeometry.DirectionToward(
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
        actor.ArtificialIntelligenceStance =
            (byte)attack.Random.Next(1, 2);
        var direction = unchecked((byte)(
            partyFacing -
            ((partyFacing + 2) % 4) / 2));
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
