using ChampionsOfKrynn.Core.Exploration;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ExplorationAreaPolicyTests
{
    [Fact]
    public void UnlockedAreaAlwaysAllowsAutomap()
    {
        Assert.True(
            ExplorationAreaPolicy.CanToggleAutomap(
                areaLocked: false,
                "anything",
                "different"));
    }

    [Fact]
    public void LockedAreaRequiresExactOrdinalArgument()
    {
        Assert.True(
            ExplorationAreaPolicy.CanToggleAutomap(
                areaLocked: true,
                "key",
                "key"));
        Assert.False(
            ExplorationAreaPolicy.CanToggleAutomap(
                areaLocked: true,
                "Key",
                "key"));
    }
}
