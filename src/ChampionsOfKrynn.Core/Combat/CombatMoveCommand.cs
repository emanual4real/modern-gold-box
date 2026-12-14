using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatMoveCommand
{
    private readonly CombatAttackCommand attack;

    public CombatMoveCommand(CombatAttackCommand attack)
    {
        this.attack = attack ?? throw new ArgumentNullException(nameof(attack));
    }

    public CombatMoveResult Execute(
        CombatSession session,
        CharacterId moverId,
        CombatPosition destination)
    {
        ArgumentNullException.ThrowIfNull(session);
        var mover = session.GetCombatant(moverId);
        var origin = mover.Position;
        var opportunities = session.OpportunityAttackers(moverId, destination);
        if (!session.TryMove(moverId, destination))
        {
            return new(false, []);
        }

        var attacks = new List<CombatMoveAttack>();
        ResolveAttacks(
            session,
            mover,
            opportunities,
            CombatMoveKind.Opportunity,
            attacks);
        if (mover.IsInPlay)
        {
            ResolveAttacks(
                session,
                mover,
                session.GuardAttackers(moverId),
                CombatMoveKind.Guard,
                attacks);
        }

        if (!mover.IsInPlay)
        {
            mover.Movement = 0;
        }

        CombatTerrainEffectResult? terrainEffects = null;
        if (mover.IsInPlay)
        {
            terrainEffects = new CombatTerrainEffectService(
                attack.Random)
                .Resolve(
                    session,
                    mover,
                    allowCloudEffect: true);
        }

        return new(true, attacks, terrainEffects)
        {
            From = origin,
            To = destination,
        };
    }

    private void ResolveAttacks(
        CombatSession session,
        CombatantState mover,
        IReadOnlyList<CombatantState> attackers,
        CombatMoveKind kind,
        ICollection<CombatMoveAttack> resolved)
    {
        foreach (var attacker in attackers)
        {
            if (!mover.IsInPlay)
            {
                break;
            }

            var result = kind == CombatMoveKind.Opportunity
                ? attack.ExecuteOpportunity(session, attacker, mover)
                : attack.ExecuteGuard(session, attacker, mover);
            if (kind == CombatMoveKind.Opportunity && mover.IsInPlay)
            {
                // cbtacts.pas:523-526: the mover's panel again once the
                // attack of opportunity leaves it in play.
                result = result with
                {
                    Events =
                    [
                        .. result.Events,
                        new CombatCreatureInfoEvent(
                            CombatCreatureInfoSnapshot.Capture(mover)),
                    ],
                };
            }
            resolved.Add(new(kind, attacker.Character.Identity.Id, result));
        }
    }
}
