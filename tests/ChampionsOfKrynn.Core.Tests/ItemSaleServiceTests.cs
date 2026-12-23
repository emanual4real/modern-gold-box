using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ItemSaleServiceTests
{
    private readonly ItemSaleService service =
        new(new ItemInventoryService(
            new CharacterInventoryCalculator(
                new BaseItemCatalog([]))));

    [Theory]
    [InlineData(1, 1000, 1, 500)]
    [InlineData(1, 1000, 40, 1000)]
    [InlineData(30, 1000, 40, 1000)]
    [InlineData(12, 1000, 40, 1000)]
    [InlineData(1, 0, 255, 0)]
    public void QuotesHalfValueAndPascalStackPrice(
        byte type,
        ushort value,
        byte quantity,
        ushort expected)
    {
        var item = CreateItem(1, type, value, quantity);

        Assert.Equal(expected, service.Quote(item));
    }

    [Fact]
    public void QuoteWrapsWordMultiplication()
    {
        var item = CreateItem(1, 1, 65535, 255);

        Assert.Equal(1625, service.Quote(item));
    }

    [Fact]
    public void SaleRemovesItemAndPaysSteelWithOverflowToPool()
    {
        var seller = CreateCharacter();
        var item = CreateItem(3, 1, 40, 1);
        seller.AddItem(item);
        var pool = Money.Empty with { Steel = 2 };
        var constrainedSale = new ItemSaleService(
            new ItemInventoryService(
                new CharacterInventoryCalculator(
                    new BaseItemCatalog([]))),
            new PartyMoneyService(_ => 5));

        var result = constrainedSale.Sell(seller, item, pool);

        Assert.True(result.Succeeded);
        Assert.Equal(5, result.Amount);
        Assert.Equal(17, result.Pool.Steel);
        Assert.Equal(5, seller.Money.Steel);
        Assert.Empty(seller.Inventory);
    }

    [Fact]
    public void MissingItemDoesNotPay()
    {
        var seller = CreateCharacter();
        var pool = Money.Empty with { Steel = 2 };

        var result = service.Sell(
            seller,
            CreateItem(3, 1, 40, 1),
            pool);

        Assert.False(result.Succeeded);
        Assert.Equal(0, result.Amount);
        Assert.Equal(pool, result.Pool);
        Assert.Equal(0, seller.Money.Steel);
    }

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "Seller",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private static Item CreateItem(
        int id,
        byte type,
        ushort value,
        byte quantity) =>
        new(
            new(id),
            $"Item {id}",
            new(type),
            new StandardItemData(0, 0, 0))
        {
            Value = value,
            Quantity = quantity,
        };
}
