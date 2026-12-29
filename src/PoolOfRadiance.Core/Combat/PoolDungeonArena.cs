using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace PoolOfRadiance.Core.Combat;

/// <summary>A dungeon fight's arena (OVL10.PAS, BuildDungeonMap), on the shared builder.</summary>
// Unimplemented: the wilderness arena (BuildWildernessMap); the maps of the land are not ported.
public static class PoolDungeonArena
{
    private const byte GroundTerrain = 23;
    private const byte GroundPicture = 22;

    // The script block whose arenas get no rare tiles of the last kind.
    private const byte BlockWithoutRareTiles = 0x0A;

    // The game draws no features on the floor, so no cell counts as floor to the builder.
    private static readonly DungeonArenaProfile Profile = new(
        FillTerrain: GroundTerrain,
        NorthWestDoorPassageTile: 13,
        NorthEastDoorOpenTile: 1,
        IsFloor: _ => false,
        NorthEastWallOpenTile: 3);

    public static CombatArenaGrid Build(IDungeonArenaSource map, int partyX, int partyY, byte scriptBlock, IRandom random)
    {
        var cells = new DungeonArenaBuilder(random, Profile).Build(map, partyX, partyY);
        var arena = new CombatArenaGrid(new PoolCombatPolicy(), cells);
        ScatterRareTiles(arena, scriptBlock, random);
        return arena;
    }

    // OVL10.PAS, ScatterRareTiles: a column at a time, over the plain ground.
    private static void ScatterRareTiles(CombatArenaGrid arena, byte scriptBlock, IRandom random)
    {
        for (var x = 0; x < CombatArenaGrid.Width; x++)
        {
            for (var y = 0; y < CombatArenaGrid.Height; y++)
            {
                if (arena.Terrain(x, y).TileId != GroundPicture)
                {
                    continue;
                }
                switch (random.Next(1, 100))
                {
                    case 98:
                        arena.SetTerrain(x, y, 0x1A);
                        break;
                    case 99:
                        arena.SetTerrain(x, y, 0x1B);
                        break;
                    case 100 when scriptBlock != BlockWithoutRareTiles && random.Next(1, 100) == 1:
                        arena.SetTerrain(x, y, random.Next(1, 10) <= 6 ? (byte)0x1C : (byte)0x1D);
                        break;
                }
            }
        }
    }
}
