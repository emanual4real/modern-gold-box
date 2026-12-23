using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The arena side of a creature's move: cbtmap.pas (DKK) ProbeDirection 495-534 and BuildArenaArrays 269-286,
/// pathing.pas WalkLine 166-200, and the rules part of cbtacts.pas CombatMoveCreature 425-472 (the step's cost, the new
/// cell and the attack counters). Over the creatures' places the fight keeps on <see cref="RoundCreature"/>.
/// </summary>
// Unimplemented: the display of the step (UpdateCombatMapTile, ScrollView, the quick-fight scroll, GDVars.showTurn) and the
// step sound (Music.SendSoundCommand(stepSound)); the view is not ported. GuardersAttack is the caller's.
public sealed class CombatMovement(CombatArena arena, IReadOnlyList<RoundCreature> creatures)
{
    // gdconsts.pas:directionX, directionY: the cell offsets of the compass directions 0..7 and of 8, the center.
    private static readonly sbyte[] DirectionX = [0, 1, 1, 1, 0, -1, -1, -1, 0];
    private static readonly sbyte[] DirectionY = [-1, -1, 0, 1, 1, 1, 0, -1, 0];

    // c_terr: the cloud terrains the probe reports (cbtmap.pas:524-525).
    private const byte CloudkillTerrain = 28;
    private const byte StinkingCloudTerrain = 29;

    // cbtmap.pas:508: the terrain a probe starts from, an ordinary floor.
    private const byte StartTerrain = 23;

    /// <summary>
    /// cbtmap.pas:ProbeDirection: each cell of the creature's icon shifted one step in <paramref name="direction"/> (0..7,
    /// or 8 for its own cells). Reports the last other creature standing on those cells (its slot, from 1), the terrain with
    /// the highest movement cost (0 when a cell is off the arena), and whether a cell holds a stinking cloud or a cloudkill.
    /// </summary>
    // Unlike CoK, DKK keeps testing the cloud flags on the cells after an off-arena one (docs/krynn/dkk/compare/cbtmap.md).
    public AiProbe Probe(RoundCreature creature, int direction)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentOutOfRangeException.ThrowIfNegative(direction);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(direction, 8);
        byte occupant = 0;
        byte terrain = StartTerrain;
        byte best = 1;
        var stinking = false;
        var cloudkill = false;
        var slot = SlotOf(creature);
        foreach (var tile in GridIconFootprint.GetTiles(new GridPoint(creature.X, creature.Y), creature.IconSize))
        {
            var x = tile.X + DirectionX[direction];
            var y = tile.Y + DirectionY[direction];
            // cbtmap.pas:GetArenaContents: off the arena there is no creature and terrain 0.
            byte found = 0;
            byte cell = 0;
            if (x is >= 0 and < CombatArena.Width && y is >= 0 and < CombatArena.Height)
            {
                cell = arena.TerrainId(x, y);
                found = CreatureAt(x, y);
            }

            if (found == slot)
            {
                found = 0;
            }

            if (found > 0)
            {
                occupant = found;
            }

            if (cell == StinkingCloudTerrain)
            {
                stinking = true;
            }
            else if (cell == CloudkillTerrain)
            {
                cloudkill = true;
            }

            if (cell == 0 || terrain == 0)
            {
                terrain = 0;
            }
            else if (CombatTerrainTable.Get(cell).MovementCost >= best)
            {
                best = CombatTerrainTable.Get(cell).MovementCost;
                terrain = cell;
            }
        }

        return new AiProbe(occupant, terrain, stinking, cloudkill);
    }

    /// <summary>
    /// pathing.pas:WalkLine from the creature's cell to the target's with the terrain blocking (distMode 0) and the range
    /// <paramref name="distance"/>; leaves the doubled distance walked in it. True when the line is clear.
    /// </summary>
    public bool WalkLine(RoundCreature creature, RoundCreature target, ref ushort distance)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(target);
        var result = GridLineWalker.Walk(
            new GridPoint(creature.X, creature.Y),
            new GridPoint(target.X, target.Y),
            distance,
            arena.Terrain(creature.X, creature.Y).Clearance,
            point => point.X is < 0 or >= CombatArena.Width || point.Y is < 0 or >= CombatArena.Height
                ? null
                : arena.Terrain(point.X, point.Y).Blocking);
        distance = (ushort)result.DoubledDistance;
        return result.Reached;
    }

    /// <summary>pathing.pas:WalkLine from the creature's cell to a cell: the same walk, for the aim cursor.</summary>
    public bool WalkLine(RoundCreature creature, int x, int y, ref ushort distance)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var result = GridLineWalker.Walk(
            new GridPoint(creature.X, creature.Y),
            new GridPoint(x, y),
            distance,
            arena.Terrain(creature.X, creature.Y).Clearance,
            point => point.X is < 0 or >= CombatArena.Width || point.Y is < 0 or >= CombatArena.Height
                ? null
                : arena.Terrain(point.X, point.Y).Blocking);
        distance = (ushort)result.DoubledDistance;
        return result.Reached;
    }

    /// <summary>
    /// cbtacts.pas:CombatMoveCreature without its display and its guards: the step costs the new cell's movement cost (2 for
    /// a straight step, 3 for a diagonal one), which takes all that is left when more, and the creature stands on the cell
    /// with no attacks taken.
    /// </summary>
    // SOURCE DEFECT: cbtacts.pas:433-436 indexes the terrain table with the cell the step reaches without checking it is on
    // the arena or can be entered; the AI probes first, so it never steps off. C# throws for a cell off the arena.
    public void Step(RoundCreature creature, int direction)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var x = creature.X + DirectionX[direction];
        var y = creature.Y + DirectionY[direction];
        // cost is a Byte, so a cost of 255 times 2 or 3 wraps as it does in the source (range checks are off).
        var cost = unchecked((byte)(arena.Terrain(x, y).MovementCost * (direction % 2 == 1 ? 3 : 2)));
        creature.Movement = cost > creature.Movement ? (byte)0 : (byte)(creature.Movement - cost);
        creature.X = x;
        creature.Y = y;
        creature.AttacksTaken = 0;
        creature.AttackAngles = 0;
    }

    /// <summary>gdconsts.pas:directionX and directionY: the cell offset of a compass direction 0..7 (8 is the center).</summary>
    public static (int X, int Y) Delta(int direction) => (DirectionX[direction], DirectionY[direction]);

    // cbtmap.pas:BuildArenaArrays: the later slot wins a cell two icons share. 0 for none, else the slot from 1.
    private byte CreatureAt(int x, int y)
    {
        byte found = 0;
        for (var index = 0; index < creatures.Count; index++)
        {
            var other = creatures[index];
            if (other.IconSize > 0 &&
                GridIconFootprint.GetTiles(new GridPoint(other.X, other.Y), other.IconSize).Contains(new GridPoint(x, y)))
            {
                found = (byte)(index + 1);
            }
        }

        return found;
    }

    private byte SlotOf(RoundCreature creature)
    {
        for (var index = 0; index < creatures.Count; index++)
        {
            if (ReferenceEquals(creatures[index], creature))
            {
                return (byte)(index + 1);
            }
        }

        return 0;
    }
}
