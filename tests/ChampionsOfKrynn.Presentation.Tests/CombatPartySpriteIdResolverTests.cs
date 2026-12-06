using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatPartySpriteIdResolverTests
{
    [Theory]
    [InlineData(5, 1, 0, 5)]
    [InlineData(5, 1, 128, 133)]
    [InlineData(5, 2, 0, 69)]
    [InlineData(5, 2, 128, 197)]
    public void ResolvesSourceArchiveAndAnimationRanges(
        byte baseId,
        byte iconSize,
        byte frameOffset,
        byte expected)
    {
        Assert.Equal(
            expected,
            CombatPartySpriteIdResolver.Resolve(
                baseId,
                iconSize,
                frameOffset));
    }

    [Fact]
    public void RejectsInvalidIconSize()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CombatPartySpriteIdResolver.Resolve(
                5,
                3,
                0));
    }
}
