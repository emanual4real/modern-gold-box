using ChampionsOfKrynn.Presentation.Exploration;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class WallSymbolResolverTests
{
    [Theory]
    [InlineData(1, 0, 0, 0)]
    [InlineData(45, 0, 0, 44)]
    [InlineData(46, 0, 1, 0)]
    [InlineData(115, 0, 1, 69)]
    [InlineData(45, 70, 1, 69)]
    [InlineData(46, 70, 2, 0)]
    [InlineData(146, 0, 2, 30)]
    public void ResolvesSourceSymbolRanges(
        int source,
        int shift,
        int expectedSet,
        int expectedFrame)
    {
        Assert.True(WallSymbolResolver.TryResolve(
            (byte)source,
            shift,
            out var symbolSet,
            out var frame));
        Assert.Equal(expectedSet, symbolSet);
        Assert.Equal(expectedFrame, frame);
    }
}
