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
        int expected)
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
    public void ZeroValueBecomesOneAndNothingCostsLessThanOne()
    {
        var item = CreateItem(value: 0);

        // The source's price here is 0; DKK's smallest price is 1 (user, 2026-12-26).
        Assert.Equal(1, ShopPricingRules.ListingPrice(item, 1));
        Assert.Equal(1, item.Value);
    }

    [Fact]
    public void PurchaseMultiplierDoesNotWrap()
    {
        var item = CreateItem(value: 40_000);

        Assert.True(ShopPricingRules.TryPurchasePrice(
            item,
            32,
            out var price));
        Assert.Equal(80_000, price);
    }

    // A stack's value is for 20, as the source sells it (viewchar.pas:836-846; user, 2026-12-26).
    [Theory]
    [InlineData(20, 100)]
    [InlineData(40, 200)]
    [InlineData(5, 25)]
    [InlineData(1, 100)]
    public void AStackCostsItsValuePerTwenty(byte quantity, int expected) =>
        Assert.Equal(expected, ShopPricingRules.ListingPrice(CreateItem(value: 100, quantity), 16));

    private static Item CreateItem(ushort value, byte quantity = 0) =>
        new(
            new(1),
            "Shop item",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Value = value,
            Quantity = quantity,
        };
}
