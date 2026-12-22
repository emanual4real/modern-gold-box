using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class PathingRulesTests
{
    [Fact]
    public void SignOfGivesMinusOneZeroOne()
    {
        Assert.Equal([-1, 0, 1], new[] { PathingRules.SignOf(-9), PathingRules.SignOf(0), PathingRules.SignOf(4) });
    }

    [Fact]
    public void TargetOnStartOrNextCellAlwaysCounts()
    {
        Assert.True(PathingRules.IsDirToward(5, 5, 5, 5, 2));
        Assert.True(PathingRules.IsDirToward(5, 5, 6, 5, 2));
    }

    [Fact]
    public void NorthConeAcceptsCellsAheadAndRejectsBehind()
    {
        Assert.True(PathingRules.IsDirToward(10, 10, 10, 3, 0));
        Assert.True(PathingRules.IsDirToward(10, 10, 12, 5, 0));
        Assert.False(PathingRules.IsDirToward(10, 10, 10, 15, 0));
        Assert.False(PathingRules.IsDirToward(10, 10, 20, 10, 0));
    }

    [Fact]
    public void EastConeAcceptsEastward()
    {
        Assert.True(PathingRules.IsDirToward(10, 10, 20, 12, 2));
        Assert.False(PathingRules.IsDirToward(10, 10, 2, 10, 2));
    }

    [Fact]
    public void AnyDirectionAlwaysCountsOnTheArena()
    {
        Assert.True(PathingRules.IsDirToward(0, 0, 49, 24, 255));
        Assert.True(PathingRules.IsDirToward(0, 0, 49, 24, 8));
    }

    [Fact]
    public void OffArenaOrUnmatchedDirectionIsFalse()
    {
        Assert.False(PathingRules.IsDirToward(-1, 0, 3, 3, 255));
        Assert.False(PathingRules.IsDirToward(0, 0, 50, 3, 255));
        Assert.False(PathingRules.IsDirToward(0, 0, 3, 25, 255));
        Assert.False(PathingRules.IsDirToward(5, 5, 9, 9, 100));
    }

    [Theory]
    [InlineData(0x08, 0, 8)]
    [InlineData(0x41, 0, 7)]
    [InlineData(0xE8, 15, 7)]
    [InlineData(0x77, 15, 7)]
    public void HorizonColors(int selector, int upper, int lower)
    {
        Assert.Equal(upper, ViewColorRules.HorizonUpperColor((byte)selector));
        Assert.Equal(lower, ViewColorRules.HorizonLowerColor((byte)selector));
    }

    [Theory]
    [InlineData(0x0B, 8)]
    [InlineData(0x09, 6)]
    [InlineData(0xDB, 6)]
    [InlineData(0x06, 1)]
    [InlineData(0x55, 6)]
    public void WallColors(int selector, int color) => Assert.Equal(color, ViewColorRules.WallColor((byte)selector));

    [Fact]
    public void Valid3DCoordsIsTheSixteenSquare()
    {
        Assert.True(ViewColorRules.Valid3DCoords(0, 15));
        Assert.False(ViewColorRules.Valid3DCoords(16, 0));
        Assert.False(ViewColorRules.Valid3DCoords(0, -1));
    }
}
