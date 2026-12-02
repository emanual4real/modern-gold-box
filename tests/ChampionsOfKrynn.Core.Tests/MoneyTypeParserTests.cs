using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class MoneyTypeParserTests
{
    [Theory]
    [InlineData("   Gems 9", CoinType.Gems, "Gems ")]
    [InlineData("Platinum 2", CoinType.Platinum, "platinum ")]
    [InlineData("Bronze 3", CoinType.Bronze, "bronze ")]
    [InlineData("Silver 4", CoinType.Silver, "silver ")]
    [InlineData("Si 4", CoinType.Silver, "silver ")]
    [InlineData("Steel 5", CoinType.Steel, "steel ")]
    [InlineData("S 5", CoinType.Steel, "steel ")]
    [InlineData("Copper 6", CoinType.Copper, "Copper ")]
    [InlineData("Jewelry 7", CoinType.Jewelry, "Jewelry ")]
    public void ParsesPascalMoneyMenuEntries(
        string text,
        CoinType expectedType,
        string expectedName)
    {
        Assert.True(
            MoneyTypeParser.TryParse(
                text,
                out var type,
                out var name));
        Assert.Equal(expectedType, type);
        Assert.Equal(expectedName, name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Unknown")]
    [InlineData("gems")]
    public void RejectsUnsupportedInputExplicitly(string text)
    {
        Assert.False(
            MoneyTypeParser.TryParse(
                text,
                out _,
                out var name));
        Assert.Empty(name);
    }
}
