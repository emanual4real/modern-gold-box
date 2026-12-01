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
        Assert.Equal(new SpellDefinition(new(1), 1, 0, "Bless"), KnownSpellDefinitions.All[0]);
        Assert.Equal(new SpellDefinition(new(107), 0, 2, "Burning Hands"), KnownSpellDefinitions.All[^1]);
    }
}
