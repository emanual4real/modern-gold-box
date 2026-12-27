using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Tests;

public sealed class ClassStatisticsRulesTests
{
    // CoK classcal.pas:258-305, DKK classcal.pas:217-260, PoR OVL23.PAS:104-118.
    [Fact]
    public void EachSaveIsTheLowestOfTheClassesAndTwentyWithNone()
    {
        Assert.Equal([10, 13, 11], ClassSaves.Best(3, [[10, 15, 16], [14, 13, 11]]));
        Assert.Equal([20, 20], ClassSaves.Best(2, []));
    }

    // CoK classcal.pas:234-256, DKK classcal.pas:193-215, PoR OVL23.PAS:89-99.
    [Theory]
    [InlineData(12, new int[0])]
    [InlineData(13, new[] { 1 })]
    [InlineData(15, new[] { 1, 1, 2 })]
    [InlineData(17, new[] { 1, 1, 2, 2, 3 })]
    [InlineData(18, new[] { 1, 1, 2, 2, 3, 4 })]
    public void WisdomGivesOneSlotForEachThresholdPassed(int wisdom, int[] levels) =>
        Assert.Equal(levels, WisdomSpellBonus.SpellLevels(wisdom));
}
