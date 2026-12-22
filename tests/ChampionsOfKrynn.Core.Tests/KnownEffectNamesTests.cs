using ModernGoldBox.Engine.Magic;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class KnownEffectNamesTests
{
    [Theory]
    [InlineData(1, "Bless")]
    [InlineData(27, "Fumbling")]
    [InlineData(32, "Funky--32")]
    [InlineData(55, "Poisoned")]
    [InlineData(89, "Displaced")]
    public void ReturnsVisibleCampEffectName(byte id, string expected)
    {
        Assert.Equal(expected, KnownEffectNames.Get(EffectId.FromChampions(id)));
    }

    [Fact]
    public void HidesUnknownEffect()
    {
        Assert.Null(KnownEffectNames.Get(new(EffectKind.MinusOneAttack)));
    }
}
