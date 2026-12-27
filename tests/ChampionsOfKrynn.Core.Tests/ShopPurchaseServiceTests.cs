using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ShopPurchaseServiceTests
{
    [Fact]
    public void BuysCopyUsingCharacterFundsBeforePoolFunds()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(150);
        var pool = MoneyRules.CoinsInSteel(500);
        var stockItem = CreateItem(7, 100);

        var result = CreateService().Buy(
            character,
            stockItem,
            pool,
            priceLevel: 16);

        Assert.Equal(ShopPurchaseOutcome.Bought, result.Outcome);
        Assert.Equal(50, MoneyRules.CoinValueInSteel(character.Money));
        Assert.Equal(500, MoneyRules.CoinValueInSteel(result.Pool));
        Assert.NotNull(result.PurchasedItem);
        Assert.NotSame(stockItem, result.PurchasedItem);
        Assert.Same(result.PurchasedItem, Assert.Single(character.Inventory));
        Assert.Equal(1, character.Runtime.ItemCount);
    }

    [Fact]
    public void PoolPaysWhatTheCharacterIsShort()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(99);

        var result = CreateService().Buy(
            character,
            CreateItem(7, 100),
            MoneyRules.CoinsInSteel(100),
            priceLevel: 16);

        Assert.Equal(ShopPurchaseOutcome.Bought, result.Outcome);
        // As in DKK (user, 2026-12-26); in the source the pool pays the whole price.
        Assert.Equal(0, MoneyRules.CoinValueInSteel(character.Money));
        Assert.Equal(99, MoneyRules.CoinValueInSteel(result.Pool));
    }

    [Fact]
    public void RefusesWhenCharacterAndPoolTogetherAreShort()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(99);
        var pool = MoneyRules.CoinsInSteel(0);

        var result = CreateService().Buy(
            character,
            CreateItem(7, 100),
            pool,
            priceLevel: 16);

        Assert.Equal(ShopPurchaseOutcome.InsufficientFunds, result.Outcome);
        Assert.Equal(99, MoneyRules.CoinValueInSteel(character.Money));
        Assert.Equal(pool, result.Pool);
        Assert.Empty(character.Inventory);
    }

    [Fact]
    public void OverloadRefusalDoesNotChargeEitherBalance()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(100);
        for (var index = 0; index < 16; index++)
        {
            character.AddItem(CreateItem(index, 0));
        }

        var pool = MoneyRules.CoinsInSteel(200);
        var result = CreateService().Buy(
            character,
            CreateItem(30, 100),
            pool,
            priceLevel: 16);

        Assert.Equal(ShopPurchaseOutcome.Overloaded, result.Outcome);
        Assert.Equal(100, MoneyRules.CoinValueInSteel(character.Money));
        Assert.Equal(pool, result.Pool);
        Assert.Equal(16, character.Inventory.Count);
    }

    [Fact]
    public void ABoughtStackJoinsAMatchingOnePastTheItemLimit()
    {
        // VC-5 (user, 2026-12-24): as DKK's shop (shop.pas:81-90 there).
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(1_000);
        for (var index = 0; index < 16; index++)
        {
            character.AddItem(CreateStack(index, index == 0 ? 5 : 0));
        }

        var result = CreateService().Buy(character, CreateStack(30, 3), Money.Empty, priceLevel: 16);

        Assert.Equal(ShopPurchaseOutcome.Bought, result.Outcome);
        Assert.Equal(16, character.Inventory.Count);
        Assert.Equal(8, result.PurchasedItem!.Quantity);
    }

    [Fact]
    public void UnsupportedPurchasePriceLevelDoesNotChargeOrAddItem()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(500);
        var result = CreateService().Buy(
            character,
            CreateItem(7, 100),
            Money.Empty,
            priceLevel: 3);

        Assert.Equal(
            ShopPurchaseOutcome.UnsupportedPriceLevel,
            result.Outcome);
        Assert.Null(result.Price);
        Assert.Equal(500, MoneyRules.CoinValueInSteel(character.Money));
        Assert.Empty(character.Inventory);
    }

    [Fact]
    public void SuccessfulCopyKeepsStockAvailableAndRecalculatesInventory()
    {
        var character = CreateCharacter();
        character.Money = MoneyRules.CoinsInSteel(62);
        var stockItem = CreateItem(1, 1_000);

        var result = CreateService().Buy(
            character,
            stockItem,
            Money.Empty,
            priceLevel: 1);

        Assert.Equal(ShopPurchaseOutcome.Bought, result.Outcome);
        Assert.Equal(0, MoneyRules.CoinValueInSteel(character.Money));
        Assert.Equal((int?)62, result.Price);
        Assert.Equal(1, result.PurchasedItem!.Id.Value);
        Assert.NotSame(stockItem, result.PurchasedItem);
        Assert.Equal(0, stockItem.Quantity);
        Assert.Single(character.Inventory);
        Assert.Equal(1, character.Runtime.ItemCount);
    }

    private static Item CreateStack(int id, int quantity) =>
        new(new(id), "Arrows", new(1), new StandardItemData(0, 0, 0))
        {
            Quantity = (byte)quantity,
            Value = 1,
        };

    private static ShopPurchaseService CreateService()
    {
        var catalog = new BaseItemCatalog([]);
        return new(
            new ItemInventoryService(
                new CharacterInventoryCalculator(catalog)),
            new EquipmentRecalculationService(catalog));
    }

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "Shop buyer",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private static Item CreateItem(int id, ushort value) =>
        new(
            new(id),
            $"Shop item {id}",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Value = value,
        };
}
