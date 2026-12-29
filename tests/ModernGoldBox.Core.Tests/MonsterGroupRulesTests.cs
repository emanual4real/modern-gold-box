using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Tests;

public sealed class MonsterGroupRulesTests
{
    // eclvm.pas, EclLoadMonster: a count of 0 is 1, and nothing is added past 63 creatures.
    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(5, 0, 5)]
    [InlineData(100, 1, 62)]
    [InlineData(3, 63, 0)]
    public void AGroupIsAtLeastOneAndFitsTheRoom(int requested, int loaded, int size) =>
        Assert.Equal(size, MonsterGroupRules.Size(requested, loaded));

    [Fact]
    public void EveryCopyIsMadeFromTheLoadedMonster() =>
        Assert.Equal(["a", "a!", "a!"], MonsterGroupRules.Group("a", 3, source => source + "!"));
}
