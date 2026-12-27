namespace ChampionsOfKrynn.Core.Combat;

public static class SourceCombatTerrainCatalog
{
    public static CombatTerrain Get(byte terrainId)
    {
        if (terrainId is < 1 or > ChampionsCombatPolicy.CloudkillTerrainId)
        {
            throw new ArgumentOutOfRangeException(
                nameof(terrainId),
                "Combat terrain IDs are 1 through 66.");
        }

        return Definitions[terrainId - 1];
    }

    private static IReadOnlyList<CombatTerrain> Definitions { get; } =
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
        new(2, 2, 0, 34),
        new(1, 1, 0, 35),
        new(1, 1, 0, 36),
        new(1, 1, 0, 37),
        new(1, 1, 0, 38),
        new(1, 1, 0, 39),
        new(255, 1, 2, 0),
        new(255, 1, 2, 1),
        new(255, 1, 2, 2),
        new(255, 1, 2, 3),
        new(255, 1, 2, 4),
        new(255, 1, 2, 5),
        new(1, 1, 0, 6),
        new(1, 1, 0, 7),
        new(1, 1, 0, 8),
        new(1, 1, 0, 9),
        new(255, 1, 2, 10),
        new(255, 1, 2, 11),
        new(1, 1, 0, 12),
        new(1, 1, 0, 13),
        new(1, 1, 0, 14),
        new(1, 1, 0, 15),
        new(2, 1, 0, 16),
        new(2, 1, 0, 17),
        new(2, 1, 0, 18),
        new(2, 1, 0, 19),
        new(2, 1, 0, 20),
        new(2, 1, 0, 21),
        new(1, 1, 0, 22),
        new(1, 1, 0, 23),
        new(1, 1, 0, 24),
        new(1, 1, 0, 25),
        new(1, 1, 0, 26),
        new(1, 1, 0, 27),
        new(1, 1, 0, 28),
        new(4, 0, 0, 29),
        new(4, 0, 0, 30),
        new(4, 0, 0, 31),
        new(1, 1, 0, 32),
        new(1, 1, 0, 33),
        // 66: Cloudkill (decision MG-1), drawn with the stinking cloud's tile; CoK has no art of its own for it.
        new(1, 1, 0, 38),
    ];
}
