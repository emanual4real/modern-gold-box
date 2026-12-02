using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ShopPricingRulesTests
{
    [Theory]
    [InlineData(1, 62)]
    [InlineData(2, 125)]
    [InlineData(4, 250)]
    [InlineData(8, 500)]
    [InlineData(16, 1000)]
    [InlineData(32, 2000)]
    [InlineData(64, 4000)]
    [InlineData(128, 8000)]
    public void CalculatesEverySourcePurchasePriceLevel(
        byte priceLevel,
        ushort expected)
    {
        var item = CreateItem(value: 1_000);

        Assert.True(ShopPricingRules.TryPurchasePrice(
            item,
            priceLevel,
            out var price));
        Assert.Equal(expected, price);
    }

    [Fact]
    public void ListingUsesBaseValueForUnrecognizedPriceLevelsButPurchaseRejectsThem()
    {
        var item = CreateItem(value: 1_000);

        Assert.Equal(1_000, ShopPricingRules.ListingPrice(item, 3));
        Assert.False(ShopPricingRules.TryPurchasePrice(
            item,
            3,
            out _));
    }

    [Fact]
    public void ZeroValueBecomesOneAndDivisionCanProduceAZeroPrice()
    {
        var item = CreateItem(value: 0);

        Assert.Equal(0, ShopPricingRules.ListingPrice(item, 1));
        Assert.Equal(1, item.Value);
    }

    [Fact]
    public void PurchaseMultiplierWrapsAtWordWidth()
    {
        var item = CreateItem(value: 40_000);

        Assert.True(ShopPricingRules.TryPurchasePrice(
            item,
            32,
            out var price));
        Assert.Equal(14_464, price);
    }

    private static Item CreateItem(ushort value) =>
        new(
            new(1),
            "Shop item",
            new(1),
            new StandardItemData(0, new(0), 0))
        {
            Value = value,
        };
}
