using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

// chargen.pas:ModifyCharacterMenu (DKK 1044-1180).
public sealed class AbilityStepRulesTests
{
    [Theory]
    [InlineData(17, 18, 100, 0, 18, 0)]
    [InlineData(18, 18, 100, 0, 18, 1)]
    [InlineData(18, 18, 50, 50, 18, 50)]
    [InlineData(16, 16, 100, 0, 16, 0)]
    public void PastTheMaximumAFighterGainsAPercentile(
        int score, int maximum, int percentileMaximum, byte percentile, int expected, byte expectedPercentile)
    {
        Assert.Equal(expected, AbilityStepRules.Raise(score, maximum, percentileMaximum, ref percentile));
        Assert.Equal(expectedPercentile, percentile);
    }

    [Theory]
    [InlineData(18, 9, 30, 18, 29)]
    [InlineData(18, 9, 0, 17, 0)]
    [InlineData(9, 9, 0, 9, 0)]
    public void APercentileGoesDownBeforeTheScore(int score, int minimum, byte percentile, int expected, byte expectedPercentile)
    {
        Assert.Equal(expected, AbilityStepRules.Lower(score, minimum, ref percentile));
        Assert.Equal(expectedPercentile, percentile);
    }
}
