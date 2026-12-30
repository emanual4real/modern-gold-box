using ModernGoldBox.Formats;
using PoolOfRadiance.Formats.Maps;

namespace PoolOfRadiance.Formats.Tests;

/// <summary>The exits of the area scripts.</summary>
public sealed class PoolAreaExitsTests
{
    [Theory]
    // ECL3 block 0, $993A: New Phlan's west gate, and nothing inside the map.
    [InlineData(0, 0, 4, MapFacing.West, true)]
    [InlineData(0, 1, 4, MapFacing.West, false)]
    // ECL4 block 2, $996D: the textile house's south edge stays.
    [InlineData(2, 4, 15, MapFacing.South, false)]
    [InlineData(2, 0, 4, MapFacing.West, true)]
    // ECL1 block 24, $99A8: the temple of Bane leaves only east.
    [InlineData(24, 15, 4, MapFacing.East, true)]
    [InlineData(24, 0, 4, MapFacing.West, false)]
    // The exits the area notes give for the ruined castle and the tower.
    [InlineData(16, 8, 15, MapFacing.South, true)]
    [InlineData(7, 5, 7, MapFacing.West, true)]
    public void ASideLeadsToAnotherArea(byte mapId, int x, int y, MapFacing facing, bool exit) =>
        Assert.Equal(exit, PoolAreaExits.Contains(mapId, x, y, facing));
}
