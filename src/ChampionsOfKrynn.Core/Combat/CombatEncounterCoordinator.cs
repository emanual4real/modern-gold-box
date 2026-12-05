using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatEncounterCoordinator
{
    private readonly CombatAiPolicy ai;
    private readonly CombatMoveCommand move;
    private readonly CombatAttackCommand attack;
    private readonly CombatRangedAttackCommand ranged;
    private readonly CombatSpellCommand? spell;
    private readonly CombatSpellEffectDispatcher? spellEffects;
    private readonly CombatTurnUndeadCommand? turnUndead;
    private readonly CombatFleeCommand flee;
    private readonly Func<CombatantState, Item?> ammunition;
    private readonly CombatSpellCatalog? spells;

    public CombatEncounterCoordinator(
        CombatAttackCommand attack,
        CombatSpellCatalog? spells = null,
        CombatTurnUndeadCommand? turnUndead = null,
        Func<CombatantState, Item?>? ammunition = null)
    {
        this.attack = attack ?? throw new ArgumentNullException(nameof(attack));
        ai = new(attack.Random);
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
                actions.Add(ExecuteTurn(
                    session,
                    current,
                    options,
                    hostileHitPointPercent));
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
        int hostileHitPointPercent)
    {
        var preparation = session.PrepareTurn(actor);
        if (!preparation.CanAct)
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
                decision),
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
        CombatAiDecision decision)
    {
        var target = session.GetCombatant(RequireTarget(decision));
        var destination = SelectStep(actor.Position, target.Position);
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
