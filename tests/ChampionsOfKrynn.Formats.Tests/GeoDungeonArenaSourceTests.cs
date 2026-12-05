using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Maps;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class GeoDungeonArenaSourceTests
{
    [Fact]
    public void ReadsWallBarrierAndEventPlanesAtCardinalEdges()
    {
        var northEast = new byte[256];
        var southWest = new byte[256];
        var events = new byte[256];
        var barriers = new byte[256];
        var offset = 3 * 16 + 2;
        northEast[offset] = 0x23;
        southWest[offset] = 0x45;
        barriers[offset] = 0b11100100;
        events[offset] = 0x40;
        var source = new GeoDungeonArenaSource(new(
            northEast,
            southWest,
            events,
            barriers));

        Assert.Equal(2, source.GetWallType(2, 3, GridDirection.North));
        Assert.Equal(3, source.GetWallType(2, 3, GridDirection.East));
        Assert.Equal(4, source.GetWallType(2, 3, GridDirection.South));
        Assert.Equal(5, source.GetWallType(2, 3, GridDirection.West));
        Assert.Equal(0, source.GetBarrierType(2, 3, GridDirection.North));
        Assert.Equal(1, source.GetBarrierType(2, 3, GridDirection.East));
        Assert.Equal(2, source.GetBarrierType(2, 3, GridDirection.South));
        Assert.Equal(3, source.GetBarrierType(2, 3, GridDirection.West));
        Assert.Equal(0x40, source.GetMapEvent(2, 3));
    }

    [Fact]
    public void OpenWallForcesPassableBarrierLikeSource()
    {
        var source = new GeoDungeonArenaSource(new(
            new byte[256],
            new byte[256],
            new byte[256],
            new byte[256]));

        Assert.Equal(
            1,
            source.GetBarrierType(0, 0, GridDirection.North));
    }

    [Fact]
    public void RejectsNonCardinalAndOutOfBoundsQueries()
    {
        var source = new GeoDungeonArenaSource(new(
            new byte[256],
            new byte[256],
            new byte[256],
            new byte[256]));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => source.GetWallType(0, 0, GridDirection.Center));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => source.GetMapEvent(16, 0));
    }
}
