using ModernGoldBox.Engine.Magic;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class KnownSpellNamesTests
{
    [Theory]
    [InlineData(3, "Cure Light Wounds")]
    [InlineData(107, "Burning Hands")]
    public void ReturnsEstablishedSpellName(byte id, string expected)
    {
        Assert.Equal(expected, KnownSpellNames.Get(SpellId.FromChampions(id)));
    }

    [Fact]
    public void ReturnsNullForUnnamedSpell()
    {
        Assert.Null(KnownSpellNames.Get(new(SpellKind.Spell57)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(108)]
    public void ReturnsNullForInvalidSpellId(byte id)
    {
        Assert.Null(KnownSpellNames.Get(SpellId.FromChampions(id)));
    }
}
