using Krynn.Core.Knights;

namespace Krynn.Core.Tests;

public sealed class KnightRulesTests
{
    [Theory]
    [InlineData(0, "")]
    [InlineData(1, " of the Crown")]
    [InlineData(2, " of the Sword")]
    [InlineData(3, " of the Rose")]
    [InlineData(4, "")]
    public void TitleFollowsTheOrder(byte order, string title)
        => Assert.Equal(title, KnightRules.Title(order));

    [Fact]
    public void OrdersHaveTheirProgressionRows()
    {
        Assert.Null(KnightRules.SubOrderIndex(0));
        Assert.Equal((byte)3, KnightRules.SubOrderIndex(1));
        Assert.Equal((byte)4, KnightRules.SubOrderIndex(2));
        Assert.Equal((byte)5, KnightRules.SubOrderIndex(3));
        Assert.Null(KnightRules.SubOrderIndex(4));
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(2, (byte)4)]
    [InlineData(3, (byte)5)]
    [InlineData(0, (byte)5)]
    public void OnlySwordAndRoseKnightsCastClericSpells(byte order, byte? row)
        => Assert.Equal(row, KnightRules.SpellProgressionRow(order));

    [Theory]
    [InlineData(1, 3, 4)]
    [InlineData(2, 4, 5)]
    public void PetitionNeedsALevelAndAnExperienceRow(byte order, int level, int row)
    {
        Assert.Equal(level, KnightRules.PetitionMinimumLevel(order));
        Assert.Equal(row, KnightRules.PromotionExperienceRow(order));
    }

    [Fact]
    public void PromotionChecksEveryAbilityMinimum()
    {
        Assert.True(KnightRules.MeetsPromotionRequirements(1, [12, 9, 13, 9, 10, 3]));
        Assert.False(KnightRules.MeetsPromotionRequirements(1, [12, 9, 13, 9, 10, 2]));
        Assert.True(KnightRules.MeetsPromotionRequirements(2, [15, 10, 13, 12, 15, 3]));
        Assert.False(KnightRules.MeetsPromotionRequirements(2, [14, 10, 13, 12, 15, 3]));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 20)]
    [InlineData(2, 40)]
    [InlineData(3, 80)]
    public void LeadershipStartsFromTheOrder(byte order, int value)
        => Assert.Equal(value, KnightRules.LeadershipBase(order));
}
