using ModernGoldBox.Core;

namespace ModernGoldBox.Core.Combat;

/// <summary>fxengine.pas (DKK): RefreshExplosionMap (1113-1125) and CountDownAreaEffects (1127-1183): the spell clouds on the arena.</summary>
// Unimplemented: the "the air clears a little..." message when a cloud ends (CharHlp.PrintBottomLine).
// SOURCE DEFECT (C# requirement): fxengine.pas:1113-1183 write the arena cells of a cloud at the edge of the arena without a range check
// (into the memory beside the arena). Cells outside the arena are skipped here.
public static class AreaEffects
{
    private const byte CorpseTerrain = 31;

    /// <summary>FxEngine.RefreshExplosionMap: paints each cloud's covered cells on the arena.</summary>
    public static void RefreshExplosionMap<TCreature>(ICombatField<TCreature> state)
        where TCreature : CombatCreature
    {
        foreach (var cloud in state.Clouds)
        {
            for (var index = 0; index < cloud.CellCount; index++)
            {
                if (cloud.Covered[index])
                {
                    Set(state, cloud.Cell(index), cloud.Terrain);
                }
            }
        }
    }

    /// <summary>
    /// FxEngine.CountDownAreaEffects: removes the clouds that have run out, putting back the terrain they covered (or the
    /// occupied marker where a downed creature lies), and paints the rest. With <paramref name="immediate"/> only clouds marked
    /// for clearing (-1, as dispelling does) go and none count down; otherwise a cloud goes at 1 or less and the others count
    /// down by 1. True when a cloud was removed.
    /// </summary>
    public static bool CountDownAreaEffects<TCreature>(ICombatField<TCreature> state, bool immediate)
        where TCreature : CombatCreature
    {
        var removed = CombatClouds.CountDown(state.Clouds, immediate);
        foreach (var cloud in removed)
        {
            for (var index = 0; index < cloud.CellCount; index++)
            {
                if (!cloud.Covered[index])
                {
                    continue;
                }

                var cell = cloud.Cell(index);
                var occupied = state.Downed.Any(body => body.Creature is not null && body.X == cell.X && body.Y == cell.Y)
                    || state.Bodies.Any(body => body.X == cell.X && body.Y == cell.Y);
                Set(state, cell, occupied ? CorpseTerrain : cloud.Under[index]);
            }
        }

        if (removed.Count > 0)
        {
            RefreshExplosionMap(state);
        }

        return removed.Count > 0;
    }

    private static void Set<TCreature>(ICombatField<TCreature> state, GridPoint cell, byte terrain)
        where TCreature : CombatCreature
    {
        if (cell.X is >= 0 and < CombatArenaGrid.Width && cell.Y is >= 0 and < CombatArenaGrid.Height)
        {
            state.Arena.SetTerrain(cell.X, cell.Y, terrain);
        }
    }
}
