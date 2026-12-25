using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class ViewColorRulesTests
{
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
