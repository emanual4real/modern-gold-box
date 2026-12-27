using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

public sealed class SheetDamageTextTests
{
    // viewchar.pas:282-286 (CoK), OVL19.PAS:252-258 (Pool of Radiance).
    [Theory]
    [InlineData(0, "1d8")]
    [InlineData(2, "1d8+2")]
    [InlineData(-1, "1d8-1")]
    public void TheModifierIsSignedAndLeftOutWhenZero(int modifier, string text) =>
        Assert.Equal(text, CharacterWords.Damage(1, 8, modifier));
}
