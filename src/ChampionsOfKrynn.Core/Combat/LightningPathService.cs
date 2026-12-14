using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class LightningPathService
{
    private readonly LightningAttackService attacks;

    public LightningPathService(IRandom random)
    {
        attacks = new(random);
    }

    public LightningPathResult Execute(
        CombatSession session,
        CharacterId casterId,
        CombatPosition target,
        byte boltLength,
        byte damage,
        int saveType,
        byte elementMask,
        bool bounce,
        bool view3d)
    {
        ArgumentNullException.ThrowIfNull(session);
        var caster = session.GetCombatant(casterId);
        if (caster.Position == target)
        {
            return new([], false, 0);
        }

        var hits = new List<LightningAttackResult>();
        var budget = boltLength * 2;
        var spent = 0;
        var bounced = false;
        var direction = 1;
        var previousCreature =
            // magic.pas:1855 GetArenaContents at the aimed cell.
            session.GetArenaOccupant(target)?
                .Character.Identity.Id;
        var pathStart = target;

        while (budget > 0)
        {
            var delta = new GridPoint(
                (target.X - caster.Position.X) * direction,
                (target.Y - caster.Position.Y) * direction);
            var endpoint = new GridPoint(
                target.X + delta.X * budget,
                target.Y + delta.Y * budget);
            var line = GridLineWalker.Walk(
                new(pathStart.X, pathStart.Y),
                endpoint,
                budget,
                1,
                point =>
                {
                    var position = new CombatPosition(
                        point.X,
                        point.Y);
                    var cost =
                        session.GetMovementCost(position);
                    return cost switch
                    {
                        null => null,
                        255 => 2,
                        _ => 1,
                    };
                });
            var blocked = false;
            var last = new GridPoint(
                pathStart.X,
                pathStart.Y);
            foreach (var point in line.Points.Skip(1))
            {
                var step =
                    Math.Abs(point.X - last.X) +
                    Math.Abs(point.Y - last.Y) == 2
                        ? 3
                        : 2;
                if (step > budget)
                {
                    budget = 0;
                    break;
                }
                budget -= step;
                spent += step;
                var position = new CombatPosition(
                    point.X,
                    point.Y);
                var result = attacks.AttackAt(
                    session,
                    position,
                    damage,
                    saveType,
                    elementMask,
                    previousCreature,
                    blocked,
                    view3d);
                blocked = result.Blocked;
                previousCreature =
                    result.Target?.Character.Identity.Id;
                if (result.Target is not null ||
                    blocked)
                {
                    hits.Add(result);
                }
                last = point;
                if (blocked)
                {
                    pathStart = position;
                    if (bounce && !bounced)
                    {
                        direction = -direction;
                        bounced = true;
                        if (Distance(pathStart, caster.Position) <= 8)
                        {
                            budget = Math.Max(
                                0,
                                budget + 8);
                        }
                    }
                    previousCreature = null;
                    break;
                }
            }

            if (!blocked ||
                !bounce ||
                direction == 1)
            {
                if (!blocked)
                {
                    budget = 0;
                }
                else if (!bounce)
                {
                    budget = 0;
                }
            }
        }

        return new(hits, bounced, spent);
    }

    private static int Distance(
        CombatPosition from,
        CombatPosition to)
    {
        var dx = Math.Abs(from.X - to.X);
        var dy = Math.Abs(from.Y - to.Y);
        var diagonal = Math.Min(dx, dy);
        return diagonal * 3 +
            (Math.Max(dx, dy) - diagonal) * 2;
    }
}
