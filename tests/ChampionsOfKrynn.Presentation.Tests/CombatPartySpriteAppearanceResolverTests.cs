using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatPartySpriteAppearanceResolverTests
{
    [Fact]
    public void RecoversSourceDefaultsForUninitializedPalette()
    {
        var resolved =
            CombatPartySpriteAppearanceResolver.ResolveColors(
                new byte[6]);

        Assert.Equal(
            [0x91, 0xA2, 0xB3, 0xC4, 0xE6, 0xF7],
            resolved);
    }

    [Fact]
    public void PreservesConfiguredColors()
    {
        byte[] colors =
            [0x11, 0x22, 0x33, 0x44, 0x55, 0x66];

        Assert.Same(
            colors,
            CombatPartySpriteAppearanceResolver.ResolveColors(
                colors));
    }
}
