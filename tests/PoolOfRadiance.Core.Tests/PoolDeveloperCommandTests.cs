using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Developer;

namespace PoolOfRadiance.Core.Tests;

// The developer console is a port-only testing aid; these cover what Pool of Radiance supplies to it.
public sealed class PoolDeveloperCommandTests
{
    private sealed class Game : IPoolDeveloperContext
    {
        public PoolCharacter Member { get; } = new() { Name = "Brom", Race = Race.Human };

        public IReadOnlyList<PoolCharacter> Party => [Member];

        public BaseItemTable BaseItems => throw new NotSupportedException("No item is used.");

        public IReadOnlyList<Item> Templates => [];

        public void PutAway(PoolCharacter member, Item item) { }

        public void EndEffect(PoolCharacter member, Effect effect) => member.Effects.Remove(effect);
    }

    private readonly Game game = new();

    private bool Run(string line) => new PoolDeveloperCommandExecutor(game).Execute(line).Succeeded;

    [Fact]
    public void AnAbilityOutsideThePlayersRangeIsRefused()
    {
        Assert.False(Run("set 1 con 19"));
        Assert.Equal(0, game.Member.Score(Ability.Constitution));
    }

    [Fact]
    public void ASpellIsLearnedAndMemorizedByName()
    {
        Assert.True(Run("learn brom magic missile"));
        Assert.True(Run("memorize brom magic missile"));
        Assert.True(game.Member.KnownSpells[15]);
        Assert.Equal(15, game.Member.MemorizedSpells[0].Spell);
    }

    [Fact]
    public void AnEffectIsAddedAndRemovedByItsShortcut()
    {
        Assert.True(Run("effect add 1 poison"));
        Assert.Single(game.Member.Effects);
        Assert.True(Run("effect remove 1 poison"));
        Assert.Empty(game.Member.Effects);
    }

    [Fact]
    public void AnUnknownClassIsRefused() => Assert.False(Run("set 1 level knight 2"));
}
