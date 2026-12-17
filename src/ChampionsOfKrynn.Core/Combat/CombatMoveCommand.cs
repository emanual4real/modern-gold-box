using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// One step of a move, as combat.pas:483-491 MoveMenu and
/// combatai.pas:446-455 AiMoveStep take it once the step is allowed:
/// cbtacts.pas:437-528 AttacksOfOpportunity from the starting cell, then,
/// while the mover is still in play with movement left,
/// cbtacts.pas:391-435 CombatMoveCreature (the step, its sound and
/// GuardersAttack), then fxengine.pas ConsiderTerrainEffects.
/// </summary>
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
        if (!session.CanMove(moverId, destination))
        {
            return new(false, []);
        }

        var attacks = new List<CombatMoveAttack>();
        var events = new List<CombatEvent>();
        // combat.pas:484 / combatai.pas:448: the attacks of opportunity
        // come first, with the mover still on its starting cell.
        ResolveAttacks(
            session,
            mover,
            session.OpportunityAttackers(moverId, destination),
            CombatMoveKind.Opportunity,
            attacks,
            events);

        var stepped = false;
        // combat.pas:485-488 / combatai.pas:449-453: a mover taken out of
        // play ends its actions; otherwise it steps while it has movement.
        if (mover.IsInPlay && mover.Movement > 0)
        {
            session.MoveCreature(mover, destination);
            stepped = true;
            events.Add(new CombatMoveStepEvent(moverId, origin, destination));
            // cbtacts.pas:431: soundIds[6].
            events.Add(new CombatSoundEvent(CombatSoundCue.Step));
            // Line 432 GuardersAttack.
            ResolveAttacks(
                session,
                mover,
                session.GuardAttackers(moverId),
                CombatMoveKind.Guard,
                attacks,
                events);
            // Lines 433-434.
            if (!mover.IsInPlay || CombatActionPolicy.IsHelpless(mover))
            {
                mover.Movement = 0;
            }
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
                    allowCloudEffect: true,
                    currentCharacter: mover.Character);
        }

        return new(true, attacks, terrainEffects)
        {
            From = stepped ? origin : null,
            To = stepped ? destination : null,
            Events = events,
        };
    }

    private void ResolveAttacks(
        CombatSession session,
        CombatantState mover,
        IReadOnlyList<CombatantState> attackers,
        CombatMoveKind kind,
        ICollection<CombatMoveAttack> resolved,
        List<CombatEvent> events)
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
            events.AddRange(result.Events);
        }
    }
}
