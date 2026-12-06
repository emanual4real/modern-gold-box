using ChampionsOfKrynn.Presentation.Exploration;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class WallSymbolResolverTests
{
    [Theory]
    [InlineData(1, 0, -1, 0)]
    [InlineData(45, 0, -1, 44)]
    [InlineData(46, 0, 0, 0)]
    [InlineData(115, 0, 0, 69)]
    [InlineData(45, 1, 0, 69)]
    [InlineData(46, 1, 1, 0)]
    public void ResolvesSourceSymbolRanges(
        int source,
        int slot,
        int expectedSet,
        int expectedFrame)
    {
        Assert.True(WallSymbolResolver.TryResolve(
            (byte)source,
            slot,
            out var symbolSet,
            out var frame));
        Assert.Equal(expectedSet, symbolSet);
        Assert.Equal(expectedFrame, frame);
    }
}
