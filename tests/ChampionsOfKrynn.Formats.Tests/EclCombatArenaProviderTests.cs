using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclCombatArenaProviderTests
{
    [Fact]
    public void ThreeDimensionalCombatUsesLoadedGeoAndLivePartyPosition()
    {
        var map = new GeoMap(
            FillOpenWalls(),
            FillOpenWalls(),
            new byte[256],
            FillOpenBarriers());
        var mapState = new ExplorationMapState(
            map,
            8,
            8,
            MapFacing.North);
        var resources = new EclResourceState();
        resources.LoadMap(1, map);
        var provider = new EclCombatArenaProvider(
            resources,
            mapState,
            new FixedRandom(100),
            view3d: true);

        var arena = provider.Create();

        Assert.Equal(23, arena.GetTerrainId(new(21, 12)));
    }

    [Fact]
    public void OverlandCombatUsesInjectedTerrainTypeAndRandomness()
    {
        var provider = new EclCombatArenaProvider(
            new EclResourceState(),
            null,
            new FixedRandom(100),
            view3d: false,
            () => 15);

        var arena = provider.Create();

        Assert.All(
            arena.ToByteArray(),
            terrainId => Assert.Equal(23, terrainId));
    }

    [Fact]
    public void ThreeDimensionalCombatRequiresLoadedResourcesAndMapState()
    {
        var resources = new EclResourceState();
        var withoutMap = new EclCombatArenaProvider(
            resources,
            null,
            new FixedRandom(1),
            view3d: true);

        Assert.Throws<InvalidOperationException>(withoutMap.Create);

        var map = new GeoMap(
            FillOpenWalls(),
            FillOpenWalls(),
            new byte[256],
            FillOpenBarriers());
        resources.LoadMap(1, map);
        var withoutState = new EclCombatArenaProvider(
            resources,
            null,
            new FixedRandom(1),
            view3d: true);
        Assert.Throws<InvalidOperationException>(withoutState.Create);
    }

    private static byte[] FillOpenWalls()
    {
        var walls = new byte[256];
        Array.Fill(walls, (byte)0);
        return walls;
    }

    private static byte[] FillOpenBarriers()
    {
        var barriers = new byte[256];
        Array.Fill(barriers, (byte)0xFF);
        return barriers;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }
}
