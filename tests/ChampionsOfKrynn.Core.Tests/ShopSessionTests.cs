using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ShopSessionTests
{
    [Fact]
    public void ComposesPurchaseSaleIdentificationAndSharedMoney()
    {
        var buyer = CreateBuyer();
        buyer.Money = MoneyRules.CoinsInSteel(500);
        var session = new ShopSession(
            new Party([buyer]),
            Catalog(),
            MoneyRules.CoinsInSteel(100));
        var stock = Item(40, value: 100, unidentified: true);

        var purchase = session.Buy(
            buyer,
            stock,
            priceLevel: 16);

        Assert.Equal(
            ShopPurchaseOutcome.Bought,
            purchase.Outcome);
        Assert.Equal(1, buyer.Runtime.ItemCount);
        Assert.Equal(
            400,
            MoneyRules.CoinValueInSteel(buyer.Money));

        var identification = session.Identify(
            buyer,
            purchase.PurchasedItem!);
        Assert.True(identification.Revealed);
        Assert.Equal(
            300,
            MoneyRules.CoinValueInSteel(buyer.Money));

        Assert.Equal(
            50,
            session.Appraise(stock));
        var sale = session.Sell(
            buyer,
            purchase.PurchasedItem!);
        Assert.True(sale.Succeeded);
        Assert.Empty(buyer.Inventory);

        session.PoolMoney();
        Assert.Equal(
            450,
            MoneyRules.CoinValueInSteel(session.Pool));
        session.ShareMoney();
        Assert.Equal(
            0,
            MoneyRules.CoinValueInSteel(session.Pool));
        Assert.Equal(
            450,
            MoneyRules.CoinValueInSteel(buyer.Money));
    }

    private static BaseItemCatalog Catalog() =>
        new(
        [
            new(
                new(1),
                new(
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0xff,
                    0)),
        ]);

    private static Character CreateBuyer()
    {
        var character = new Character(
            new(
                new(1),
                "Buyer",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.Abilities[Ability.Strength] = new(18, 18);
        return character;
    }

    private static Item Item(
        int id,
        ushort value,
        bool unidentified) =>
        new(
            new(id),
            "Stock",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Value = value,
            UnidentifiedMask = unidentified ? (byte)1 : (byte)0,
        };
}
