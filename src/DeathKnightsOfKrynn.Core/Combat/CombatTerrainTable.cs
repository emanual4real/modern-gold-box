namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// A combat terrain (types.pas:TTerrain; gdconsts.pas:terrain, lines 1501-1560).
/// A cell holds the terrain's number from 1 to 69, which is its tile plus one
/// for the dungeon's tiles; <see cref="Code"/> is the tile the picture uses.
/// </summary>
/// <param name="MovementCost">What a step onto the cell costs; 255 cannot be entered.</param>
/// <param name="Clearance">How much room the cell leaves for a large creature.</param>
/// <param name="Blocking">0 open, 2 blocks sight and shots.</param>
public readonly record struct CombatTerrain(byte MovementCost, byte Clearance, byte Blocking, byte Code)
{
    public const byte Impassable = 255;

    public bool IsPassable => MovementCost != Impassable;
}

/// <summary>DKK's terrain table (it is not CoK's: the games' terrain ids cannot be shared).</summary>
public static class CombatTerrainTable
{
    public const int Count = 69;

    // gdconsts.pas:1501, in order; the first entry is terrain 1.
    private static readonly CombatTerrain[] Terrains =
    [
        new(255, 1, 2, 0),
        new(255, 1, 2, 1),
        new(255, 1, 2, 2),
        new(255, 1, 2, 3),
        new(1, 1, 0, 4),
        new(255, 1, 2, 5),
        new(255, 1, 2, 6),
        new(255, 1, 2, 7),
        new(1, 1, 0, 8),
        new(255, 1, 2, 9),
        new(1, 1, 0, 10),
        new(255, 1, 2, 11),
        new(1, 1, 0, 12),
        new(255, 1, 2, 13),
        new(1, 1, 0, 14),
        new(255, 1, 2, 15),
        new(1, 1, 0, 16),
        new(255, 1, 2, 17),
        new(255, 1, 2, 18),
        new(255, 1, 2, 19),
        new(255, 1, 2, 20),
        new(255, 1, 2, 21),
        new(1, 1, 0, 22),
        new(1, 1, 0, 23),
        new(255, 1, 2, 24),
        new(2, 2, 0, 38),
        new(1, 1, 0, 39),
        new(1, 1, 0, 14),
        new(1, 1, 0, 13),
        new(1, 1, 0, 20),
        new(1, 1, 0, 21),
        new(255, 1, 2, 0),
        new(255, 1, 2, 1),
        new(255, 1, 2, 2),
        new(255, 1, 2, 3),
        new(255, 1, 2, 4),
        new(1, 1, 0, 5),
        new(1, 1, 0, 6),
        new(1, 1, 0, 7),
        new(1, 1, 0, 8),
        new(1, 1, 0, 9),
        new(255, 1, 2, 10),
        new(255, 1, 2, 11),
        new(2, 1, 0, 12),
        new(1, 1, 0, 13),
        new(1, 1, 0, 14),
        new(1, 1, 0, 15),
        new(1, 1, 0, 16),
        new(1, 1, 0, 17),
        new(2, 1, 0, 18),
        new(2, 1, 0, 19),
        new(1, 1, 0, 20),
        new(1, 1, 0, 21),
        new(1, 1, 0, 22),
        new(255, 1, 0, 23),
        new(255, 1, 0, 24),
        new(255, 1, 0, 25),
        new(1, 1, 0, 26),
        new(1, 1, 0, 27),
        new(1, 1, 0, 28),
        new(1, 0, 0, 29),
        new(1, 0, 0, 30),
        new(255, 0, 0, 31),
        new(255, 1, 0, 32),
        new(2, 1, 0, 33),
        new(1, 1, 0, 34),
        new(255, 1, 0, 35),
        new(1, 1, 0, 36),
        new(1, 1, 0, 37),
    ];

    /// <summary>Terrain number 1 to <see cref="Count"/> as the arena cells hold it.</summary>
    public static CombatTerrain Get(byte terrainId)
    {
        if (terrainId is 0 or > Count)
        {
            throw new ArgumentOutOfRangeException(nameof(terrainId));
        }
        return Terrains[terrainId - 1];
    }
}
