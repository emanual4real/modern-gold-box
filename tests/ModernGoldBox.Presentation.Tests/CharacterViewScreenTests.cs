using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// DKK viewchar.pas:ViewCharMenu (315-396) and the routines under it.
public sealed class CharacterViewScreenTests
{
    private sealed class Member(string name) : IPartyMember
    {
        public string Name { get; } = name;
        public bool InPlay => true;
        public bool ReadyToTrain => false;
        public bool IsOpponent => false;
        public int CurrentHitPoints => 12;
        public int MaximumHitPoints => 12;
        public int ArmorClass => 5;
    }

    private sealed class Host : ICharacterViewHost
    {
        public List<SheetMoney> Money { get; } = [new("Steel", 100)];
        public List<string> Done { get; } = [];
        public IReadOnlyList<IPartyMember> Party { get; } = [new Member("Tas"), new Member("Flint")];
        public int CurrentIndex => 0;
        public InterfaceState Interface => InterfaceState.Camping;
        public byte TextDelay => 1;
        public ViewCharacterOffer Offer => new(true, true, Money.Count > 0, true, false, true, true);
        public void DrawSheet(IndexedCanvas canvas) { }
        public int MoneyDrawn { get; private set; }
        public void DrawMoney(IndexedCanvas canvas) => MoneyDrawn++;
        public IReadOnlyList<SheetMoney> Coins => Money.ToArray();

        public void DropCoins(int coin, ushort amount)
        {
            Done.Add($"drop {amount}");
            Take(coin, amount);
        }

        public bool TradeCoins(int coin, int member, ushort amount)
        {
            Done.Add($"trade {amount} to {member}");
            Take(coin, amount);
            return true;
        }

        private void Take(int coin, ushort amount)
        {
            var left = Money[coin].Amount - amount;
            if (left == 0)
            {
                Money.RemoveAt(coin);
            }
            else
            {
                Money[coin] = Money[coin] with { Amount = left };
            }
        }

        public int TradeTarget { get; set; }
        public void ShowTarget(IndexedCanvas canvas, int member) { }

        public string CureDisease(int member)
        {
            Done.Add($"cure {member}");
            return "cured";
        }

        public string LayOnHands(int member)
        {
            Done.Add($"heal {member}");
            return "healed";
        }
    }

    private static (CharacterViewScreen Screen, Host Host, IndexedCanvas Canvas) Open()
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var host = new Host();
        var canvas = new IndexedCanvas(320, 200);
        var screen = new CharacterViewScreen(text, host);
        screen.Open(canvas);
        return (screen, host, canvas);
    }

    private static void Keys(CharacterViewScreen screen, IndexedCanvas canvas, string keys)
    {
        foreach (var key in keys)
        {
            screen.PressKey(canvas, key, false);
            screen.Advance(canvas, 60_000);
        }
    }

    [Fact]
    public void ExitClosesTheScreen()
    {
        var (screen, _, canvas) = Open();

        Keys(screen, canvas, "E");

        Assert.Equal(CharacterViewRequest.Closed, screen.Request);
    }

    [Theory]
    [InlineData('I', CharacterViewRequest.Items)]
    [InlineData('S', CharacterViewRequest.Spells)]
    public void ItemsAndSpellsAreTheHostsAndTheSheetComesBack(char key, CharacterViewRequest expected)
    {
        var (screen, _, canvas) = Open();

        screen.PressKey(canvas, key, false);
        Assert.Equal(expected, screen.Request);
        screen.Continue(canvas);

        Assert.True(screen.OnMenu);
    }

    // viewchar.pas:994-1080: the amount is typed; the list comes back while coins are left, and the sheet when they are gone.
    [Fact]
    public void DropTakesTheTypedAmountUntilNoCoinsAreLeft()
    {
        var (screen, host, canvas) = Open();

        Keys(screen, canvas, "D");
        screen.PressKey(canvas, '\r', false);
        Keys(screen, canvas, "40\r");
        screen.PressKey(canvas, '\r', false);
        Keys(screen, canvas, "999\r");

        Assert.Equal(["drop 40", "drop 60"], host.Done);
        Assert.True(screen.OnMenu);
    }

    // viewchar.pas:907-992: the member first, then the coins.
    // viewchar.pas:DropMoneyMenu (DKK 994-1080, onSheet = False), as vault.pas:64-66 call it: the list is in the lower window, and the
    // sheet's money box is not drawn.
    [Fact]
    public void DropBelowTheViewListsInTheLowerWindow()
    {
        var font = new byte[CanvasText.GlyphCount * 8];
        Array.Fill(font, (byte)0xAA);
        var host = new Host();
        var canvas = new IndexedCanvas(320, 200);
        var screen = new CharacterViewScreen(new CanvasText(font), host);

        screen.OpenDropMoney(canvas, onSheet: false);

        var drawn = canvas.Pixels.ToArray().Select((colour, at) => (colour, row: at / canvas.Width / 8)).Where(pixel => pixel.colour != 0);
        Assert.All(drawn, pixel => Assert.InRange(pixel.row, 17, 24));
        Assert.Contains(drawn, pixel => pixel.row == 17);
        Assert.Equal(0, host.MoneyDrawn);
        screen.PressKey(canvas, '\r', false);
        Keys(screen, canvas, "100");
        screen.PressKey(canvas, '\r', false);
        Assert.Equal(["drop 100"], host.Done);
        Assert.Equal(CharacterViewRequest.Closed, screen.Request);
    }

    [Fact]
    public void TradeGivesCoinsToTheChosenMember()
    {
        var (screen, host, canvas) = Open();

        Keys(screen, canvas, "T");
        Assert.Equal(CharacterViewRequest.Redraw, screen.Request);
        screen.Continue(canvas);
        screen.PressKey(canvas, (char)80, true);
        screen.PressKey(canvas, 'S', false);
        screen.PressKey(canvas, '\r', false);
        Keys(screen, canvas, "100\r");

        Assert.Equal(["trade 100 to 1"], host.Done);
        Assert.True(screen.OnMenu);
    }

    [Theory]
    [InlineData('H', "heal 0")]
    [InlineData('C', "cure 0")]
    public void HealAndCureActOnTheChosenMember(char key, string done)
    {
        var (screen, host, canvas) = Open();

        Keys(screen, canvas, key.ToString());
        screen.Continue(canvas);
        Keys(screen, canvas, "S");

        Assert.Equal([done], host.Done);
        Assert.True(screen.OnMenu);
    }
}
