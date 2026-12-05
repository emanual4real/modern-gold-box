using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class WildernessArenaGenerator
{
    private readonly IRandom random;

    public WildernessArenaGenerator(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public CombatArenaState Generate(byte terrainType)
    {
        var arena = new CombatArenaState(23);
        var terrainClass =
            SourceWildernessTerrainCatalog.Get(terrainType);
        PlaceRiver(arena, terrainClass);
        PlaceTrees(arena, terrainClass);
        ScatterFeatures(arena, terrainClass);
        return arena;
    }

    public void PlaceRiver(
        CombatArenaState arena,
        byte terrainClass)
    {
        ArgumentNullException.ThrowIfNull(arena);
        var threshold = 0;
        if ((terrainClass & 0x20) != 0)
        {
            threshold = 35;
        }
        if ((terrainClass & 0x10) != 0)
        {
            threshold = 75;
        }
        if (Roll(1, 100) > threshold)
        {
            return;
        }

        var column = 34 - Roll(5, 4);
        while ((column + 2) % 7 != 0)
        {
            column--;
        }

        for (var row = 0; row <= CombatPosition.MaximumY; row++)
        {
            if (column > CombatPosition.MaximumX)
            {
                continue;
            }

            arena.SetTerrainId(
                new(column, row),
                checked((byte)(Roll(1, 2) + 59)));
            if (column < CombatPosition.MaximumX)
            {
                arena.SetTerrainId(
                    new(column + 1, row),
                    checked((byte)(Roll(1, 2) + 61)));
            }
            if (Roll(1, 20) == 1)
            {
                PlotFord(arena, row, column);
            }
            column++;
        }
    }

    public void PlaceTrees(
        CombatArenaState arena,
        byte terrainClass)
    {
        ArgumentNullException.ThrowIfNull(arena);
        if ((terrainClass & 0x80) != 0)
        {
            return;
        }

        var density = 10;
        if ((terrainClass & 0x02) != 0)
        {
            density -= 5;
        }
        if ((terrainClass & 0x04) != 0)
        {
            density -= 2;
        }
        if ((terrainClass & 0x40) != 0)
        {
            density += 5;
        }
        if ((terrainClass & 0x08) != 0)
        {
            density += 10;
        }
        if (density < 0)
        {
            density = 1;
        }

        for (var column = 0; column <= CombatPosition.MaximumX; column++)
        {
            for (var row = 1; row <= CombatPosition.MaximumY; row++)
            {
                if (IsGrass(arena, column, row) &&
                    IsGrass(arena, column, row - 1) &&
                    density >= Roll(1, 100))
                {
                    if (density >= Roll(1, 100))
                    {
                        arena.SetTerrainId(
                            new(column, row),
                            checked((byte)(Roll(1, 2) + 41)));
                    }
                    else
                    {
                        arena.SetTerrainId(
                            new(column, row - 1),
                            checked((byte)(Roll(1, 6) + 31)));
                        arena.SetTerrainId(
                            new(column, row),
                            checked((byte)(Roll(1, 4) + 37)));
                    }
                }
            }
        }
    }

    public void ScatterFeatures(
        CombatArenaState arena,
        byte terrainClass)
    {
        ArgumentNullException.ThrowIfNull(arena);
        var featureWeight = 50;
        if ((terrainClass & 0x10) != 0)
        {
            featureWeight += 10;
        }
        if ((terrainClass & 0x20) != 0)
        {
            featureWeight += 30;
        }
        if ((terrainClass & 0x40) != 0)
        {
            featureWeight += 20;
        }
        if ((terrainClass & 0x04) != 0)
        {
            featureWeight -= 10;
        }
        if ((terrainClass & 0x02) != 0)
        {
            featureWeight -= 20;
        }
        if ((terrainClass & 0x80) != 0)
        {
            featureWeight -= 50;
        }

        var weights = featureWeight switch
        {
            >= -30 and <= 9 => (0, 0, 0, 30, 15),
            >= 10 and <= 29 => (0, 1, 5, 20, 10),
            >= 30 and <= 69 => (0, 2, 5, 10, 5),
            >= 70 and <= 89 => (10, 2, 10, 10, 1),
            >= 90 and <= 110 => (15, 5, 15, 10, 1),
            _ => ((int, int, int, int, int)?)null,
        };
        if (weights is null)
        {
            return;
        }

        for (var column = 0; column <= CombatPosition.MaximumX; column++)
        {
            for (var row = 0; row <= CombatPosition.MaximumY; row++)
            {
                if (IsGrass(arena, column, row))
                {
                    ScatterOneCell(
                        arena,
                        column,
                        row,
                        weights.Value);
                }
            }
        }
    }

    private void ScatterOneCell(
        CombatArenaState arena,
        int column,
        int row,
        (int First, int Second, int Third, int Fourth, int Fifth) weights)
    {
        var roll = Roll(1, 100);
        if (roll <= weights.First)
        {
            arena.SetTerrainId(
                new(column, row),
                checked((byte)(Roll(1, 2) + 57)));
        }
        else if (roll <= weights.First + weights.Second)
        {
            arena.SetTerrainId(
                new(column, row),
                checked((byte)(Roll(1, 2) + 47)));
        }
        else if (roll <=
                 weights.First + weights.Second + weights.Third)
        {
            arena.SetTerrainId(
                new(column, row),
                checked((byte)(Roll(1, 4) + 43)));
        }
        else if (roll <=
                 weights.First + weights.Second + weights.Third +
                 weights.Fourth)
        {
            arena.SetTerrainId(
                new(column, row),
                checked((byte)(Roll(1, 3) + 54)));
        }
        else if (roll <=
                 weights.First + weights.Second + weights.Third +
                 weights.Fourth + weights.Fifth)
        {
            arena.SetTerrainId(
                new(column, row),
                checked((byte)(Roll(1, 4) + 49)));
        }
    }

    private static void PlotFord(
        CombatArenaState arena,
        int row,
        int column)
    {
        if (column < CombatPosition.MaximumX)
        {
            arena.SetTerrainId(new(column + 1, row), 64);
        }
        if (row < CombatPosition.MaximumY &&
            column < CombatPosition.MaximumX)
        {
            arena.SetTerrainId(new(column + 1, row + 1), 65);
        }
    }

    private static bool IsGrass(
        CombatArenaState arena,
        int x,
        int y) =>
        SourceCombatTerrainCatalog
            .Get(arena.GetTerrainId(new(x, y)))
            .TileId == 22;

    private int Roll(byte count, byte sides)
    {
        var total = 0;
        for (var die = 0; die < count; die++)
        {
            total += random.Next(1, sides);
        }
        return total;
    }
}
