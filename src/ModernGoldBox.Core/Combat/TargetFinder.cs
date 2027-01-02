using ModernGoldBox.Core;

namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The two effect checks of CbtActs.CanTarget (cbtacts.pas:654-680). Each returns true when an effect refuses the
/// target, as an effect handler does by setting GDVars.targetRefused.
/// </summary>
// The veto is answered by EffectVeto over the effect engine (FightAiServices sets it); NoTargetVeto is for a fight without effects.
public interface ITargetVeto<in TCreature>
    where TCreature : CombatCreature
{
    /// <summary>TARGET_VETO on the target, with the attacker as the current character.</summary>
    bool TargetRefuses(TCreature attacker, TCreature target);

    /// <summary>ATTACKER_VETO on the attacker, with the target as its target.</summary>
    bool AttackerRefuses(TCreature attacker);
}

/// <summary>An <see cref="ITargetVeto"/> for a fight with no effects.</summary>
public sealed class NoTargetVeto<TCreature> : ITargetVeto<TCreature>
    where TCreature : CombatCreature
{
    public bool TargetRefuses(TCreature attacker, TCreature target) => false;

    public bool AttackerRefuses(TCreature attacker) => false;
}

/// <summary>
/// Finding targets in the arena: pathing.pas:BuildTargetList (241-311), charhlp.pas:CountTargets (1386-1412) and
/// CalcDistance (1414-1428), cbtacts.pas:CanTarget (654-680) and AcquireTarget (1836-1887). The line walk and the sorting
/// are the engine's (<see cref="GridTargetListBuilder"/>), which Champions of Krynn shares; the comparison found them the
/// same (docs/dev/krynn/dkk/compare/pathing.md).
/// </summary>
// PORT DEFECT: pathing.pas:WalkLine (169-181) takes the clearance of the cell each walk starts from; the engine's builder
// takes one clearance for the whole icon, and the port gives it the clearance of the icon's upper-left cell. The two
// differ only for an icon of more than one cell standing on cells of different clearance.
// Effect 91 (the yell target) swaps a target to the front of the list in CountTargets and makes AcquireTarget pick it first
// (charhlp.pas:1403-1411, cbtacts.pas:1865-1868); EffectEngine.YellTaunt sets the yeller, which FightAiServices passes in.
public class TargetFinder<TCreature>(
    CombatArenaGrid arena,
    IReadOnlyList<TCreature> creatures,
    IRandom random,
    ITargetVeto<TCreature> veto)
    where TCreature : CombatCreature
{
    private readonly DiceRoller dice = new(random);

    public CombatArenaGrid Arena => arena;

    public IReadOnlyList<TCreature> Creatures => creatures;

    /// <summary>The effects that refuse a target; set when the effect engine exists.</summary>
    public ITargetVeto<TCreature> Veto { get; set; } = veto;

    /// <summary>arena^.distMode: when set, the terrain does not block a line, only the distance limits it.</summary>
    private bool distanceMode;

    /// <summary>GDVars.targetIndices: the creatures CountTargets found, nearest first; null where one was struck out.</summary>
    public IReadOnlyList<TCreature?> TargetIndices => targetIndices;

    /// <summary>GDVars.yellTarget: the creature whose yell taunted the others (null until someone yells).</summary>
    public Func<TCreature?>? YellTarget { get; set; }

    private List<TCreature?> targetIndices = [];

    /// <summary>
    /// pathing.pas:BuildTargetList: every creature in the arena (the seeker too, at distance 0) that a line reaches from the
    /// seeker's icon within <paramref name="range"/>, nearest first. The distances are doubled.
    /// </summary>
    public IReadOnlyList<GridTargetEntry<TCreature>> BuildTargetList(TCreature seeker, int range) =>
        BuildTargetList(seeker.X, seeker.Y, seeker.IconSize, range);

    /// <summary>pathing.pas:BuildTargetList from a cell (x, y) for an icon of <paramref name="iconSize"/>: the creatures near a spell's aimed cell.</summary>
    public IReadOnlyList<GridTargetEntry<TCreature>> BuildTargetList(int x, int y, byte iconSize, int range) =>
        GridTargetListBuilder.Build(
            new GridPoint(x, y),
            iconSize,
            range,
            GridDirection.Any,
            creatures
                .Where(creature => creature.IconSize > 0)
                .Select(creature => new GridTargetCandidate<TCreature>(
                    creature,
                    new GridPoint(creature.X, creature.Y),
                    creature.IconSize)),
            point => arena.Terrain(point.X, point.Y).Blocking,
            arena.Terrain(x, y).Clearance,
            ignoreTerrain: distanceMode);

    /// <summary>
    /// charhlp.pas:CountTargets: the creatures within range of the seeker that are on the other side (or its own, with
    /// <paramref name="sameSide"/>), kept in <see cref="TargetIndices"/>. Returns how many.
    /// </summary>
    public int CountTargets(TCreature seeker, int range, bool sameSide)
    {
        var side = sameSide ? seeker.Side : EnemyTeam(seeker);
        targetIndices = [.. BuildTargetList(seeker, range)
            .Where(entry => entry.Target.Side == side)
            .Select(entry => (TCreature?)entry.Target)];
        // charhlp.pas:1415-1426: a creature under the yell (effect 91) has the yeller moved to the front of the list.
        if (HasYellEffect(seeker) && YellTarget?.Invoke() is { } yeller)
        {
            var found = targetIndices.IndexOf(yeller);
            if (found > 0)
            {
                (targetIndices[0], targetIndices[found]) = (targetIndices[found], targetIndices[0]);
            }
        }

        return targetIndices.Count;
    }

    /// <summary>
    /// charhlp.pas:CalcDistance: the distance in squares from a creature to another, ignoring the terrain.
    /// </summary>
    // SOURCE DEFECT: charhlp.pas:1424-1426 stops at the last entry when the other creature is not in the list and answers
    // with that entry's distance; with an empty list it reads an entry nothing has set. C# has no entry to read there, so
    // an empty list gives 0.
    public byte Distance(TCreature from, TCreature? other)
    {
        distanceMode = true;
        var list = BuildTargetList(from, 255);
        distanceMode = false;
        if (list.Count == 0)
        {
            return 0;
        }

        var entry = list.FirstOrDefault(candidate => ReferenceEquals(candidate.Target, other)) ?? list[^1];
        return (byte)(entry.DoubledDistance / 2);
    }

    /// <summary>cbtacts.pas:CanTarget: whether an attacker may target a creature, which is always so for itself.</summary>
    public bool CanTarget(TCreature attacker, TCreature? target, bool allowAlly)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        if (target is null)
        {
            return false;
        }

        if (ReferenceEquals(attacker, target))
        {
            return true;
        }

        var refused = Veto.TargetRefuses(attacker, target);
        if (!refused && (target.Side != attacker.Side || allowAlly))
        {
            var saved = attacker.Target;
            attacker.Target = target;
            refused |= Veto.AttackerRefuses(attacker);
            attacker.Target = saved;
        }
        else
        {
            refused = true;
        }

        return !refused;
    }

    /// <summary>
    /// cbtacts.pas:AcquireTarget: keeps the creature's target when it is still a valid one, otherwise picks one of the
    /// creatures in range at random (20 tries, striking out those that cannot be targeted). When none can be reached and
    /// the creature did not drop its target, it tries once more ignoring the terrain: such a target is taken when
    /// <paramref name="anyReachable"/> is set. Sets <see cref="CombatCreature.Target"/>; returns whether it has one.
    /// </summary>
    public bool AcquireTarget(TCreature creature, byte range, bool anyReachable, bool dropCurrent, bool allies)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var target = (TCreature?)creature.Target;
        if (dropCurrent ||
            (target is not null &&
             (target.Side == creature.Side ||
              !target.Character.InPlay ||
              !CanTarget(creature, target, allies))))
        {
            creature.Target = null;
        }

        var accepted = creature.Target is not null;
        var retry = false;
        var lastRetry = false;
        while (!accepted && !lastRetry)
        {
            lastRetry = retry;
            if (retry && !dropCurrent)
            {
                distanceMode = true;
            }

            var attempts = 20;
            var count = CountTargets(creature, range, allies);
            while (attempts > 0 && !accepted && count > 0)
            {
                attempts--;
                var choice = HasYellEffect(creature) && attempts == 19 && YellTarget?.Invoke() is { } yelled && ReferenceEquals(targetIndices[0], yelled)
                    ? 1
                    : dice.Roll(1, (byte)count);
                if (targetIndices[choice - 1] is { } candidate)
                {
                    if ((anyReachable && distanceMode) || CanTarget(creature, candidate, allies))
                    {
                        accepted = true;
                        creature.Target = candidate;
                    }
                    else
                    {
                        targetIndices[choice - 1] = null;
                        // Any left to try keeps the loop going; otherwise there is nothing more to find.
                        if (!targetIndices.Take(count).Any(left => left is not null))
                        {
                            count = 0;
                        }
                    }
                }
            }

            retry = true;
        }

        distanceMode = false;
        return accepted;
    }

    /// <summary>charhlp.pas:HasEffect(creature, 91): the creature wants to kill the yeller. A game without the yell has none.</summary>
    protected virtual bool HasYellEffect(TCreature creature) => false;

    // charhlp.pas:EnemyTeam: the other side.
    private static CombatSide EnemyTeam(TCreature creature) =>
        creature.Side == CombatSide.Player ? CombatSide.Enemy : CombatSide.Player;
}
