using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatEncounterCoordinator
{
    private readonly CombatAiPolicy ai;
    private readonly CombatAiStepService aiSteps;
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
        if ((baseItems is null) != (weapons is null))
        {
            throw new ArgumentException(
                "AI equipment requires both base-item and weapon catalogs.");
        }
        ai = new(attack.Random);
        aiSteps = new(attack.Random);
        this.spells = spells;
        move = new(attack);
        ranged = new(attack);
        flee = new(attack.Random);
        if (spells is not null)
        {
            spell = new(spells);
            spellEffects = new(spells, attack.Random);
        }

        this.turnUndead = turnUndead;
        this.ammunition = ammunition ?? (_ => null);
        equipment = baseItems is null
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
        var actions = new List<CombatEncounterAction>();
        var rounds = new List<CombatRoundResult>();
        session.Start();
        var hostileHitPointPercent = session.CalculateHostileHitPointPercent(
            options.HostileHitPointPercent);
        CombatRoundResult? finalRound = null;
        while (session.Round < options.MaximumRounds)
        {
            session.BeginRound(
                session.Round == 0 ? options.SurpriseMask : (byte)0);
            while (session.Current is { } current)
            {
                var navigation = new CombatAiNavigationState();
                for (var policyIteration = 1;
                     policyIteration <= 20 &&
                     current.Initiative > 0;
                     policyIteration++)
                {
                    actions.Add(ExecuteTurn(
                        session,
                        current,
                        options,
                        hostileHitPointPercent,
                        navigation,
                        prepare: policyIteration == 1));
                    if (current.QueuedSpell is not null)
                    {
                        break;
                    }
                }

                if (current.Initiative > 0)
                {
                    current.EndActions();
                }
                session.AdvanceTurn();
            }

            hostileHitPointPercent = session.CalculateHostileHitPointPercent(
                hostileHitPointPercent);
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

    private CombatEncounterAction ExecuteTurn(
        CombatSession session,
        CombatantState actor,
        CombatEncounterOptions options,
        int hostileHitPointPercent,
        CombatAiNavigationState navigation,
        bool prepare = true)
    {
        if (prepare && !session.PrepareTurn(actor).CanAct)
        {
            return EndActions(
                session,
                actor,
                new(CombatAiIntent.Done));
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

        var availableSpell = actor.Character.Spells.Memorized
            .FirstOrDefault(slot =>
                slot is { Pending: false } &&
                MagicSpellRules.ClassCanCastSpell(
                    actor.Character,
                    slot.Spell,
                    inCombat: true))?.Spell;
        if (prepare &&
            availableSpell is null &&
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
            options.HostileMoraleBase,
            GetFastestEnemyMovement(session, actor),
            availableSpell,
            options.AllowTurnUndead && turnUndead is not null);
        return decision.Intent switch
        {
            CombatAiIntent.Flee => new(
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
                decision),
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
        if (actor.PrimaryWeapon is { } weapon)
        {
            var sweep = attack.ExecuteSweep(
                session,
                actor,
                target,
                weapon.ToAttackProfile(1));
            if (sweep is not null)
            {
                return new(
                    session.Round,
                    actor.Character.Identity.Id,
                    decision,
                    Sweep: sweep);
            }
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
        return new(
            session.Round,
            actor.Character.Identity.Id,
            decision,
            Ranged: result);
    }

    private CombatEncounterAction ExecuteSpell(
        CombatSession session,
        CombatantState actor,
        CombatAiDecision decision)
    {
        if (spell is null || spellEffects is null)
        {
            throw new InvalidOperationException("Spell actions require a spell catalog.");
        }

        var target = session.GetCombatant(RequireTarget(decision));
        var spellResult = spell.Begin(
            session,
            actor,
            target,
            decision.Spell ??
                throw new InvalidOperationException("The spell decision requires an ID."));
        var effect = spellResult.Succeeded && spellResult.Completed
            ? spellEffects.Dispatch(session, spellResult)
            : null;
        return new(
            session.Round,
            actor.Character.Identity.Id,
            decision,
            Spell: effect);
    }

    private CombatEncounterAction ExecuteMove(
        CombatSession session,
        CombatantState actor,
        CombatAiDecision decision,
        CombatAiNavigationState navigation)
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
        if (step?.Destination is not { } destination)
        {
            RegisterStuck(actor, navigation);
            return new(
                session.Round,
                actor.Character.Identity.Id,
                decision,
                Movement: new(false, []));
        }
        if (navigation.LastMoveDirection != 8 &&
            navigation.LastMoveDirection ==
                (step.Direction + 4) % 8)
        {
            RegisterStuck(actor, navigation);
            return new(
                session.Round,
                actor.Character.Identity.Id,
                decision,
                Movement: new(false, []));
        }

        navigation.LastMoveDirection = step.Direction;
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

    private static void RegisterStuck(
        CombatantState actor,
        CombatAiNavigationState navigation)
    {
        navigation.StuckCount++;
        actor.ArtificialIntelligenceStance =
            (byte)(actor.ArtificialIntelligenceStance % 6 + 1);
        if (navigation.StuckCount > 1)
        {
            actor.Target = null;
        }
        if (navigation.StuckCount > 2)
        {
            actor.EndActions();
        }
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

    private sealed class CombatAiNavigationState
    {
        public byte LastMoveDirection { get; set; } = 8;

        public byte StuckCount { get; set; }
    }
}
