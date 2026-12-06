using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class DispelMagicRulesTests
{
    [Theory]
    [InlineData(1, 15, 22)]
    [InlineData(10, 10, 50)]
    [InlineData(11, 10, 55)]
    [InlineData(60, 1, 89)]
    public void ChanceFollowsSourceByteArithmetic(
        int casterLevel,
        int effectLevel,
        int expected)
    {
        Assert.Equal(
            expected,
            DispelMagicRules.Chance(
                casterLevel,
                effectLevel));
    }

    [Fact]
    public void SuccessIncludesThreshold()
    {
        Assert.True(
            DispelMagicRules.RollsSuccess(
                10,
                10,
                50));
        Assert.False(
            DispelMagicRules.RollsSuccess(
                10,
                10,
                51));
    }
}
