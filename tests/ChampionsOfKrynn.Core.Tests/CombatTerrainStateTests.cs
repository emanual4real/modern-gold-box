using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatTerrainStateTests
{
    [Fact]
    public void AcidPoolKeepsUnderlyingTerrainAndDrainRestoresIt()
    {
        // effhndlr.pas:1522-1569 and 1767-1815 preserve and restore
        // the terrain under an acid pool.
        var arena = new MutableArena();
        var terrain = new CombatTerrainState(arena);
        var position = new CombatPosition(3, 4);
        var owner = new CharacterId(7);

        terrain.CreateAcidPool(owner, 0, position);

        Assert.Equal(CombatTerrainKind.Normal, arena.GetTerrain(position));
        Assert.Equal(CombatTerrainKind.AcidPool, terrain.GetTerrain(position));
        Assert.Equal(CombatTerrainKind.Normal,
            Assert.Single(terrain.AcidPools).UnderlyingTerrain);

        Assert.True(terrain.DrainAcidPool(owner, 0));
        Assert.Equal(CombatTerrainKind.Normal, terrain.GetTerrain(position));
        Assert.Empty(terrain.AcidPools);
    }

    [Fact]
    public void AcidPoolUnderCloudKeepsPoolWhenCloudClears()
    {
        // effhndlr.pas:1138-1205 redraws remaining acid pools after
        // clearing a stinking cloud.
        var arena = new MutableArena();
        var terrain = new CombatTerrainState(arena);
        var owner = new CharacterId(7);
        var origin = new CombatPosition(2, 2);
        var poolPosition = new CombatPosition(2, 2);

        terrain.CreateAcidPool(owner, 0, poolPosition);
        terrain.CreateCloud(owner, CombatTerrainKind.StinkingCloud, origin, 3);

        Assert.Equal(CombatTerrainKind.Normal,
            arena.GetTerrain(poolPosition));
        Assert.Equal(CombatTerrainKind.AcidPool,
            terrain.GetTerrain(poolPosition));

        Assert.True(Clear(terrain));
        Assert.Equal(CombatTerrainKind.AcidPool,
            terrain.GetTerrain(poolPosition));
        Assert.Empty(terrain.Clouds);
        Assert.Single(terrain.AcidPools);
    }

    [Fact]
    public void ClearingCloudRestoresCorpseTerrain()
    {
        // effhndlr.pas:1138-1205 restores a downed creature's corpse
        // terrain instead of the preexisting underlying terrain.
        var arena = new MutableArena();
        var terrain = new CombatTerrainState(arena);
        var owner = new CharacterId(7);
        var origin = new CombatPosition(2, 2);
        var corpse = new CombatPosition(3, 2);

        terrain.CreateCloud(owner, CombatTerrainKind.StinkingCloud, origin, 3);

        Assert.True(Clear(terrain, [corpse]));
        Assert.Equal(CombatTerrainKind.Normal, arena.GetTerrain(corpse));
        Assert.Equal(CombatTerrainKind.Corpse, terrain.GetTerrain(corpse));
    }

    // fxengine.pas (DKK) CountDownAreaEffects (MG-5): once the body has gone,
    // clearing the cloud puts the ground back, not the corpse.
    [Fact]
    public void CloudOverCorpseSavesBodyTerrainAndRestoresItAfterBodyGoes()
    {
        var arena = new MutableArena();
        var terrain = new CombatTerrainState(arena);
        var owner = new CharacterId(7);
        var corpse = new CombatPosition(3, 2);
        terrain.MarkCorpse(corpse);

        terrain.CreateCloud(owner, CombatTerrainKind.StinkingCloud, new(2, 2), 3);

        // The body is revived (cbtmap.pas:598-611): the cell is rewritten.
        terrain.WriteCellTerrain(corpse, null);
        Assert.True(Clear(terrain));
        Assert.Equal(CombatTerrainKind.Normal, terrain.GetTerrain(corpse));
    }

    // A corpse cell the cloud covered is a corpse again when it goes.
    [Fact]
    public void CloudOverCorpseWithoutBodyKeepsCorpse()
    {
        var terrain = new CombatTerrainState(new MutableArena());
        var corpse = new CombatPosition(2, 2);
        terrain.MarkCorpse(corpse);

        terrain.CreateCloud(new(7), CombatTerrainKind.StinkingCloud, corpse, 3);

        Assert.True(Clear(terrain));
        Assert.Equal(CombatTerrainKind.Corpse, terrain.GetTerrain(corpse));
    }

    [Fact]
    public void OwnedOverlayTracksCloudWithoutMutableArenaSupport()
    {
        var terrain = new CombatTerrainState(new ReadOnlyArena());
        var owner = new CharacterId(7);
        var position = new CombatPosition(3, 4);

        terrain.CreateCloud(owner, CombatTerrainKind.StinkingCloud, position, 3);

        Assert.Equal(
            CombatTerrainKind.StinkingCloud,
            terrain.GetTerrain(position));
        Assert.True(terrain.IsStinkingCloud(position));

        Assert.True(Clear(terrain));
        Assert.Equal(
            CombatTerrainKind.Normal,
            terrain.GetTerrain(position));
        Assert.False(terrain.IsStinkingCloud(position));
    }

    [Fact]
    public void OwnedAcidPoolTakesPrecedenceOverCloudOverlay()
    {
        var terrain = new CombatTerrainState(new ReadOnlyArena());
        var owner = new CharacterId(7);
        var position = new CombatPosition(3, 4);
        terrain.CreateCloud(owner, CombatTerrainKind.StinkingCloud, position, 3);
        terrain.CreateAcidPool(owner, 0, position);

        Assert.Equal(
            CombatTerrainKind.AcidPool,
            terrain.GetTerrain(position));
        Assert.False(terrain.IsStinkingCloud(position));
    }

    private static bool Clear(CombatTerrainState terrain, CombatPosition[]? corpses = null)
    {
        foreach (var cloud in terrain.Clouds)
        {
            cloud.Countdown = CombatCloud.Dispelled;
        }

        return terrain.CountDownClouds(true, corpses);
    }

    private sealed class MutableArena : ICombatArenaMap
    {
        private readonly Dictionary<CombatPosition, CombatTerrainKind> terrain = [];

        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) =>
            GetTerrain(position) == CombatTerrainKind.StinkingCloud;
        public CombatTerrainKind GetTerrain(CombatPosition position) =>
            terrain.GetValueOrDefault(position);
        public void SetTerrain(CombatPosition position, CombatTerrainKind kind) =>
            terrain[position] = kind;
    }

    private sealed class ReadOnlyArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
