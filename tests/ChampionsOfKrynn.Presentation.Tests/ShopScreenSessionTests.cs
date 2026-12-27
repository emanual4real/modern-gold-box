using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.Shop;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ShopScreenSessionTests
{
    [Fact]
    public void MenuOffersTakeAndShareOnlyWhileThePoolHoldsMoney()
    {
        // shop.pas:ShopMainMenu, lines 222-227; the pool starts empty
        // (line 214).
        var buyer = CreateCharacter(1, steel: 40);
        var shop = CreateShop([buyer], []);

        Assert.Equal(Money.Empty, shop.Pool);
        Assert.Equal(
            ["Buy", "View", "Pool", "Appraise", "Exit"],
            shop.MenuOptions);

        Assert.True(shop.ActivateHotkey('P'));

        Assert.Equal(40, shop.Pool.Steel);
        Assert.Equal(0, buyer.Money.Steel);
        Assert.Equal(
            ["Buy", "View", "Take", "Pool", "Share", "Appraise", "Exit"],
            shop.MenuOptions);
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
    public void BuyRowsRightAlignTheScaledPriceUnderTheName(
        ushort priceLevel,
        int expectedPrice)
    {
        // shop.pas:ShopBuyItemSelection, lines 64-86: 30 columns, price
        // right-aligned, name written over the left; an unnamed level
        // keeps the value. A word level above a byte names no level.
        var item = Stock(1, value: 100);
        var shop = CreateShop(
            [CreateCharacter(1)],
            [item],
            priceLevel);

        var row = Assert.Single(shop.BuyRows);
        var name = ItemDisplayNameService.Format(item);
        var price = expectedPrice.ToString();

        Assert.Equal(ShopScreenSession.BuyRowWidth, row.Length);
        Assert.StartsWith(name, row);
        Assert.EndsWith(" " + price, row);
    }

    [Fact]
    public void ZeroValueGoodsAreListedAtOne()
    {
        // shop.pas:ShopBuyItemSelection, line 66.
        var shop = CreateShop(
            [CreateCharacter(1)],
            [Stock(1, value: 0)]);

        Assert.EndsWith(" 1", Assert.Single(shop.BuyRows));
    }

    [Fact]
    public void BuyingCopiesTheItemChargesSteelAndAnnouncesIt()
    {
        // shop.pas:ShopBuyMenu, lines 165-176.
        var buyer = CreateCharacter(1, steel: 500);
        var item = Stock(1, value: 100);
        var shop = CreateShop([buyer], [item]);

        shop.ActivateHotkey('B');
        Assert.Equal(ShopScreenMode.Buy, shop.Mode);
        shop.Activate();

        var copy = Assert.Single(buyer.Inventory);
        Assert.NotSame(item, copy);
        Assert.Equal(400, MoneyRules.CoinValueInSteel(buyer.Money));
        Assert.Equal(
            $"Buyer 1 buys a {ItemDisplayNameService.Format(item)}",
            shop.Message);
        Assert.Equal(ShopScreenMode.Buy, shop.Mode);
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
        var buyer = CreateCharacter(1, steel: 5);
        var shop = new ShopScreenSession(
            new Party([buyer]),
            [Stock(1, value: 100)],
            16,
            Catalog(),
            new FixedRandom(1),
            gameDelay);
        shop.ActivateHotkey('B');
        shop.Activate();
        Assert.Equal("Not enough Money.", shop.Message);

        shop.AdvanceMessage(seconds - 0.05);
        Assert.True(shop.ShowingMessage);
        shop.AdvanceMessage(0.051);

        Assert.False(shop.ShowingMessage);
        Assert.Null(shop.Message);
        Assert.Equal(ShopScreenMode.Buy, shop.Mode);
    }

    [Fact]
    public void BuyingAStackDropsTheArticle()
    {
        // shop.pas:ShopBuyMenu, lines 171-174: quantity > 0.
        var buyer = CreateCharacter(1, steel: 500);
        var arrows = new Item(
            new(1),
            "Stock",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Value = 10,
            Quantity = 20,
        };
        var shop = CreateShop([buyer], [arrows]);

        shop.ActivateHotkey('B');
        shop.ActivateHotkey('B');

        Assert.Equal(
            $"Buyer 1 buys {ItemDisplayNameService.Format(arrows)}",
            shop.Message);
    }

    [Fact]
    public void BuyingPaysFromThePoolWhenTheBuyerIsShort()
    {
        // shop.pas:ShopBuyMenu, lines 177-189.
        var buyer = CreateCharacter(1, steel: 10);
        var other = CreateCharacter(2, steel: 200);
        var shop = CreateShop([buyer, other], [Stock(1, value: 100)]);
        shop.ActivateHotkey('P');
        Assert.Equal(210, shop.Pool.Steel);

        shop.ActivateHotkey('B');
        shop.Activate();

        Assert.Single(buyer.Inventory);
        Assert.Equal(110, MoneyRules.CoinValueInSteel(shop.Pool));
    }

    [Fact]
    public void BuyingWithoutMoneyIsRefused()
    {
        var buyer = CreateCharacter(1, steel: 5);
        var shop = CreateShop([buyer], [Stock(1, value: 100)]);

        shop.ActivateHotkey('B');
        shop.Activate();

        Assert.Empty(buyer.Inventory);
        Assert.Equal("Not enough Money.", shop.Message);
    }

    [Fact]
    public void BuyListStartsAtTheFirstItemOnEachVisitAndEmptyStockReturns()
    {
        // shop.pas:ShopBuyMenu, lines 144-145; MenuVertical returns at
        // once for an empty list.
        var shop = CreateShop(
            [CreateCharacter(1)],
            [Stock(1, 10), Stock(2, 20)]);
        shop.ActivateHotkey('B');
        shop.MoveVertical(1);
        Assert.Equal(1, shop.BuySelection);
        shop.Cancel();
        Assert.Equal(ShopScreenMode.Menu, shop.Mode);

        shop.ActivateHotkey('B');
        Assert.Equal(0, shop.BuySelection);

        var empty = CreateShop([CreateCharacter(1)], []);
        empty.ActivateHotkey('B');
        Assert.Equal(ShopScreenMode.Menu, empty.Mode);
    }

    [Fact]
    public void BuyAndTakeCommandRowsAreSelectableWithLeftRightAndEnter()
    {
        // menucore.pas:MenuVertical, lines 682-695: the command row under
        // the list is a MenuHorizontal, so Left/Right move its highlight
        // and Enter chooses the highlighted command.
        var buyer = CreateCharacter(1, steel: 500);
        var shop = CreateShop([buyer], [Stock(1, value: 100)]);

        shop.ActivateHotkey('B');
        Assert.Equal(0, shop.CurrentOptionSelection);
        shop.MoveSelection(1);
        Assert.Equal(1, shop.BuyActionSelection);
        shop.Activate();
        Assert.Equal(ShopScreenMode.Menu, shop.Mode);
        Assert.Empty(buyer.Inventory);

        shop.ActivateHotkey('B');
        Assert.Equal(0, shop.BuyActionSelection);
        shop.MoveSelection(-1);
        shop.MoveSelection(-1);
        shop.Activate();
        Assert.Single(buyer.Inventory);
        Assert.Equal(ShopScreenMode.Buy, shop.Mode);

        shop.Cancel();
        shop.ActivateHotkey('P');
        shop.ActivateHotkey('T');
        Assert.Equal(ShopScreenMode.TakeCoin, shop.Mode);
        shop.MoveSelection(1);
        Assert.Equal(1, shop.CurrentOptionSelection);
        shop.Activate();
        Assert.Equal(ShopScreenMode.Menu, shop.Mode);
    }

    [Fact]
    public void UpAndDownSelectThePreviousAndNextCharacterWrapping()
    {
        // viewchar.pas:SelectPrevNextChar, lines 1093-1106: Up from the
        // first goes to the last; Down from the last goes to the first.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var party = new Party([first, second]);
        var shop = CreateShop(party, []);

        shop.MoveVertical(-1);
        Assert.Same(second, party.Current);
        shop.MoveVertical(1);
        Assert.Same(first, party.Current);
    }

    [Fact]
    public void TakeListsPooledCoinsJewelryFirstAndTakesTheTypedAmount()
    {
        // money.pas:TakeMoneyMenu, lines 481-518.
        var buyer = CreateCharacter(1, steel: 30);
        buyer.Money = buyer.Money with { Silver = 4 };
        buyer.Runtime.Encumbrance = 34;
        var shop = CreateShop([buyer], []);
        shop.ActivateHotkey('P');

        shop.ActivateHotkey('T');

        Assert.Equal(ShopScreenMode.TakeCoin, shop.Mode);
        Assert.Equal(["Steel 30", "Silver 4"], shop.CoinRows);

        shop.Activate();
        Assert.Equal(ShopScreenMode.TakeAmount, shop.Mode);
        Assert.Equal("How much steel will you take? ", shop.AmountPrompt);
        shop.Type('9');
        shop.Type('9');
        Assert.Equal("30", shop.AmountText);
        shop.Backspace();
        shop.Backspace();
        shop.Type('2');
        shop.Type('0');
        shop.Activate();

        Assert.Equal(20, buyer.Money.Steel);
        Assert.Equal(10, shop.Pool.Steel);
        Assert.Equal(ShopScreenMode.TakeCoin, shop.Mode);

        shop.Cancel();
        Assert.Equal(ShopScreenMode.Menu, shop.Mode);
    }

    [Fact]
    public void LeavingWithPooledMoneyAsksFirst()
    {
        // shop.pas:ShopMainMenu, lines 241-256: index 1 (No) leaves.
        var buyer = CreateCharacter(1, steel: 30);
        var shop = CreateShop([buyer], []);
        shop.ActivateHotkey('P');

        shop.ActivateHotkey('E');
        Assert.Equal(ShopScreenMode.ConfirmLeave, shop.Mode);
        shop.Cancel();
        Assert.Equal(ShopScreenMode.ConfirmLeave, shop.Mode);

        shop.ActivateHotkey('Y');
        Assert.Equal(ShopScreenMode.Menu, shop.Mode);
        Assert.False(shop.ExitRequested);

        shop.ActivateHotkey('E');
        shop.ActivateHotkey('N');
        Assert.True(shop.ExitRequested);
        Assert.Equal(30, shop.Pool.Steel);
    }

    [Fact]
    public void LeavingWithAnEmptyPoolDoesNotAsk()
    {
        var shop = CreateShop([CreateCharacter(1)], []);

        shop.ActivateHotkey('E');

        Assert.True(shop.ExitRequested);
    }

    [Fact]
    public void EscapeOnTheMainMenuDoesNothing()
    {
        var shop = CreateShop([CreateCharacter(1)], []);

        shop.Cancel();

        Assert.False(shop.ExitRequested);
        Assert.Equal(ShopScreenMode.Menu, shop.Mode);
    }

    [Fact]
    public void AppraiseWithoutGemsOrJewelryReports()
    {
        // money.pas:AppraiseMenu, lines 769-773.
        var shop = CreateShop([CreateCharacter(1)], []);

        shop.ActivateHotkey('A');

        Assert.Equal(ShopScreenMode.Menu, shop.Mode);
        Assert.Equal("No Gems or Jewelry", shop.Message);
    }

    [Fact]
    public void AppraiseShowsTheValueThenSells()
    {
        // money.pas:AppraiseMenu, lines 777-829: roll 1 values a gem
        // at 5 steel.
        var buyer = CreateCharacter(1);
        buyer.Money = buyer.Money with { Gems = 2 };
        buyer.Runtime.Encumbrance = 2;
        var shop = CreateShop([buyer], [], random: new FixedRandom(1));

        shop.ActivateHotkey('A');
        Assert.Equal(ShopScreenMode.Appraise, shop.Mode);
        Assert.Equal(["2 Gems", ""], shop.CollectionLines);
        Assert.Equal(["Gems", "Exit"], shop.AppraiseOptions);

        shop.ActivateHotkey('G');
        Assert.Equal(ShopScreenMode.AppraiseAction, shop.Mode);
        Assert.Equal("The Gem is Valued at 5 steel.", shop.OfferText);
        // The gem is taken before the choice (line 800), but the
        // collection on screen is not redrawn until after it.
        Assert.Equal(1, buyer.Money.Gems);
        Assert.Equal(["2 Gems", ""], shop.CollectionLines);

        shop.ActivateHotkey('S');
        Assert.Equal(5, buyer.Money.Steel);
        Assert.Equal(1, buyer.Money.Gems);
        Assert.Equal(ShopScreenMode.Appraise, shop.Mode);
        Assert.Equal(["1 Gem", ""], shop.CollectionLines);

        // Escape at "You can :" is not Keep, so the gem is sold.
        shop.ActivateHotkey('G');
        shop.Cancel();
        Assert.Equal(10, buyer.Money.Steel);
        Assert.Equal(ShopScreenMode.Menu, shop.Mode);
    }

    [Fact]
    public void ViewOpensTheCurrentCharacterSheet()
    {
        var buyer = CreateCharacter(1);
        var shop = CreateShop([buyer], []);

        shop.ActivateHotkey('V');

        Assert.Equal(ShopScreenMode.View, shop.Mode);
        Assert.Same(buyer, shop.CharacterView?.Character);
    }

    [Fact]
    public void ViewExitHotkeyReturnsToTheShopMenu()
    {
        // viewchar.pas:ViewCharMenu, lines 340 and 366: the loop ends on
        // the 'E' hotkey without Enter.
        var shop = CreateShop([CreateCharacter(1)], []);
        shop.ActivateHotkey('V');
        Assert.Equal(ShopScreenMode.View, shop.Mode);

        shop.CharacterView!.Press("E");
        shop.ViewAnswered();

        Assert.Equal(ShopScreenMode.Menu, shop.Mode);
        Assert.Null(shop.CharacterView);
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

    private static Item Stock(int id, ushort value) =>
        new(
            new(id),
            "Stock",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Value = value,
        };

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
