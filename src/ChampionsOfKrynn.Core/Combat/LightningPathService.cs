using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// magic.pas:1835-1911 LightningPath.
/// </summary>
public sealed class LightningPathService
{
    private readonly LightningAttackService attacks;

    public LightningPathService(IRandom random)
    {
        attacks = new(random);
    }

    /// <summary>
    /// Carries the bolt on from <paramref name="target"/> (targetX,
    /// targetY), away from the caster. The budget is
    /// <paramref name="boltLength"/> * 2 in doubled distance (line 1862).
    /// Each pass walks the line from the target cell toward target +
    /// (target - caster) * sign * budget (lines 1865-1870), stopping at a
    /// creature other than the last one struck, off the arena, at terrain
    /// costing more than 1, or once the pass's distance reaches the budget
    /// (lines 1875-1881). The cell stopped at is attacked, sparing the
    /// last creature (line 1885). When that blocks the bolt (a wall on a 3D
    /// map), the wall cell becomes the new target, the direction reverses
    /// and, for the first bounce only and with <paramref name="bounce"/>,
    /// the pass costs 8 more when the caster is no more than 8 (doubled)
    /// away (lines 1887-1900).
    /// </summary>
    /// <remarks>
    /// Line 1854 BuildIconFacings(19) and line 1884
    /// CombatAnimateMovingIcon are presentation only and are not
    /// modelled. Lines 1888-1889 change GDVars.targetX/targetY at a bounce;
    /// nothing reads them after the handler, so only the local copy moves.
    /// A reflection during the path (effhndlr.pas:1585-1586) also moves
    /// them, to the caster, but a pass reads them only at its start, after
    /// a block that has overwritten them, so it is not modelled here.
    /// </remarks>
    public LightningPathResult Execute(
        CombatSession session,
        CombatantState caster,
        SpellDefinition spell,
        int casterLevel,
        CombatPosition target,
        byte boltLength,
        byte damage,
        int saveType,
        byte elementMask,
        bool bounce)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(spell);
        var hits = new List<LightningAttackResult>();
        var bounces = 0;
        var blocked = false;
        // Line 1855: prevCr is the creature on the aimed cell.
        var previousCreature = session
            .GetArenaOccupant(target)?
            .Character.Identity.Id;
        byte spent = 0;
        var sign = 1;
        var x0 = caster.Position.X;
        var y0 = caster.Position.Y;
        var targetX = target.X;
        var targetY = target.Y;
        var doBounce = bounce;
        if (x0 == targetX && y0 == targetY)
        {
            return new(hits, 0);
        }

        var budget = unchecked((byte)(boltLength * 2));
        // Line 1863: multiTarget := 1.
        CombatantState? creature = null;
        int? cost = null;
        while (budget > 0)
        {
            var path = new GridPathStepper(
                new(targetX, targetY),
                new(
                    targetX + (targetX - x0) * sign * budget,
                    targetY + (targetY - y0) * sign * budget));
            do
            {
                if (path.Start != path.End)
                {
                    bool valid;
                    do
                    {
                        valid = path.Next();
                        creature = session.GetArenaContents(
                                path.Current.X,
                                path.Current.Y)
                            .Occupant;
                        cost = session.GetArenaMovementCost(
                            path.Current.X,
                            path.Current.Y);
                        // Line 1878. Off the arena the source reads
                        // terrainInfo[0]; the attack below clears the
                        // flag there whatever it read.
                        if (cost == 1)
                        {
                            blocked = false;
                        }
                    }
                    while (valid &&
                        (creature is null ||
                         creature.Character.Identity.Id ==
                            previousCreature) &&
                        cost is not null &&
                        cost <= 1 &&
                        path.Distance < budget);
                }
                // Line 1883: off the arena (terrain index 0) the bolt ends.
                if (cost is null)
                {
                    budget = 0;
                }
                var hit = attacks.AttackAt(
                    session,
                    caster,
                    spell,
                    casterLevel,
                    path.Current.X,
                    path.Current.Y,
                    damage,
                    saveType,
                    elementMask,
                    previousCreature,
                    blocked,
                    multiTarget: true);
                blocked = hit.Blocked;
                if (hit.Target is not null)
                {
                    hits.Add(hit);
                }
                // Line 1886: prevCr := crIdx, read before the attack.
                previousCreature = creature?.Character.Identity.Id;
                if (blocked)
                {
                    targetX = path.Current.X;
                    targetY = path.Current.Y;
                    var back = new GridPathStepper(
                        new(targetX, targetY),
                        new(x0, y0));
                    while (back.Next())
                    {
                    }
                    if (doBounce && back.Distance <= 8)
                    {
                        path.Distance = unchecked((byte)(path.Distance + 8));
                    }
                    sign = -sign;
                    doBounce = false;
                    previousCreature = null;
                    bounces++;
                }
                // SOURCE DEFECT: magic.pas:1902-1907 never resets spent
                // when a bounce starts a new pass (line 1865 makes a fresh
                // req with distance 0), so the Byte subtraction at line
                // 1902 wraps on the new pass's first stop and the bolt
                // ends there unless that pass has already walked as far as
                // the last one. After a bounce the bolt therefore strikes
                // at most the first creature it meets on the way back.
                spent = unchecked((byte)(path.Distance - spent));
                budget = spent < budget
                    ? (byte)(budget - spent)
                    : (byte)0;
                spent = path.Distance;
            }
            while (!blocked && budget != 0);
        }

        // Line 1910: multiTarget := 0.
        return new(hits, bounces);
    }
}
