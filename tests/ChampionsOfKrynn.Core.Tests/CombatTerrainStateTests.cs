using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;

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
        terrain.CreateStinkingCloud(owner, 1, origin);

        Assert.Equal(CombatTerrainKind.Normal,
            arena.GetTerrain(poolPosition));
        Assert.Equal(CombatTerrainKind.AcidPool,
            terrain.GetTerrain(poolPosition));

        Assert.True(terrain.ClearStinkingCloud(owner, 1));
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

        terrain.CreateStinkingCloud(
            owner,
            1,
            origin,
            [new CombatDownedBody(new(9), corpse, CombatTerrainKind.Normal)]);

        Assert.True(terrain.ClearStinkingCloud(owner, 1, [corpse]));
        Assert.Equal(CombatTerrainKind.Normal, arena.GetTerrain(corpse));
        Assert.Equal(CombatTerrainKind.Corpse, terrain.GetTerrain(corpse));
    }

    // magic.pas:1493-1498: a corpse cell saves the terrain the body entry
    // recorded when it went down (cbtmap.pas:557). Once the body has gone,
    // clearing the cloud puts that terrain back, not the corpse
    // (effhndlr.pas:1165-1173).
    [Fact]
    public void CloudOverCorpseSavesBodyTerrainAndRestoresItAfterBodyGoes()
    {
        var arena = new MutableArena();
        var terrain = new CombatTerrainState(arena);
        var owner = new CharacterId(7);
        var corpse = new CombatPosition(3, 2);
        terrain.MarkCorpse(corpse);

        var node = terrain.CreateStinkingCloud(
            owner,
            1,
            new(2, 2),
            [new CombatDownedBody(new(9), corpse, CombatTerrainKind.Normal)]);

        Assert.Equal(CombatTerrainKind.Normal, node.UnderlyingTerrain[corpse]);
        // The body is revived (cbtmap.pas:598-611): the cell is rewritten.
        terrain.WriteCellTerrain(corpse, null);
        Assert.True(terrain.ClearStinkingCloud(owner, 1, []));
        Assert.Equal(CombatTerrainKind.Normal, terrain.GetTerrain(corpse));
    }

    // magic.pas:1494-1497 has no break: the last body entry on the cell
    // wins. A second body downed on a corpse recorded the corpse
    // (cbtmap.pas:557).
    [Fact]
    public void CloudOverCorpseTakesLastBodyEntry()
    {
        var terrain = new CombatTerrainState(new MutableArena());
        var corpse = new CombatPosition(2, 2);
        terrain.MarkCorpse(corpse);

        var node = terrain.CreateStinkingCloud(
            new(7),
            1,
            corpse,
            [
                new CombatDownedBody(new(8), corpse, CombatTerrainKind.Normal),
                new CombatDownedBody(new(9), new(5, 5), CombatTerrainKind.Normal),
                new CombatDownedBody(new(10), corpse, CombatTerrainKind.Corpse),
            ]);

        Assert.Equal(CombatTerrainKind.Corpse, node.UnderlyingTerrain[corpse]);
    }

    // magic.pas:1493-1498: a corpse cell with no body entry on it keeps
    // the corpse.
    [Fact]
    public void CloudOverCorpseWithoutBodyKeepsCorpse()
    {
        var terrain = new CombatTerrainState(new MutableArena());
        var corpse = new CombatPosition(2, 2);
        terrain.MarkCorpse(corpse);

        var node = terrain.CreateStinkingCloud(new(7), 1, corpse, []);

        Assert.Equal(CombatTerrainKind.Corpse, node.UnderlyingTerrain[corpse]);
        Assert.True(terrain.ClearStinkingCloud(new(7), 1, []));
        Assert.Equal(CombatTerrainKind.Corpse, terrain.GetTerrain(corpse));
    }

    [Fact]
    public void OwnedOverlayTracksCloudWithoutMutableArenaSupport()
    {
        var terrain = new CombatTerrainState(new ReadOnlyArena());
        var owner = new CharacterId(7);
        var position = new CombatPosition(3, 4);

        terrain.CreateStinkingCloud(owner, 1, position);

        Assert.Equal(
            CombatTerrainKind.StinkingCloud,
            terrain.GetTerrain(position));
        Assert.True(terrain.IsStinkingCloud(position));

        Assert.True(terrain.ClearStinkingCloud(owner, 1));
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
        terrain.CreateStinkingCloud(owner, 1, position);
        terrain.CreateAcidPool(owner, 0, position);

        Assert.Equal(
            CombatTerrainKind.AcidPool,
            terrain.GetTerrain(position));
        Assert.False(terrain.IsStinkingCloud(position));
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
