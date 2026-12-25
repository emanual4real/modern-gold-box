namespace ModernGoldBox.Core.Combat;

/// <summary>The arena as the terrain probe reads it: the creature on a cell and the cell's terrain.</summary>
public interface ICombatCellReader
{
    /// <summary>The creature whose icon covers the cell, or null (always null off the arena).</summary>
    CombatCreature? OccupantAt(int x, int y);

    /// <summary>
    /// The cell's terrain number as the arena holds it (cbtmap.pas GetArenaContents): 0 off the arena. Null when the map
    /// does not model the game's raw numbers (a synthetic test map); such a cell is never a cloud.
    /// </summary>
    byte? TerrainIdAt(int x, int y);

    /// <summary>The movement cost of a cell on the arena (255 cannot be entered).</summary>
    int MovementCostAt(int x, int y);
}

/// <summary>What <see cref="CombatTerrainProbe.Probe"/> finds one step from a creature.</summary>
/// <param name="Occupant">The last other creature on the shifted cells, in footprint order.</param>
/// <param name="TerrainId">The source's terrainIndex: 0 once a cell is off the arena; otherwise the costliest cell's
/// terrain (the last at equal cost), starting from terrain 23. Null when that cell's map has no raw numbers.</param>
/// <param name="MovementCost">The costliest cell's movement cost; meaningless when <see cref="LeavesArena"/>.</param>
/// <param name="StinkingCloud">A shifted cell holds a stinking cloud.</param>
/// <param name="AcidPool">A shifted cell holds an acid pool (CoK content).</param>
/// <param name="Cloudkill">A shifted cell holds a cloudkill cloud (DKK content).</param>
public readonly record struct CombatProbe(
    CombatCreature? Occupant,
    byte? TerrainId,
    int MovementCost,
    bool StinkingCloud,
    bool AcidPool,
    bool Cloudkill)
{
    public bool LeavesArena => TerrainId == 0;
}

/// <summary>
/// cbtmap.pas ProbeDirection (CoK 468-514, DKK 495-534): each cell of a creature's footprint shifted one step. Both games
/// run DKK's rule (decisions CM-3 and CM-4, user, 2026-12-24): cloud cells set their flag and also compete for the
/// costliest terrain, the flags are still read on the cells after an off-arena one, and the probe knows every cloud the
/// game has (<see cref="ICombatPolicy.SpecialTerrains"/>).
/// </summary>
public static class CombatTerrainProbe
{
    /// <summary>cbtmap.pas: the terrain a probe starts from (an ordinary floor in both games).</summary>
    public const byte StartTerrain = 23;

    // gdconsts.pas: dirDeltaX/dirDeltaY (CoK) and directionX/directionY (DKK), the same: 0..7 and 8, the center.
    private static readonly sbyte[] DirectionX = [0, 1, 1, 1, 0, -1, -1, -1, 0];
    private static readonly sbyte[] DirectionY = [-1, -1, 0, 1, 1, 1, 0, -1, 0];

    /// <param name="self">The prober, which is never reported as the occupant.</param>
    /// <param name="footprint">The prober's cells before the step.</param>
    /// <param name="direction">0..7, or 8 for its own cells.</param>
    public static CombatProbe Probe(
        CombatCreature self,
        IEnumerable<GridPoint> footprint,
        int direction,
        ICombatCellReader cells,
        ICombatPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(self);
        ArgumentNullException.ThrowIfNull(footprint);
        ArgumentNullException.ThrowIfNull(cells);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentOutOfRangeException.ThrowIfNegative(direction);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(direction, 8);
        var special = policy.SpecialTerrains;
        CombatCreature? occupant = null;
        byte? terrain = StartTerrain;
        var cost = (int)policy.GetTerrain(StartTerrain).MovementCost;
        var best = 1;
        bool stinking = false, acid = false, cloudkill = false;
        foreach (var tile in footprint)
        {
            var x = tile.X + DirectionX[direction];
            var y = tile.Y + DirectionY[direction];
            var cell = cells.TerrainIdAt(x, y);
            var found = cell == 0 ? null : cells.OccupantAt(x, y);
            if (found is not null && !ReferenceEquals(found, self))
            {
                occupant = found;
            }

            if (cell is { } id && id != 0)
            {
                stinking |= id == special.StinkingCloud;
                acid |= id == special.AcidPool;
                cloudkill |= id == special.Cloudkill;
            }

            if (cell == 0 || terrain == 0)
            {
                terrain = 0;
                continue;
            }

            var cellCost = cells.MovementCostAt(x, y);
            if (cellCost >= best)
            {
                best = cellCost;
                cost = cellCost;
                terrain = cell;
            }
        }

        return new CombatProbe(occupant, terrain, cost, stinking, acid, cloudkill);
    }
}
