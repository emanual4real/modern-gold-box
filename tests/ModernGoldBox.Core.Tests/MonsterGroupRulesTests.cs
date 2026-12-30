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

    // DKK eclvm.pas:405-415: (difficulty + 1) / 4 in a byte, both 1 if either is 0, only for difficulty 1 to 5.
    [Theory]
    [InlineData(20, 1, 10, 10)]
    [InlineData(20, 4, 25, 25)]
    [InlineData(255, 5, 126, 126)]
    [InlineData(1, 1, 1, 1)]
    [InlineData(20, 0, 20, 20)]
    [InlineData(20, 6, 20, 20)]
    public void TheDifficultyScalesHitPoints(byte hitPoints, int difficulty, byte current, byte maximum) =>
        Assert.Equal((current, maximum), MonsterGroupRules.HitPoints(hitPoints, hitPoints, difficulty));
}
