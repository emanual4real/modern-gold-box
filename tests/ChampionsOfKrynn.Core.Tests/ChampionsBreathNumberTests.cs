using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ChampionsBreathNumberTests
{
    // CoK magic.pas:2737-2740 registers breaths under 6, 83 and 84, which DKK uses for other effects.
    [Theory]
    [InlineData(6, EffectKind.ColdBreath)]
    [InlineData(83, EffectKind.ShortColdBreath)]
    [InlineData(84, EffectKind.PoisonBreath)]
    public void AMonsterBreathHasItsOwnNumber(byte number, EffectKind expected)
    {
        Assert.Equal(expected, ChampionsMagicIds.ToEffectKind(number));
        Assert.Equal(number, ChampionsMagicIds.EffectNumber(expected));
    }

    // Entangle is DKK's effect (MG-1); CoK saves and condition lists know it by the port's number 125.
    [Fact]
    public void EntangledKeepsItsOwnNumber() =>
        Assert.Equal((byte)125, ChampionsMagicIds.EffectNumber(EffectKind.Entangled));
}
