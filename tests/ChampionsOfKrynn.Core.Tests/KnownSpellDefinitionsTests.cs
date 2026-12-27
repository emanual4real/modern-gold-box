using Krynn.Core.Spells;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class KnownSpellDefinitionsTests
{
    [Fact]
    public void DefinesEveryOriginalSpellIdOnce()
    {
        Assert.Equal(107, KnownSpellDefinitions.All.Count);
        Assert.Equal(
            Enumerable.Range(1, 107),
            KnownSpellDefinitions.All.Select(definition => (int)definition.Id.ChampionsNumber));
        var bless = KnownSpellDefinitions.All[0];
        Assert.Equal(new(SpellKind.BlessCleric), bless.Id);
        Assert.Equal("Bless", bless.Name);
        Assert.Equal((byte)6, bless.RangeBase);
        Assert.Equal((byte)6, bless.DurationBase);
        Assert.Equal((byte)10, bless.Area);
        Assert.Equal(EffectId.FromChampions(1).Kind, bless.Effect);

        var spell107 = KnownSpellDefinitions.All[^1];
        Assert.Equal(new(KrynnSpells.BurningHandsGift), spell107.Id);
        Assert.Equal("Burning Hands", spell107.Name);
        Assert.Equal((byte)0, spell107.Level);
        Assert.Equal((byte)2, spell107.CastClass);
    }
}
