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
            KnownSpellDefinitions.All.Select(definition => (int)definition.Id.Value));
        var bless = KnownSpellDefinitions.All[0];
        Assert.Equal(new(1), bless.Id);
        Assert.Equal("Bless", bless.Name);
        Assert.Equal((byte)6, bless.RangeBase);
        Assert.Equal((byte)6, bless.DurationBase);
        Assert.Equal((byte)10, bless.Area);
        Assert.Equal((byte)1, bless.Effect);

        var spell107 = KnownSpellDefinitions.All[^1];
        Assert.Equal(new(107), spell107.Id);
        Assert.Equal("Burning Hands", spell107.Name);
        Assert.Equal((byte)0, spell107.Level);
        Assert.Equal((byte)2, spell107.CastClass);
    }
}
