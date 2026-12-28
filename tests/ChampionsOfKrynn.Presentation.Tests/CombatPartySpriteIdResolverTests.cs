using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatPartySpriteIdResolverTests
{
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
