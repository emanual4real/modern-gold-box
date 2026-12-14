using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatConditionFifteenTargetService
{
    private readonly SavingThrowService savingThrows;

    public CombatConditionFifteenTargetService(IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        savingThrows = new(random);
    }

    public IReadOnlyList<CharacterId> ApplyEvilStench(
        CombatSession session,
        CombatantState emitter)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(emitter);
        var affected = new List<CharacterId>();
        var adjacent = session
            .GetAdjacentEnemyTargets(
                emitter.Character.Identity.Id)
            .Select(entry => entry.Target)
            .ToList();
        if (adjacent.Count == 0)
        {
            adjacent = session.Combatants
                .Where(candidate =>
                    candidate.IsInPlay &&
                    candidate.Side != emitter.Side &&
                    CombatGeometry.ChebyshevDistance(
                        emitter.Position,
                        candidate.Position) <= 1)
                .ToList();
        }

        foreach (var target in adjacent)
        {
            if (target.Character.HasEffect(
                    KnownEffectIds.AttackPenaltyTwo) ||
                savingThrows.Roll(
                    target.Character,
                    4,
                    0,
                    emitter.Character).Saved)
            {
                continue;
            }

            if (!emitter.Character.HasEffect(
                    KnownEffectIds.AttackPenaltyTwo))
            {
                emitter.Character.AddEffect(new(
                    KnownEffectIds.AttackPenaltyTwo,
                    0,
                    255,
                    0));
            }
            affected.Add(target.Character.Identity.Id);
        }

        return affected;
    }

    public IReadOnlyList<CharacterId> GateInDeadAllies(
        CombatSession session,
        CombatantState creature)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(creature);
        if (creature.Character.CurrentHitPoints >=
            creature.Character.MaximumHitPoints / 2)
        {
            return [];
        }

        var gated = new List<CharacterId>();
        foreach (var candidate in session.Combatants
            .Where(candidate =>
                candidate.Side != creature.Side &&
                !candidate.IsInPlay &&
                candidate.Character.Status ==
                    CreatureStatus.Removed))
        {
            var position = FindGatePlacement(
                session,
                creature.Position);
            if (position is null)
            {
                continue;
            }

            candidate.Character.Status =
                CreatureStatus.Okay;
            candidate.Character.InPlay = true;
            session.RestoreArenaIcon(candidate);
            candidate.Character.CurrentHitPoints =
                candidate.Character.MaximumHitPoints;
            candidate.MoveTo(position.Value);
            gated.Add(candidate.Character.Identity.Id);
            creature.Character.RemoveEffect(
                KnownEffectIds.GateInDeadAllies);
            break;
        }

        return gated;
    }

    private static CombatPosition? FindGatePlacement(
        CombatSession session,
        CombatPosition origin)
    {
        var offsets = new[]
        {
            (1, 0), (1, 1), (0, 1), (-1, 1),
            (-1, 0), (-1, -1), (0, -1), (1, -1),
        };
        foreach (var (dx, dy) in offsets)
        {
            var x = origin.X + dx;
            var y = origin.Y + dy;
            if (x is < 0 or > 49 ||
                y is < 0 or > 24)
            {
                continue;
            }
            var position = new CombatPosition(x, y);
            // effhndlr.pas:1696 GetArenaContents: an occupied cell is
            // skipped. Not yet ported: the source also requires terrain
            // 23 (line 1697), which the arena map interface does not
            // expose.
            if (session.IsOccupied(position))
            {
                continue;
            }
            return position;
        }
        return null;
    }
}
