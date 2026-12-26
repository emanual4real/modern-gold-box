using ModernGoldBox.Core.Characters;
using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatConditionFifteenTargetService
{

    private readonly IRandom random;

    public CombatConditionFifteenTargetService(IRandom random)
    {
        this.random = random;
        ArgumentNullException.ThrowIfNull(random);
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
                    CombatPositionGeometry.ChebyshevDistance(
                        emitter.Position,
                        candidate.Position) <= 1)
                .ToList();
        }

        foreach (var target in adjacent)
        {
            if (target.Character.HasEffect(
                    KnownEffectIds.AttackPenaltyTwo) ||
                session.EffectsFor(random).RollSave(target, 4, 0, emitter).Saved)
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

    /// <summary>
    /// effhndlr.pas:1646-1724 EffGateInDeadAllies. Below half its maximum
    /// hit points (line 1661), the creature gates in the run of removed
    /// creatures that starts at the first removed one in combat-list order
    /// (lines 1668-1669, 1704-1706). Each goes to an empty terrain-23 cell
    /// (line 1697) found around, in turn, each creature of the run of the
    /// other side that starts at the first one in list order (lines
    /// 1666-1667, 1677-1682), and finally around the creature itself
    /// (lines 1674, 1680); the 8 directions are tried clockwise from north
    /// (gdconsts.pas:482-486). Effect 76 is removed whatever was gated in
    /// (line 1721).
    /// </summary>
    /// <returns>The creatures ReviveDeadCreature restored, in order.</returns>
    /// <remarks>
    /// Unimplemented: ReviveDeadCreature's view recentering
    /// (fxengine.pas:1093-1098). The teams are counted when asked.
    /// </remarks>
    public IReadOnlyList<CharacterId> GateInDeadAllies(
        CombatSession session,
        CombatantState creature) =>
        GateInDeadAllies(
            session,
            creature,
            revived => session.RecordEvent(new CombatEffectMessageEvent(
                revived.Character.Identity.Id,
                GatesInText)),
            () => creature.Character.RemoveEffect(
                KnownEffectIds.GateInDeadAllies));

    /// <summary>The line of ReviveDeadCreature (effhndlr.pas:1702).</summary>
    internal const string GatesInText = "gates in";

    internal static IReadOnlyList<CharacterId> GateInDeadAllies(
        CombatSession session,
        CombatantState creature,
        Action<CombatantState> announce,
        Action removeEffect)
    {
        ArgumentNullException.ThrowIfNull(session);
        return GateInDeadAllies(
            creature,
            session.Combatants,
            (x, y) =>
            {
                var contents = session.GetArenaContents(x, y);
                return (contents.Occupant is not null, contents.TerrainId);
            },
            (walk, position) => session.TryRestoreToArena(walk, position, moving: true),
            announce,
            removeEffect);
    }

    /// <summary>The same over any fight: <paramref name="contents"/> reads a cell and <paramref name="place"/> puts a creature on one.</summary>
    internal static IReadOnlyList<CharacterId> GateInDeadAllies(
        CombatantState creature,
        IReadOnlyList<CombatantState> list,
        Func<int, int, (bool Occupied, byte? TerrainId)> contents,
        Func<CombatantState, CombatPosition, bool> place,
        Action<CombatantState> announce,
        Action removeEffect)
    {
        ArgumentNullException.ThrowIfNull(creature);
        if (creature.Character.CurrentHitPoints >=
            creature.Character.MaximumHitPoints / 2)
        {
            return [];
        }

        // Lines 1666-1669: target is the first creature of the other side
        // and walk the first removed creature; -1 stands for nil.
        var targetIndex = IndexOf(list, 0, candidate =>
            candidate.Side != creature.Side);
        var walkIndex = IndexOf(list, 0, candidate =>
            candidate.Character.Status == CreatureStatus.Removed);
        var target = targetIndex < 0 ? null : list[targetIndex];
        var done = false;
        var direction = 0;
        var gated = new List<CharacterId>();
        do
        {
            if (direction > 7)
            {
                // Lines 1672-1684: the next target, or the creature itself
                // once the run of the other side ends.
                if (target is null)
                {
                    target = creature;
                    done = true;
                }
                else
                {
                    targetIndex++;
                    if (targetIndex >= list.Count)
                    {
                        // SOURCE DEFECT: line 1678 reads target^.hostile
                        // through nil when the last creature of the list
                        // was a target. What follows depends on the bytes
                        // at 0000:0000: done with the creature as the
                        // target, or one search round around the cell
                        // CombatCellX/Y(nil) reads before that. The port
                        // takes the first.
                        target = creature;
                        done = true;
                    }
                    else
                    {
                        target = list[targetIndex];
                        if (target.Side == creature.Side)
                        {
                            done = true;
                            target = creature;
                        }
                    }
                }
                direction = 0;
            }

            if (walkIndex < 0 || walkIndex >= list.Count)
            {
                done = true;
                continue;
            }

            if (target is null)
            {
                // SOURCE DEFECT: with no creature of the other side, lines
                // 1689-1690 search around CombatCellX/Y(nil), a cell read
                // from whatever slot the nil record gives. The port skips
                // that round; the next one searches around the creature.
                direction = 8;
                continue;
            }

            var revived = false;
            do
            {
                var x = target.Position.X +
                    DirectionDeltaX[direction];
                var y = target.Position.Y +
                    DirectionDeltaY[direction];
                if (x is < 0 or > 49 || y is < 0 or > 24)
                {
                    // SOURCE DEFECT: Inc(dir) (line 1710) is inside the
                    // on-arena test (line 1695), so a direction off the
                    // arena is tried again forever and the game hangs. The
                    // port goes on to the next direction.
                    direction++;
                    continue;
                }

                var cell = contents(x, y);
                if (cell.TerrainId is not { } terrainId)
                {
                    throw new InvalidOperationException(
                        "Gate-in needs the arena's raw terrain IDs " +
                        "(effhndlr.pas:1697), and the arena map does " +
                        "not model them.");
                }
                if (!cell.Occupied &&
                    terrainId == GateTerrainId)
                {
                    if (walkIndex >= list.Count)
                    {
                        // SOURCE DEFECT: after a failed revive of the last
                        // creature in the list, walk is nil but the search
                        // goes on (line 1711), and the next empty terrain-23
                        // cell writes arenaLoc[CombatSlot(nil)] (lines
                        // 1698-1701). The port stops here.
                        break;
                    }

                    // SOURCE DEFECT: walk is not checked for REMOVED again.
                    // After a failed revive the next creature in the list
                    // is tried at the next cell even when it is not
                    // removed, so a living or dead creature can be moved
                    // there and set to Okay at full hit points.
                    var walk = list[walkIndex];
                    var position = new CombatPosition(x, y);
                    if (ReviveDeadCreature(place, walk, position))
                    {
                        revived = true;
                        gated.Add(walk.Character.Identity.Id);
                        announce(walk);
                    }
                    walkIndex++;
                    if (walkIndex >= list.Count ||
                        list[walkIndex].Character.Status !=
                            CreatureStatus.Removed)
                    {
                        done = true;
                    }
                }
                direction++;
            }
            while (!revived && direction <= 7);
        }
        while (!done && !ReferenceEquals(target, creature));

        removeEffect();
        return gated;
    }

    /// <summary>
    /// fxengine.pas:1084-1104 ReviveDeadCreature with the creature's full
    /// hit points, after lines 1698-1701 place it at
    /// <paramref name="position"/>. IsValidCreatureLoc (moving True) moves
    /// the creature there even when the cell does not fit it.
    /// </summary>
    /// <remarks>
    /// Line 1699 sets the arena size from iconDimensions and $07, and
    /// IsValidCreatureLoc then from iconDimensions and $7F
    /// (cbtmap.pas:589); <see cref="CombatSession.TryRestoreToArena(
    /// CombatantState, CombatPosition, bool)"/> applies the second.
    /// </remarks>
    private static bool ReviveDeadCreature(
        Func<CombatantState, CombatPosition, bool> place,
        CombatantState walk,
        CombatPosition position)
    {
        if (!place(walk, position))
        {
            return false;
        }
        walk.Character.Status = CreatureStatus.Okay;
        walk.Character.InPlay = true;
        walk.Character.CurrentHitPoints =
            walk.Character.MaximumHitPoints;
        return true;
    }

    private static int IndexOf(
        IReadOnlyList<CombatantState> list,
        int start,
        Func<CombatantState, bool> predicate)
    {
        for (var index = start; index < list.Count; index++)
        {
            if (predicate(list[index]))
            {
                return index;
            }
        }
        return -1;
    }

    // effhndlr.pas:1697: the plain floor terrain index.
    private const byte GateTerrainId = 23;

    // gdconsts.pas:482-486 dirDeltaX/dirDeltaY, directions 0-7.
    private static readonly int[] DirectionDeltaX =
        [0, 1, 1, 1, 0, -1, -1, -1];

    private static readonly int[] DirectionDeltaY =
        [-1, -1, 0, 1, 1, 1, 0, -1];
}
