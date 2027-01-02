using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Combat.Spells;

/// <summary>
/// magic.pas (DKK line numbers; CoK's CollectConeTargets, LightningAttackAt and LightningPath match them step for step,
/// docs/dev/krynn/dkk/compare/magic.md): how a spell covers the arena. <see cref="CollectConeTargets"/> (with SetLine, ClampCell and CollectAlong, which
/// are its nested routines) picks the creatures of a cone or a burst, and <see cref="LightningPath"/> and
/// <see cref="LightningAttackAt"/> send a bolt that rebounds off dungeon walls.
/// </summary>
/// <param name="arena">GDVars.arena.</param>
/// <param name="creatureAt">The slot (from 1) of the creature on a cell, 0 for none: the creature half of CbtMap.GetArenaContents.</param>
/// <param name="creaturesNear">Pathing.BuildTargetList(x, y, range, any direction, icon size 1): the slots of the creatures within
/// range of a cell, nearest first.</param>
// Unimplemented: the sounds of the bolts and the dungeon
// gate GDVars.zone0^.inDungeon, which the caller passes in.
public sealed class SpellShapes(CombatArenaGrid arena, Func<int, int, byte> creatureAt, Func<int, int, int, IReadOnlyList<byte>> creaturesNear)
    : ISpellShapes
{
    private const int MaxColumn = 49;
    private const int MaxRow = 24;
    private const byte Impassable = 255;

    // gdconsts.pas:262-272.
    private static readonly int[] NearX = [-1, 0, 0, 1, 1, 0, 0, -1];
    private static readonly int[] NearY = [0, -1, -1, 0, 0, 1, 1, 0];
    private static readonly int[] FarX = [1, 1, 0, 0, -1, -1, 0, 0];
    private static readonly int[] FarY = [0, 0, 1, 1, 0, 0, -1, -1];
    private static readonly int[] DirectionX = [0, 1, 1, 1, 0, -1, -1, -1];
    private static readonly int[] DirectionY = [-1, -1, 0, 1, 1, 1, 0, -1];

    /// <summary>
    /// CbtMap.GetArenaContents: the creature slot and the terrain id of a cell. The coordinates are Bytes in the source, so a
    /// negative one wraps; a cell off the arena has no creature and terrain 0.
    /// </summary>
    public (byte Creature, byte Terrain) Contents(int x, int y)
    {
        x = unchecked((byte)x);
        y = unchecked((byte)y);
        return x < CombatArenaGrid.Width && y < CombatArenaGrid.Height ? (creatureAt(x, y), arena.TerrainId(x, y)) : ((byte)0, (byte)0);
    }

    /// <summary>Pathing.BuildTargetList(x, y, range, any direction, icon size 1): the slots of the creatures within range of a cell, nearest first.</summary>
    public IReadOnlyList<byte> CreaturesNear(int x, int y, int range) => creaturesNear(x, y, range);

    /// <summary>magic.pas:ClampCell (1128-): keeps a cell on the arena, columns 0..49 and rows 0..24.</summary>
    public static (int X, int Y) ClampCell(int x, int y) => (Math.Clamp(x, 0, MaxColumn), Math.Clamp(y, 0, MaxRow));

    /// <summary>
    /// magic.pas:SetLine (1118-): starts the line walk; the cells are Bytes read as ShortInts, so 255 is -1.
    /// </summary>
    public static GridPathStepper SetLine(byte startX, byte startY, int endX, int endY) =>
        new(new GridPoint(unchecked((sbyte)startX), unchecked((sbyte)startY)), new GridPoint(unchecked((sbyte)endX), unchecked((sbyte)endY)));

    /// <summary>pathing.pas:NextPathStep's step: the compass direction (gdconsts.directionMatrix) of the move just made.</summary>
    private static int Direction(GridPoint from, GridPoint to) =>
        Enumerable.Range(0, 8).First(d => DirectionX[d] == to.X - from.X && DirectionY[d] == to.Y - from.Y);

    /// <summary>
    /// magic.pas:CollectConeTargets (507, 1085-): the creatures a cone or burst takes, as slots in the order the spell offers them, never
    /// the caster's. The aimed line is extended to the cone's length and cut short by terrain; with two or three rays one or two more
    /// lines run to cells beside its end; 255 rays take the creatures within 3 cells of the end instead.
    /// </summary>
    /// <param name="casterSlot">The slot of GDVars.currentCharacter.</param>
    /// <param name="width">The number of lines (1, 2 or 3), or 255 for an area at the end.</param>
    /// <param name="reach">The cone's length in cells.</param>
    // SOURCE DEFECT: magic.pas:1190-1203 never sets `found` back to False once a creature has been met twice on the main line, so no
    // later creature on it is added.
    // SOURCE DEFECT: magic.pas:1226-1228 write the area's creatures over the line's list without ending it, so creatures past the area's
    // length stay in the list.
    // SOURCE DEFECT (C# requirement): `directions` (an array of 50, magic.pas:1076), `finalDirection` and `lastIndex` are read unset
    // when the aimed line has no steps or meets no creature; they read 0 here, and the list holds 31 creatures (candidates[0..30]),
    // so a 31st is dropped instead of written past the array.
    public IReadOnlyList<byte> CollectConeTargets(byte casterSlot, byte fromX, byte fromY, byte toX, byte toY, byte width, byte reach)
    {
        var candidates = new byte[31];
        var directions = new int[50];
        var aimX = (int)unchecked((sbyte)toX);
        var aimY = (int)unchecked((sbyte)toY);

        var path = SetLine(fromX, fromY, aimX, aimY);
        var pathIndex = 0;
        var previous = path.Current;
        while (path.Next())
        {
            directions[pathIndex++] = Direction(previous, path.Current);
            previous = path.Current;
        }

        var lastIndex = unchecked((byte)(pathIndex - 1));
        pathIndex = 0;
        reach = unchecked((byte)(reach * 2));
        var distance = path.Distance;
        var done = false;
        while (distance < reach && !done)
        {
            if (aimX is < 49 and > 0 && aimY is < 24 and > 0)
            {
                var direction = pathIndex < directions.Length ? directions[pathIndex] : 0;
                distance = unchecked((byte)(distance + (direction % 2 == 0 ? 2 : 3)));
                aimX += DirectionX[direction];
                aimY += DirectionY[direction];
                pathIndex = pathIndex == lastIndex ? 0 : pathIndex + 1;
            }
            else
            {
                done = true;
            }
        }

        (aimX, aimY) = ClampCell(aimX, aimY);

        // Pathing.WalkLine(fromX, fromY, toX, toY, range = reach, arena): the end becomes the cell where the walk stopped.
        var walk = GridLineWalker.Walk(
            new GridPoint(unchecked((sbyte)fromX), unchecked((sbyte)fromY)),
            new GridPoint(aimX, aimY),
            reach,
            arena.Terrain(unchecked((sbyte)fromX), unchecked((sbyte)fromY)).Clearance,
            point => point.X is < 0 or >= CombatArenaGrid.Width || point.Y is < 0 or >= CombatArenaGrid.Height
                ? null
                : arena.Terrain(point.X, point.Y).Blocking);
        if (!walk.Reached)
        {
            (aimX, aimY) = (walk.StoppedAt.X, walk.StoppedAt.Y);
        }

        path = SetLine(fromX, fromY, aimX, aimY);
        var count = 1;
        var found = false;
        var finalDirection = 0;
        previous = path.Current;
        while (path.Next())
        {
            var step = Direction(previous, path.Current);
            previous = path.Current;
            var occupant = Contents(path.Current.X, path.Current.Y).Creature;
            if (occupant == 0)
            {
                continue;
            }

            if (count > 1)
            {
                for (var i = 1; i < count; i++)
                {
                    if (candidates[i] == occupant)
                    {
                        found = true;
                    }
                }
            }
            else
            {
                found = false;
            }

            if (!found && count < candidates.Length)
            {
                candidates[count++] = occupant;
            }

            finalDirection = step;
        }

        if (width > 1 && width != 255)
        {
            var (nearX, nearY) = ClampCell(aimX + NearX[finalDirection], aimY + NearY[finalDirection]);
            var (farX, farY) = ClampCell(aimX + FarX[finalDirection], aimY + FarY[finalDirection]);
            CollectAlong(SetLine(fromX, fromY, farX, farY));
            if (width > 2)
            {
                CollectAlong(SetLine(fromX, fromY, nearX, nearY));
            }
        }

        if (width == 255)
        {
            var area = creaturesNear(aimX, aimY, 3);
            for (var i = 0; i < area.Count && i + 1 < candidates.Length; i++)
            {
                candidates[i + 1] = area[i];
            }
        }

        var targets = new List<byte>();
        for (var i = 1; i < candidates.Length && candidates[i] != 0; i++)
        {
            if (candidates[i] != casterSlot)
            {
                targets.Add(candidates[i]);
            }
        }

        return targets;

        // magic.pas:CollectAlong (1137-): each creature on the rest of the walked line, once.
        void CollectAlong(GridPathStepper line)
        {
            while (line.Next())
            {
                var occupant = Contents(line.Current.X, line.Current.Y).Creature;
                if (occupant == 0)
                {
                    continue;
                }

                for (var i = 1; i < candidates.Length; i++)
                {
                    if (candidates[i] == occupant)
                    {
                        break;
                    }

                    if (candidates[i] == 0)
                    {
                        candidates[i] = occupant;
                        break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// magic.pas:LightningAttackAt (503, 1932-): one cell of a bolt. A dungeon wall (impassable terrain) the bolt has not yet
    /// rebounded from makes it rebound; a creature on the cell other than the one just struck is hit.
    /// </summary>
    /// <param name="strike">FxEngine.InflictNonWeaponDamage(creature, damage, 2, FxEngine.RollSavingThrow(creature, saveType, 0)) on the creature of a slot.</param>
    /// <param name="bounced">In: whether the bolt has just rebounded. Out: set when it rebounds here.</param>
    public void LightningAttackAt(int x, int y, byte skipCreature, bool inDungeon, ref byte bounced, Action<byte> strike)
    {
        var (creature, cell) = Contents(x, y);
        bounced = cell > 0 && arena.Terrain(unchecked((byte)x), unchecked((byte)y)).MovementCost == Impassable && inDungeon && bounced == 0
            ? (byte)1
            : (byte)0;
        if (creature > 0 && creature != skipCreature)
        {
            strike(creature);
        }
    }

    /// <summary>The stretches of a lightning bolt, for the screen to show (magic.pas:1990).</summary>
    public Action<GridPoint, GridPoint>? Stretched { get; set; }

    /// <summary>
    /// magic.pas:LightningPath (505, 1954-): the bolt runs from the target cell away from the caster for its range (doubled), rebounding
    /// off walls and striking each creature it passes. The target cell (GDVars.targetX and targetY) moves to each rebound.
    /// </summary>
    /// <param name="targetX">GDVars.targetX; receives the last rebound cell.</param>
    /// <param name="targetY">GDVars.targetY.</param>
    /// <param name="originX">CbtMap.CombatCellX of the caster.</param>
    /// <param name="originY">CbtMap.CombatCellY of the caster.</param>
    /// <param name="doubleOnRebound">Non-zero doubles the length once after a rebound within 8 of the caster (4 cells).</param>
    /// <param name="strike">Strikes the creature of a slot.</param>
    /// <param name="areaSpellActive">GDVars.areaSpellActive, 1 for the length of the bolt.</param>
    // SOURCE DEFECT (C# requirement): magic.pas:1962-1980 leave `neighbor` unset until the first step is taken; it is 0 here.
    public void LightningPath(
        ref byte targetX, ref byte targetY, sbyte originX, sbyte originY, byte range, byte doubleOnRebound, bool inDungeon,
        Action<byte> strike, Action<byte>? areaSpellActive = null)
    {
        byte accepted = 0;
        var prior = Contents(targetX, targetY).Creature;
        var used = 0;
        var sign = (sbyte)1;
        var useRange = doubleOnRebound;
        if (originX == (sbyte)targetX && originY == (sbyte)targetY)
        {
            return;
        }

        byte neighbor = 0;
        byte cell = 0;
        var remaining = unchecked((byte)(range * 2));
        areaSpellActive?.Invoke(1);
        while (remaining > 0)
        {
            var endX = ((sbyte)targetX - originX) * sign * remaining + (sbyte)targetX;
            var endY = ((sbyte)targetY - originY) * sign * remaining + (sbyte)targetY;
            var path = new GridPathStepper(new GridPoint((sbyte)targetX, (sbyte)targetY), new GridPoint(endX, endY));
            do
            {
                var savedAt = path.Current;
                if (path.Current != path.End)
                {
                    bool stepped;
                    do
                    {
                        stepped = path.Next();
                        (neighbor, cell) = Contents(path.Current.X, path.Current.Y);
                        if (cell == 0 || arena.Policy.GetTerrain(cell).MovementCost == 1)
                        {
                            accepted = 0;
                        }
                    }
                    while (!(!stepped || (neighbor > 0 && neighbor != prior) || cell == 0
                        || arena.Policy.GetTerrain(cell).MovementCost > 1 || path.Distance >= remaining));
                }

                if (cell == 0)
                {
                    remaining = 0;
                }

                Stretched?.Invoke(savedAt, path.Current);

                LightningAttackAt(path.Current.X, path.Current.Y, prior, inDungeon, ref accepted, strike);
                prior = neighbor;
                if (accepted != 0)
                {
                    targetX = unchecked((byte)path.Current.X);
                    targetY = unchecked((byte)path.Current.Y);
                    var back = new GridPathStepper(new GridPoint((sbyte)targetX, (sbyte)targetY), new GridPoint(originX, originY));
                    while (back.Next())
                    {
                    }

                    if (useRange != 0 && back.Distance <= 8)
                    {
                        path.Distance = unchecked((byte)(path.Distance * 2));
                    }

                    sign = (sbyte)-sign;
                    useRange = 0;
                    prior = 0;
                }

                used = path.Distance - used;
                if (used < 2)
                {
                    used = 2;
                }

                remaining = remaining > used ? (byte)(remaining - used) : (byte)0;
                used = path.Distance;
            }
            while (accepted == 0 && remaining != 0);
        }

        areaSpellActive?.Invoke(0);
    }
}
