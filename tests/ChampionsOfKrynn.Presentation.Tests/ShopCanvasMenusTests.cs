using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.Shop;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// The shop's and temple's menus on the shared widgets (shop.pas:90 and 228, temple.pas:386 and 436, money.pas:498).
public sealed class ShopCanvasMenusTests
{
    private const char Enter = '\r';
    private const char Escape = (char)27;

    [Fact]
    public void ALetterOfTheCommandRowRunsThatCommand()
    {
        var (shop, menus, canvas) = Open(Shop());

        menus.PressKey(shop, canvas, 'P', false);

        Assert.Equal(40, shop.Pool.Steel);
    }

    [Fact]
    public void UpAndDownChangeTheCharacterButOtherExtendedKeysDoNot()
    {
        // viewchar.md VC-9: DKK's extended keys in every menu (user decision).
        var (shop, menus, canvas) = Open(Shop(members: 2));

        menus.PressKey(shop, canvas, (char)80, true);
        menus.Sync(shop, canvas);
        var second = shop.CurrentCharacter;
        menus.PressKey(shop, canvas, (char)71, true);

        Assert.Same(shop.Party.Members[1], second);
        Assert.Same(second, shop.CurrentCharacter);
    }

    [Fact]
    public void AClickOnARosterMemberSelectsThatMember()
    {
        // menucore.pas:232-263 (DKK HandlePartyClick); the roster is at column 17 on the shop's screen.
        var (shop, menus, canvas) = Open(Shop(members: 2));

        menus.PressClick(shop, canvas, ShopCanvasMenus.PanelLeft + 1, ShopCanvasMenus.PanelTop + 1);

        Assert.Same(shop.Party.Members[1], shop.CurrentCharacter);
    }

    [Fact]
    public void AClickOnAGoodMovesTheCursorThenBuysIt()
    {
        var (shop, menus, canvas) = Open(Shop(goods: 3));
        menus.PressKey(shop, canvas, 'B', false);
        Assert.True(menus.Sync(shop, canvas));
        Assert.True(menus.ListShown);

        menus.PressClick(shop, canvas, 3, 2);
        Assert.Null(shop.Message);
        menus.PressClick(shop, canvas, 3, 2);

        Assert.Equal(1, shop.BuySelection);
        Assert.NotNull(shop.Message);
        // No input while the message shows, and the goods stay on screen.
        Assert.False(menus.Sync(shop, canvas));
        Assert.True(menus.ListShown);
    }

    [Fact]
    public void TheGoodsListOpensAgainOnTheItemJustBought()
    {
        var (shop, menus, canvas) = Open(Shop(goods: 30));
        menus.PressKey(shop, canvas, 'B', false);
        menus.Sync(shop, canvas);
        menus.PressKey(shop, canvas, (char)81, true); // Page Down
        menus.PressKey(shop, canvas, Enter, false);
        var bought = shop.BuySelection;
        shop.AdvanceMessage(60);
        menus.Sync(shop, canvas);

        menus.PressKey(shop, canvas, Enter, false);

        Assert.True(bought > 0);
        Assert.Equal(bought, shop.BuySelection);
    }

    [Fact]
    public void EscapeLeavesTheGoodsList()
    {
        var (shop, menus, canvas) = Open(Shop(goods: 3));
        menus.PressKey(shop, canvas, 'B', false);
        menus.Sync(shop, canvas);

        menus.PressKey(shop, canvas, Escape, false);

        Assert.Equal(ShopScreenMode.Menu, shop.Mode);
    }

    [Fact]
    public void TheHealListsExitWordLeavesTheList()
    {
        var shop = ShopScreenSession.ForTemple(new Party([Character(1)]), Catalog(), new SystemRandom());
        var (_, menus, canvas) = Open(shop);
        menus.PressKey(shop, canvas, 'H', false);
        menus.Sync(shop, canvas);
        Assert.True(menus.ListShown);

        menus.PressKey(shop, canvas, 'E', false);

        Assert.Equal(ShopScreenMode.Menu, shop.Mode);
    }

    [Fact]
    public void LeavingMoneyBehindIsAskedWithAYesNoThatTakesAClick()
    {
        var (shop, menus, canvas) = Open(Shop());
        menus.PressKey(shop, canvas, 'P', false);
        menus.Sync(shop, canvas);
        menus.PressKey(shop, canvas, 'E', false);
        menus.Sync(shop, canvas);

        menus.PressClick(shop, canvas, 5, 24); // "No" of "Yes No"

        Assert.True(shop.ExitRequested);
    }

    private static (ShopScreenSession, ShopCanvasMenus, IndexedCanvas) Open(ShopScreenSession shop)
    {
        var canvas = new IndexedCanvas(320, 200);
        var menus = new ShopCanvasMenus(new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        Assert.True(menus.Sync(shop, canvas));
        return (shop, menus, canvas);
    }

    private static ShopScreenSession Shop(int members = 1, int goods = 0) => new(
        new Party(Enumerable.Range(1, members).Select(Character).ToList()),
        Enumerable.Range(1, goods).Select(Stock).ToList(),
        1,
        Catalog(),
        new SystemRandom());

    private static BaseItemCatalog Catalog() => new(
    [
        new(new(1), new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xff, 0)),
    ]);

    private static Character Character(int id)
    {
        var character = new Character(new(new(id), $"Member{id}", Race.Human, CharacterClass.Fighter, 0, 0), new(), new());
        character.Abilities[Ability.Strength] = new(18, 18);
        character.Money = Money.Empty with { Steel = 40 };
        character.Runtime.Encumbrance = 40;
        return character;
    }

    private static Item Stock(int id) => new(new(id), "Stock", new(1), new StandardItemData(0, 0, 0)) { Value = 1 };
}
