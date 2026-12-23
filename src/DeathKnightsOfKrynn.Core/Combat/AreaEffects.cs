namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>fxengine.pas (DKK): RefreshExplosionMap (1113-1125) and CountDownAreaEffects (1127-1183): the spell clouds on the arena.</summary>
// Unimplemented: the "the air clears a little..." message when a cloud ends (CharHlp.PrintBottomLine).
// SOURCE DEFECT (C# requirement): fxengine.pas:1113-1183 write the arena cells of a cloud at the edge of the arena without a range check
// (into the memory beside the arena). Cells outside the arena are skipped here.
public static class AreaEffects
{
    private const byte CorpseTerrain = 31;

    // gdconsts.pas:1497-1499 and 1624: the cell offsets of the compass directions 0..7 (8 the center), and a cloud's cells as
    // directions: the center, then clockwise from east (patchDir).
    private static readonly int[] DirectionX = [0, 1, 1, 1, 0, -1, -1, -1, 0];
    private static readonly int[] DirectionY = [-1, -1, 0, 1, 1, 1, 0, -1, 0];
    private static readonly int[] PatchDirection = [8, 2, 3, 4, 5, 6, 7, 0, 1];

    /// <summary>FxEngine.RefreshExplosionMap: paints each cloud's covered cells on the arena.</summary>
    public static void RefreshExplosionMap(CombatState state)
    {
        foreach (var cloud in state.Clouds)
        {
            for (var index = 0; index < 9; index++)
            {
                if (cloud.Covered[index])
                {
                    Set(state, cloud.X + DirectionX[PatchDirection[index]], cloud.Y + DirectionY[PatchDirection[index]], cloud.Terrain);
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
    public static bool CountDownAreaEffects(CombatState state, bool immediate)
    {
        var removed = false;
        foreach (var cloud in state.Clouds.ToList())
        {
            var eligible = immediate ? cloud.Countdown == -1 : cloud.Countdown <= 1;
            if (eligible)
            {
                for (var index = 0; index < 9; index++)
                {
                    if (!cloud.Covered[index])
                    {
                        continue;
                    }

                    var x = cloud.X + DirectionX[PatchDirection[index]];
                    var y = cloud.Y + DirectionY[PatchDirection[index]];
                    var occupied = state.Downed.Any(body => body.Creature is not null && body.X == x && body.Y == y)
                        || state.Bodies.Any(body => body.X == x && body.Y == y);
                    Set(state, x, y, occupied ? CorpseTerrain : cloud.Under[index]);
                }

                removed = true;
                state.Clouds.Remove(cloud);
            }
            else if (!immediate)
            {
                cloud.Countdown--;
            }
        }

        if (removed)
        {
            RefreshExplosionMap(state);
        }

        return removed;
    }

    private static void Set(CombatState state, int x, int y, byte terrain)
    {
        if (x is >= 0 and < CombatArena.Width && y is >= 0 and < CombatArena.Height)
        {
            state.Arena.SetTerrain(x, y, terrain);
        }
    }
}
