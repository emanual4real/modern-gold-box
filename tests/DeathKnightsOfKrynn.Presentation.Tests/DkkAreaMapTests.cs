using DeathKnightsOfKrynn.Formats.Maps;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

/// <summary>DKK's area map as CoK's (user, 2027-01-01); the sides come from the maps and scripts.</summary>
public sealed class DkkAreaMapTests
{
    // Map 99's plain wall types are 4 and 5; a passable side of one is a secret door.
    [Fact]
    public void ASecretDoorStaysAWallUntilKnown()
    {
        var scene = Scene(99, wallType: 4, new ExploredCells());

        Assert.Equal(AreaMapSide.Plain, DkkAreaMap.Side(scene, 5, 5, MapFacing.North));

        scene.Explored!.RevealDoor(99, 5, 5, MapFacing.North);

        Assert.Equal(AreaMapSide.SecretDoor, DkkAreaMap.Side(scene, 5, 5, MapFacing.North));
    }

    [Fact]
    public void AnyOtherPassableWallIsADoor() =>
        Assert.Equal(AreaMapSide.Door, DkkAreaMap.Side(Scene(99, wallType: 3), 5, 5, MapFacing.North));

    [Fact]
    public void ADoorOnTheEdgeLeavesTheArea() =>
        Assert.Equal(AreaMapSide.Exit, DkkAreaMap.Side(Scene(32, wallType: 3), 5, 0, MapFacing.North));

    // ECL1 script 33: Vingaard is left at event 14 facing north and event 15 facing west, neither on the map's edge there.
    [Theory]
    [InlineData(0, 15, MapFacing.North)]
    [InlineData(15, 3, MapFacing.West)]
    public void VingaardsTwoWaysOutAreMarked(int x, int y, MapFacing facing) =>
        Assert.True(DkkAreaWalls.IsExit(33, x, y, facing));

    [Fact]
    public void StairsAreMarkedAsAnExit() =>
        Assert.Equal(AreaMapSide.Exit, DkkAreaMap.Side(Scene(97, wallType: 0), 8, 1, MapFacing.East));

    // ECL3 script 99: event 3 checks the north side and sets bit 1 of $4CDE; event 10 the south side, bit 128.
    [Theory]
    [InlineData(3, MapFacing.North, 1, true)]
    [InlineData(10, MapFacing.South, 128, true)]
    [InlineData(3, MapFacing.South, 1, false)]
    [InlineData(3, MapFacing.North, 2, false)]
    public void ASpottedSecretDoorIsKnown(int eventCode, MapFacing facing, int spotted, bool expected) =>
        Assert.Equal(expected, DkkAreaWalls.IsSpotted(99, eventCode, facing, (ushort)spotted));

    // User decision of 2027-01-01: an open arch (type 1 on map 99) is neither a wall nor a door; off the map's edge on map 32
    // (type 8) it keeps its exit mark.
    [Fact]
    public void AnOpenArchIsNeitherAWallNorADoor()
    {
        var scene = Scene(99, wallType: 1);

        Assert.Equal(AreaMapSide.Plain, DkkAreaMap.Side(scene, 5, 5, MapFacing.North));
        Assert.Equal(0, DkkAreaMap.WallType(scene, 5, 5, MapFacing.North));
        Assert.Equal(AreaMapSide.Exit, DkkAreaMap.Side(Scene(32, wallType: 8), 5, 0, MapFacing.North));
        Assert.Equal(3, DkkAreaMap.WallType(Scene(99, wallType: 3), 5, 5, MapFacing.North));
    }

    // Every cell has the one wall type on each side, passable.
    private static DkkViewScene Scene(byte mapId, byte wallType, ExploredCells? explored = null)
    {
        // Both wall planes hold the type in each nibble; every barrier pair is 1.
        var data = new byte[GeoMapCodec.SerializedLength];
        data.AsSpan(0, 2 * GeoMapCodec.PlaneLength).Fill((byte)(wallType * 0x11));
        data.AsSpan(3 * GeoMapCodec.PlaneLength).Fill(0x55);
        var map = new GeoMapCodec().Read(data);
        return new(map, 5, 5, MapFacing.North, 0, 0, 0, 0, [0, 0, 0], 0, MapId: mapId, Explored: explored);
    }
}
