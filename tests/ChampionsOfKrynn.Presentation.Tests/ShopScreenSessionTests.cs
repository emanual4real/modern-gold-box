using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.Shop;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ShopScreenSessionTests
{
    private const string WithMoney = "BUY VIEW TAKE POOL SHARE APPRAISE EXIT";
    private const string WithoutMoney = "BUY VIEW POOL APPRAISE EXIT";

    [Fact]
    public void MenuOffersTakeAndShareOnlyWhileThePoolHoldsMoney()
    {
        // shop.pas:ShopMainMenu, lines 222-227; the pool starts empty
        // (line 214).
        var buyer = CreateCharacter(1, steel: 40);
        var shop = CreateShop([buyer], []);

        Assert.Equal(Money.Empty, shop.Pool);
        Assert.Equal(WithoutMoney, shop.Row(24));

        shop.Press("P");

        Assert.Equal(40, shop.Pool.Steel);
        Assert.Equal(0, buyer.Money.Steel);
        Assert.Equal(WithMoney, shop.Row(24));

        shop.Press("S");

        Assert.Equal(40, buyer.Money.Steel);
        Assert.Equal(WithoutMoney, shop.Row(24));
    }

    [Theory]
    [InlineData(1, 6)]
    [InlineData(2, 12)]
    [InlineData(4, 25)]
    [InlineData(8, 50)]
    [InlineData(16, 100)]
    [InlineData(32, 200)]
    [InlineData(64, 400)]
    [InlineData(128, 800)]
    [InlineData(3, 100)]
    [InlineData(0x110, 100)]
    public void BuyRowsRightAlignTheScaledPrice(
        ushort priceLevel,
        int expectedPrice)
    {
        // shop.pas:ShopBuyItemSelection, lines 64-86: 30 columns from column 1, price right-aligned; an unnamed level keeps the
        // value. A word level above a byte names no level.
        var shop = CreateShop([CreateCharacter(1)], [Stock(1, value: 100)], priceLevel);

        shop.Press("B");

        var row = shop.Row(1);
        Assert.Equal(31, row.Length);
        Assert.EndsWith(" " + expectedPrice, row);
    }

    [Fact]
    public void ZeroValueGoodsAreListedAtOne()
    {
        // shop.pas:ShopBuyItemSelection, line 66.
        var shop = CreateShop([CreateCharacter(1)], [Stock(1, value: 0)]);

        shop.Press("B");

        Assert.EndsWith(" 1", shop.Row(1));
    }

    [Fact]
    public void TheFundsShowUnderTheGoods()
    {
        // DKK shop.pas:24-33 (user decision SH-5).
        var shop = CreateShop([CreateCharacter(1, steel: 40)], [Stock(1, value: 10)]);

        shop.Press("B");

        Assert.Equal(ShopLayer.Window, shop.Layer);
        Assert.Contains("PERSONAL FUNDS:        40", shop.Row(20));
        Assert.Contains("POOLED FUNDS:           0", shop.Row(21));
    }

    [Fact]
    public void BuyingCopiesTheItemChargesSteelAndAnnouncesIt()
    {
        // shop.pas:ShopBuyMenu, lines 165-176.
        var buyer = CreateCharacter(1, steel: 100);
        var shop = CreateShop([buyer], [Stock(1, value: 30)]);

        shop.Press("B\r");

        Assert.Equal(70, buyer.Money.Steel);
        Assert.Single(buyer.Inventory);
        Assert.StartsWith("BUYER 1 BUYS A", shop.Row(24));
    }

    [Theory]
    [InlineData(0, 0.5)]
    [InlineData(3, 0.5)]
    [InlineData(5, 0.5)]
    [InlineData(6, 0.6)]
    [InlineData(10, 1.0)]
    public void BottomLineMessageClearsAfterTheGameSpeedPause(
        byte gameDelay,
        double seconds)
    {
        // charhlp.pas:PrintBottomLine, lines 965-971, with
        // textrend.pas:PauseOnly, line 516: Delay(gameDelay * 100),
        // floored at the port's half-second minimum display time.
        var shop = new ShopScreenSession(
            new Party([CreateCharacter(1)]), [Stock(1, value: 30)], 16, Catalog(), new FixedRandom(1), gameDelay);
        shop.Press("B\r");

        shop.Advance(seconds * 1000 - 1);
        Assert.StartsWith("NOT ENOUGH MONEY.", shop.Row(24));
        shop.Advance(1);

        Assert.DoesNotContain("NOT ENOUGH", shop.Row(24));
    }

    [Fact]
    public void BuyingAStackDropsTheArticle()
    {
        // shop.pas:ShopBuyMenu, lines 171-174: quantity > 0.
        var item = Stock(1, value: 1, quantity: 20);
        var shop = CreateShop([CreateCharacter(1, steel: 100)], [item]);

        shop.Press("B\r");

        Assert.StartsWith("BUYER 1 BUYS", shop.Row(24));
        Assert.DoesNotContain("BUYS A", shop.Row(24));
    }

    [Fact]
    public void BuyingPaysFromThePoolWhenTheBuyerIsShort()
    {
        // DKK shop.pas:139-141 (user decision SH-3).
        var first = CreateCharacter(1, steel: 50);
        var second = CreateCharacter(2, steel: 10);
        var shop = CreateShop([first, second], [Stock(1, value: 30)]);
        shop.Press("P");
        first.Money = Money.Empty;
        shop.Down();

        shop.Press("B\r");

        Assert.Equal(30, shop.Pool.Steel);
        Assert.Single(second.Inventory);
    }

    [Fact]
    public void BuyingWithoutMoneyIsRefused()
    {
        var buyer = CreateCharacter(1, steel: 1);
        var shop = CreateShop([buyer], [Stock(1, value: 30)]);

        shop.Press("B\r");

        Assert.StartsWith("NOT ENOUGH MONEY.", shop.Row(24));
        Assert.Empty(buyer.Inventory);
    }

    [Fact]
    public void BuyListStartsAtTheFirstItemOnEachVisitAndEmptyStockReturns()
    {
        // shop.pas:ShopBuyMenu, lines 144-145; MenuVertical returns at
        // once for an empty list.
        var buyer = CreateCharacter(1, steel: 100);
        var shop = CreateShop([buyer], [Stock(1, value: 10), Stock(2, value: 20)]);
        shop.Press("B");
        shop.Down();
        shop.Press("\r");
        shop.Wait();
        shop.Press("E");

        shop.Press("B\r");

        // The second item (20), then the first (10) again.
        Assert.Equal(70, buyer.Money.Steel);

        var empty = CreateShop([CreateCharacter(1)], []);
        empty.Press("B");
        Assert.Equal(WithoutMoney, empty.Row(24));
    }

    [Fact]
    public void UpAndDownSelectThePreviousAndNextCharacterWrapping()
    {
        // viewchar.pas:SelectPrevNextChar, lines 1093-1106: Up from the
        // first goes to the last; Down from the last goes to the first.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var shop = CreateShop([first, second], []);

        shop.Up();
        Assert.Same(second, shop.CurrentCharacter);
        shop.Down();
        Assert.Same(first, shop.CurrentCharacter);
    }

    [Fact]
    public void AClickOnARosterMemberSelectsThatMember()
    {
        // menucore.pas:232-263 (DKK HandlePartyClick); the roster is at column 17.
        var shop = CreateShop([CreateCharacter(1), CreateCharacter(2)], []);
        shop.Canvas();

        shop.PressClick(ShopScreenSession.PanelLeft + 1, ShopScreenSession.PanelTop + 1);

        Assert.Same(shop.Party.Members[1], shop.CurrentCharacter);
    }

    [Fact]
    public void TakeListsPooledCoinsAndTakesTheTypedAmount()
    {
        // money.pas:TakeMoneyMenu, lines 481-518.
        var buyer = CreateCharacter(1, steel: 40);
        var shop = CreateShop([buyer], []);
        shop.Press("PT");

        Assert.Equal(ShopLayer.Window, shop.Layer);
        Assert.Contains("STEEL 40", shop.Row(2));

        shop.Press("\r15\r");

        Assert.Equal(15, buyer.Money.Steel);
        Assert.Equal(25, shop.Pool.Steel);
    }

    [Fact]
    public void LeavingWithPooledMoneyAsksFirst()
    {
        // shop.pas:ShopMainMenu, lines 241-256, with DKK's notice (user decision).
        var shop = CreateShop([CreateCharacter(1, steel: 5)], []);
        shop.Press("PE");

        Assert.Contains("AS YOU LEAVE A MAN SAYS,", shop.Row(17));
        Assert.Equal("YES NO", shop.Row(24));

        shop.Press("Y");
        Assert.False(shop.ExitRequested);
        Assert.Equal(WithMoney, shop.Row(24));

        shop.Press("EN");
        Assert.True(shop.ExitRequested);
        Assert.Equal(5, shop.Pool.Steel);
    }

    [Fact]
    public void LeavingWithAnEmptyPoolDoesNotAsk()
    {
        var shop = CreateShop([CreateCharacter(1)], []);

        shop.Press("E");

        Assert.True(shop.ExitRequested);
    }

    [Fact]
    public void EscapeOnTheMainMenuLeaves()
    {
        // DKK shop.pas:196-198 (user decision SH-8).
        var shop = CreateShop([CreateCharacter(1)], []);

        shop.Press($"{ShopKeys.Escape}");

        Assert.True(shop.ExitRequested);
    }

    [Fact]
    public void AppraiseWithoutGemsOrJewelryReports()
    {
        // money.pas:AppraiseMenu, lines 769-773.
        var shop = CreateShop([CreateCharacter(1)], []);

        shop.Press("A");

        Assert.StartsWith("NO GEMS OR JEWELRY", shop.Row(24));
        shop.Wait();
        Assert.Equal(WithoutMoney, shop.Row(24));
    }

    [Fact]
    public void AppraiseShowsTheValueThenSells()
    {
        // money.pas:AppraiseMenu, lines 777-829: roll 1 values a gem at 5 steel; DKK's labels (user decision M-3).
        var buyer = CreateCharacter(1);
        buyer.Money = Money.Empty with { Gems = 2 };
        var shop = CreateShop([buyer], []);
        shop.Press("A");

        Assert.Equal(" GEMS : 2", shop.Row(9));
        Assert.Equal(" JEWELRY : 0", shop.Row(10));

        shop.Press("G");

        Assert.Contains("THE GEM IS VALUED AT 5 STEEL.", shop.Row(12));
        Assert.Equal("SELL KEEP", shop.Row(24));

        // Escape is not Keep, so the gem is sold.
        shop.Press($"{ShopKeys.Escape}");

        Assert.Equal(1, buyer.Money.Gems);
        Assert.Equal(5, buyer.Money.Steel);
        Assert.Equal(" GEMS : 1", shop.Row(9));
    }

    [Fact]
    public void ViewOpensTheCurrentCharacterSheetAndItsExitReturnsToTheMenu()
    {
        // viewchar.pas:ViewCharMenu, lines 340 and 366: the loop ends on
        // the 'E' hotkey without Enter.
        var member = CreateCharacter(1);
        var shop = CreateShop([member], []);

        shop.Press("V");

        Assert.Equal(ShopLayer.View, shop.Layer);
        Assert.Same(member, shop.CharacterView?.Character);

        shop.Press("E");

        Assert.Null(shop.CharacterView);
        Assert.Equal(WithoutMoney, shop.Row(24));
    }

    private static ShopScreenSession CreateShop(
        IReadOnlyList<Character> members,
        IReadOnlyList<Item> stock,
        ushort priceLevel = 16,
        IRandom? random = null) =>
        CreateShop(new Party(members), stock, priceLevel, random);

    private static ShopScreenSession CreateShop(
        Party party,
        IReadOnlyList<Item> stock,
        ushort priceLevel = 16,
        IRandom? random = null) =>
        new(
            party,
            stock,
            priceLevel,
            Catalog(),
            random ?? new FixedRandom(1));

    private static BaseItemCatalog Catalog() =>
        new(
        [
            new(
                new(1),
                new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xff, 0)),
        ]);

    private static Character CreateCharacter(
        int id,
        long steel = 0)
    {
        var character = new Character(
            new(
                new(id),
                $"Buyer {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.Abilities[Ability.Strength] = new(18, 18);
        character.Money = Money.Empty with { Steel = steel };
        character.Runtime.Encumbrance = checked((ushort)steel);
        return character;
    }

    private static Item Stock(int id, ushort value, byte quantity = 0) =>
        new(
            new(id),
            "Stock",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Value = value,
            Quantity = quantity,
        };

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
