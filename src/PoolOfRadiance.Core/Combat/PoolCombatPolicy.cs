using ModernGoldBox.Core.Combat;

namespace PoolOfRadiance.Core.Combat;

/// <summary>Pool of Radiance's combat data for the shared rules.</summary>
public sealed class PoolCombatPolicy : ICombatPolicy
{
    // POOLVARS.PAS, CombatTiles (DS:2744, running on into the bytes declared for Footprints): cost, the room for a large
    // creature, what blocks sight, and the picture. Entry 0, off the map, is left out.
    private static readonly CombatTerrain[] Terrains =
    [
        new(255, 0, 2, 0),
        new(255, 0, 2, 1),
        new(255, 0, 2, 2),
        new(255, 0, 2, 3),
        new(1, 0, 0, 4),
        new(255, 0, 2, 5),
        new(255, 0, 2, 6),
        new(255, 0, 2, 7),
        new(1, 0, 0, 8),
        new(255, 0, 2, 9),
        new(1, 0, 0, 10),
        new(255, 0, 2, 11),
        new(1, 0, 0, 12),
        new(255, 0, 2, 13),
        new(1, 0, 0, 14),
        new(255, 0, 2, 15),
        new(1, 0, 0, 16),
        new(255, 0, 2, 17),
        new(255, 0, 2, 18),
        new(255, 0, 2, 19),
        new(255, 0, 2, 20),
        new(255, 0, 2, 21),
        new(1, 0, 0, 22),
        new(1, 0, 0, 23),
        new(255, 0, 2, 24),
        new(1, 0, 0, 34),
        new(1, 0, 0, 35),
        new(1, 0, 0, 36),
        new(1, 0, 0, 37),
        new(1, 0, 0, 38),
        new(1, 0, 0, 39),
        new(255, 0, 2, 0),
        new(255, 0, 2, 1),
        new(255, 0, 2, 2),
        new(255, 0, 2, 3),
        new(1, 0, 0, 4),
        new(1, 0, 0, 5),
        new(1, 0, 0, 6),
        new(1, 0, 0, 7),
        new(255, 0, 0, 8),
        new(255, 0, 0, 9),
        new(1, 0, 0, 10),
        new(1, 0, 0, 11),
        new(1, 0, 0, 12),
        new(1, 0, 0, 13),
        new(1, 0, 0, 14),
        new(1, 0, 0, 15),
        new(1, 0, 0, 16),
        new(1, 0, 0, 17),
        new(255, 0, 0, 18),
        new(255, 0, 0, 19),
        new(1, 0, 0, 20),
        new(1, 0, 0, 21),
        new(1, 0, 0, 22),
        new(255, 0, 0, 23),
        new(255, 0, 0, 24),
        new(1, 0, 0, 25),
        new(1, 0, 0, 26),
        new(1, 0, 0, 27),
        new(255, 0, 0, 28),
        new(255, 0, 2, 29),
        new(255, 0, 2, 30),
        new(255, 0, 2, 31),
        new(1, 0, 0, 32),
        new(255, 0, 2, 33),
    ];

    public int TerrainCount => Terrains.Length;

    public CombatTerrain GetTerrain(byte terrainId) =>
        terrainId >= 1 && terrainId <= Terrains.Length
            ? Terrains[terrainId - 1]
            : throw new ArgumentOutOfRangeException(nameof(terrainId));

    // POOLVARS.PAS, CloudTile and BodyTile; the game has one kind of cloud.
    public CombatSpecialTerrains SpecialTerrains { get; } = new(StinkingCloud: 30, Corpse: 31, AcidPool: null, Cloudkill: null);

    public int? DemoMonsterDistance => null;
}
