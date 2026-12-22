using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class EffectHandlerDispatcherTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(60)]
    [InlineData(119)]
    public void SourceHandlerIdsAreRegistered(byte id)
    {
        Assert.True(
            EffectHandlerDispatcher.CanDispatch(
                EffectId.FromChampions(id)));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(78)]
    [InlineData(83)]
    [InlineData(90)]
    [InlineData(104)]
    public void GapsInSourceTableAreNotRegistered(byte id)
    {
        Assert.False(
            EffectHandlerDispatcher.CanDispatch(
                EffectId.FromChampions(id)));
        Assert.False(
            EffectHandlerDispatcher.CanHandleRemoval(
                EffectId.FromChampions(id)));
    }

    [Fact]
    public void RegistryMatchesSourceTableCardinality()
    {
        var count = Enumerable
            .Range(0, 120)
            .Count(id =>
                EffectHandlerDispatcher.CanDispatch(
                    EffectId.FromChampions((byte)id)));

        Assert.Equal(111, count);
    }

    [Fact]
    public void EveryRegisteredRemovalIsPortableOrOuterLayerOwned()
    {
        for (var id = 0; id <= 119; id++)
        {
            var effect = EffectId.FromChampions((byte)id);
            if (!EffectHandlerDispatcher.CanDispatch(
                    effect))
            {
                continue;
            }
            Assert.True(
                EffectHandlerDispatcher.CanHandleRemoval(
                    effect) ||
                EffectHandlerDispatcher.RemovalNeedsOuterLayer(
                    effect),
                $"Effect {id} has no removal ownership.");
        }
    }
}
