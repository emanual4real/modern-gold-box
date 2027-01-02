using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

// docs/dev/krynn/dkk/unified-ids.md: DKK's numbers are the shared numbers, and what
// only Champions of Krynn has takes the numbers above them.
public sealed class ChampionsMagicIdsTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(17, 118)] // CoK 17 is Protection From Good; DKK 17 is Restoration
    [InlineData(56, 17)] // CoK Restoration is DKK 17
    [InlineData(2, 115)]
    [InlineData(90, 125)]
    [InlineData(107, 107)]
    public void SpellsTakeTheNumbersOfTheSharedList(byte champions, byte shared) =>
        Assert.Equal(shared, (byte)ChampionsMagicIds.ToSpellKind(champions));

    // gdconsts.pas spellNames of both games, compared by name.
    [Fact]
    public void ChampionsRestorationIsDeathKnightsRestoration()
    {
        Assert.Equal(SpellKind.Restoration, ChampionsMagicIds.ToSpellKind(56));
        Assert.Equal(SpellKind.ProtectionFromGoodMage, ChampionsMagicIds.ToSpellKind(17));
    }

    // effhndlr.pas of both games: 68 is Feeblemind in CoK and 61 in DKK; 48 and
    // DKK's 70 both burn every adjacent creature; CoK's own 61 is the ring.
    [Theory]
    [InlineData(68, EffectKind.ExplodeWhenDowned)]
    [InlineData(61, EffectKind.RingOfFireResistance)]
    [InlineData(48, EffectKind.BurstAroundSelf)]
    [InlineData(40, EffectKind.ClearStinkingCloud)]
    [InlineData(93, EffectKind.HalfDamageFromWeaponClass)]
    [InlineData(1, EffectKind.Bless)]
    public void EffectsTakeTheirSharedIdentity(byte champions, EffectKind expected) =>
        Assert.Equal(expected, ChampionsMagicIds.ToEffectKind(champions));

    [Fact]
    public void NoTwoChampionsNumbersShareAnIdentity()
    {
        var spells = Enumerable.Range(1, 107).Select(n => ChampionsMagicIds.ToSpellKind((byte)n)).ToArray();
        var effects = Enumerable.Range(1, 119).Select(n => ChampionsMagicIds.ToEffectKind((byte)n))
            .Where(kind => kind != EffectKind.None).ToArray();

        Assert.Equal(spells.Length, spells.Distinct().Count());
        Assert.DoesNotContain(SpellKind.None, spells);
        Assert.Equal(effects.Length, effects.Distinct().Count());
    }

    [Fact]
    public void EveryChampionsNumberComesBackAsItself()
    {
        foreach (var number in Enumerable.Range(1, 107))
        {
            Assert.Equal((byte)number, ChampionsMagicIds.SpellNumber(ChampionsMagicIds.ToSpellKind((byte)number)));
        }
        foreach (var number in Enumerable.Range(1, 119))
        {
            var kind = ChampionsMagicIds.ToEffectKind((byte)number);
            if (kind != EffectKind.None)
            {
                Assert.Equal((byte)number, ChampionsMagicIds.EffectNumber(kind));
            }
        }
    }

    // DKK 68 drains two levels and CoK has no such effect.
    [Fact]
    public void ADeathKnightsOnlyEffectHasNoChampionsNumber() =>
        Assert.Null(ChampionsMagicIds.EffectNumber(EffectKind.DrainTwo));
}
