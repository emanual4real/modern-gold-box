using ModernGoldBox.Core.Combat;
using Xunit;

namespace ModernGoldBox.Core.Tests;

/// <summary>The shared arena (types.pas:TArena, the same 50 by 25 cells in CoK and DKK), read through a test policy.</summary>
public sealed class CombatArenaGridTests
{
    private sealed class TestPolicy : ICombatPolicy
    {
        public int? DemoMonsterDistance => null;

        public int TerrainCount => 3;

        public CombatTerrain GetTerrain(byte terrainId) => terrainId switch
        {
            1 => new CombatTerrain(1, 1, 0, 10),
            2 => new CombatTerrain(CombatTerrain.Impassable, 1, 2, 11),
            3 => new CombatTerrain(1, 1, 0, 12),
            _ => throw new ArgumentOutOfRangeException(nameof(terrainId)),
        };

        public CombatSpecialTerrains SpecialTerrains { get; } = new(StinkingCloud: 3, Corpse: 2, AcidPool: null, Cloudkill: null);
    }

    [Fact]
    public void AFilledArenaHoldsTheFillEverywhere()
    {
        var grid = new CombatArenaGrid(new TestPolicy(), 1);
        Assert.All(grid.ToByteArray(), id => Assert.Equal(1, id));
        Assert.Equal(1250, grid.ToByteArray().Length);
    }

    [Fact]
    public void CellsAreRowByRow()
    {
        var cells = new byte[CombatArenaGrid.CellCount];
        Array.Fill(cells, (byte)1);
        cells[(3 * CombatArenaGrid.Width) + 7] = 2;
        var grid = new CombatArenaGrid(new TestPolicy(), cells);
        Assert.Equal(2, grid.TerrainId(7, 3));
        Assert.Equal(1, grid.TerrainId(3, 7));
    }

    [Fact]
    public void AnImpassableCellHasNoMovementCost()
    {
        var grid = new CombatArenaGrid(new TestPolicy(), 1);
        grid.SetTerrain(4, 4, 2);
        Assert.Null(grid.MovementCost(4, 4));
        Assert.Equal(1, grid.MovementCost(5, 4));
        Assert.Equal(2, grid.Terrain(4, 4).Blocking);
    }

    [Fact]
    public void TheStinkingCloudIsTheGamesNumber()
    {
        var grid = new CombatArenaGrid(new TestPolicy(), 1);
        grid.SetTerrain(0, 0, 3);
        Assert.True(grid.IsStinkingCloud(0, 0));
        Assert.False(grid.IsStinkingCloud(1, 0));
    }

    [Fact]
    public void SettingAnUnknownTerrainOrAnOffArenaCellThrows()
    {
        var grid = new CombatArenaGrid(new TestPolicy(), 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.SetTerrain(0, 0, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.TerrainId(50, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.TerrainId(0, -1));
    }

    [Fact]
    public void BlankCellsAreAcceptedUntilRead()
    {
        // DKK builds blank arenas of terrain 0 before its builders fill them.
        var grid = new CombatArenaGrid(new TestPolicy(), new byte[CombatArenaGrid.CellCount]);
        Assert.Equal(0, grid.TerrainId(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.Terrain(0, 0));
    }
}
