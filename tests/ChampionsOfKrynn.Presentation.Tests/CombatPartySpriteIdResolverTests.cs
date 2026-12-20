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

    [Theory]
    [InlineData(0, 60, true)]
    [InlineData(0, 0, false)]
    [InlineData(1, 60, false)]
    [InlineData(2, 60, false)]
    public void ACreatureMemberWithNoIconSizeUsesItsCreaturePicture(
        byte iconSize,
        byte creatureId,
        bool expected)
    {
        // saveload.pas:AddCreatureToParty, line 590: the demo's party is
        // made from creatures, whose records hold no head, body or size.
        Assert.Equal(
            expected,
            CombatPartySpriteIdResolver.UsesCreaturePicture(
                iconSize,
                creatureId));
    }
}
