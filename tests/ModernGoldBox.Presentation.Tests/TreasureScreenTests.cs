using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// The shared treasure menu and Take menus: postcbt.pas:LootMenu, LootTakeMenu and LootTakeItemMenu (CoK 334-517, DKK 294-480) with
// money.pas:TakeMoneyMenu (CoK 462-526, DKK 359-424), against a synthetic game.
public sealed class TreasureScreenTests
{
    private const char Enter = '\r';
    private const char Escape = (char)27;
    private const char Up = (char)72;
    private const char Down = (char)80;

    [Fact]
    public void ViewAndDetectAskTheHostAndTheMenuComesBack()
    {
        var (screen, host, canvas) = Open(items: 1);

        screen.PressKey(canvas, 'V', false);
        Assert.Equal(TreasureRequest.View, screen.Request);
        screen.Continue(canvas);
        screen.PressKey(canvas, 'D', false);
        Assert.Equal(TreasureRequest.Detect, screen.Request);
        screen.Continue(canvas);

        Assert.Equal(TreasureRequest.None, screen.Request);
        Assert.True(screen.IsOpen);
        Assert.Empty(host.Taken);
    }

    // DKK postcbt.pas:450 passes the redraw flag to MenuHorizontal; the item list (MenuVertical) does not animate.
    [Fact]
    public void TheTreasureMenuAnimatesThePictureAndAListDoesNot()
    {
        var (screen, _, canvas) = Open(items: 3);
        Assert.True(screen.AnimatesPicture);

        screen.PressKey(canvas, 'T', false);

        Assert.False(screen.AnimatesPicture);
    }

    [Fact]
    public void PoolAndShareGoToTheHost()
    {
        var (screen, host, canvas) = Open(coins: 50);

        screen.PressKey(canvas, 'P', false);
        screen.PressKey(canvas, 'S', false);

        Assert.Equal(["pool", "share"], host.Taken);
    }

    [Fact]
    public void AWordTheGameDoesNotOfferDoesNothing()
    {
        var (screen, host, canvas) = Open(items: 1);

        screen.PressKey(canvas, 'S', false); // no money, so no Share

        Assert.Empty(host.Taken);
        Assert.True(screen.IsOpen);
    }

    // postcbt.pas:LootTakeItemMenu: the list stays while items are left, keeping its cursor, and the interface is asked for after.
    [Fact]
    public void ItemsAreTakenOneAtATimeFromAList()
    {
        var (screen, host, canvas) = Open(items: 3);

        screen.PressKey(canvas, 'T', false);
        Assert.True(screen.ListShown);
        Assert.True(screen.OverWindow);
        screen.PressKey(canvas, Down, true);
        screen.PressKey(canvas, Enter, false);
        screen.PressKey(canvas, Enter, false);

        Assert.Equal(["item Item 1", "item Item 2"], host.Taken);
        screen.PressKey(canvas, Escape, false);
        Assert.False(screen.OverWindow);
        Assert.Equal(TreasureRequest.Redraw, screen.Request);
    }

    // menucore.pas:MenuVertical: 22 rows to the page, Next and Prev when another page exists.
    [Fact]
    public void ALongItemListTurnsItsPage()
    {
        var (screen, host, canvas) = Open(items: 25);
        screen.PressKey(canvas, 'T', false);

        screen.PressKey(canvas, 'N', false);
        screen.PressKey(canvas, 'T', false);

        Assert.Equal(["item Item 3"], host.Taken);
    }

    [Fact]
    public void ARefusedItemShowsItsMessageForThePauseAndStays()
    {
        var (screen, host, canvas) = Open(items: 1);
        host.Refusal = "Overloaded";
        screen.PressKey(canvas, 'T', false);
        screen.PressKey(canvas, Enter, false);

        Assert.True(screen.ShowingMessage);
        screen.PressKey(canvas, Enter, false); // no input during the message
        screen.Advance(canvas, host.MessageMilliseconds - 1);
        Assert.True(screen.ShowingMessage);
        screen.Advance(canvas, 1);

        Assert.False(screen.ShowingMessage);
        Assert.True(screen.ListShown);
        Assert.Single(host.Items);
    }

    // money.pas:InputNumberMax: an amount above the maximum becomes the maximum, and Escape gives 0.
    [Theory]
    [InlineData("12\r", "coin 1 12")]
    [InlineData("999\r", "coin 1 80")]
    [InlineData("12\u001b", "coin 1 0")]
    public void TheAmountTypedIsTaken(string keys, string expected)
    {
        var (screen, host, canvas) = Open(coins: 80);
        screen.PressKey(canvas, 'T', false);
        screen.PressKey(canvas, Enter, false);

        foreach (var key in keys)
        {
            screen.PressKey(canvas, key, false);
        }

        Assert.Equal(expected, host.Taken.First());
    }

    // postcbt.pas:LootTakeMenu: with both left the menu asks which, until one is gone; Money asks for the interface afterwards.
    [Fact]
    public void WithMoneyAndItemsTakeAsksWhich()
    {
        var (screen, host, canvas) = Open(coins: 80, items: 1);
        screen.PressKey(canvas, 'T', false);
        Assert.False(screen.ListShown);

        screen.PressKey(canvas, 'M', false);
        screen.PressKey(canvas, Escape, false); // the coin list
        Assert.Equal(TreasureRequest.Redraw, screen.Request);
        screen.Continue(canvas);
        screen.PressKey(canvas, Down, true);
        Assert.Equal(1, host.CurrentIndex);

        screen.PressKey(canvas, 'I', false);
        screen.PressKey(canvas, Enter, false);

        // The items are gone, so Take is over.
        Assert.Equal(["item Item 0"], host.Taken);
        Assert.Equal(TreasureRequest.Redraw, screen.Request);
    }

    [Fact]
    public void UpAndDownChangeTheCharacterAndAClickOnTheRosterPicksOne()
    {
        var (screen, host, canvas) = Open(items: 1);

        screen.PressKey(canvas, Down, true);
        Assert.Equal(1, host.CurrentIndex);
        screen.PressKey(canvas, Up, true);
        Assert.Equal(0, host.CurrentIndex);
        screen.PressClick(canvas, host.RosterArea.Left + 1, host.RosterArea.Top + 1);

        Assert.Equal(1, host.CurrentIndex);
    }

    // DECIDED (user, 2026-12-24, PC-6): the question starts on Yes (CoK postcbt.pas:499-508).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavingWithTreasureLeftAsksAndStartsOnYes(bool changesCharacter)
    {
        var (screen, host, canvas) = Open(items: 1);
        host.LeaveQuestionChangesCharacter = changesCharacter;

        screen.PressKey(canvas, 'E', false);
        Assert.True(screen.AskingToLeave);
        screen.PressKey(canvas, Enter, false);
        Assert.False(screen.AskingToLeave);
        Assert.True(screen.IsOpen);

        screen.PressKey(canvas, Escape, false); // Escape is Exit on the menu
        screen.PressKey(canvas, Escape, false); // and waits for an answer on the question
        Assert.True(screen.AskingToLeave);
        screen.PressKey(canvas, 'N', false);

        Assert.Equal(TreasureRequest.Closed, screen.Request);
        Assert.False(screen.IsOpen);
    }

    // eclmenu.pas:947-951 (CoK) against postcbt.pas:474 (DKK).
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void OnlyACommandRowQuestionChangesTheCharacter(bool changesCharacter, int expected)
    {
        var (screen, host, canvas) = Open(items: 1);
        host.LeaveQuestionChangesCharacter = changesCharacter;
        screen.PressKey(canvas, 'E', false);

        screen.PressKey(canvas, Down, true);

        Assert.Equal(expected, host.CurrentIndex);
        Assert.True(screen.AskingToLeave);
    }

    [Fact]
    public void ExitWithNothingLeftCloses()
    {
        var (screen, _, canvas) = Open();

        screen.PressKey(canvas, 'E', false);

        Assert.Equal(TreasureRequest.Closed, screen.Request);
    }

    // shop.pas and temple.pas call money.pas:TakeMoneyMenu alone.
    [Fact]
    public void TakingMoneyAloneClosesWhenTheMoneyIsGone()
    {
        var host = new FakeHost { Money = 10 };
        var screen = new TreasureScreen(Text(), InterfaceState.Loot, host);
        var canvas = new IndexedCanvas(320, 200);
        screen.OpenTakeMoney(canvas);

        foreach (var key in "\r10\r")
        {
            screen.PressKey(canvas, key, false);
        }

        Assert.Equal(TreasureRequest.Closed, screen.Request);
        Assert.Equal(0, host.Money);
    }

    private static CanvasText Text() => new(new byte[CanvasText.GlyphCount * 8]);

    private static (TreasureScreen, FakeHost, IndexedCanvas) Open(int coins = 0, int items = 0)
    {
        var host = new FakeHost { Money = (ushort)coins };
        host.Items.AddRange(Enumerable.Range(0, items).Select(index => $"Item {index}"));
        var screen = new TreasureScreen(Text(), InterfaceState.Loot, host);
        var canvas = new IndexedCanvas(320, 200);
        screen.Open(canvas);
        return (screen, host, canvas);
    }

    // A party of two with one kind of coin.
    private sealed class FakeHost : ITreasureHost
    {
        public ushort Money { get; set; }

        public List<string> Items { get; } = [];

        public List<string> Taken { get; } = [];

        public string? Refusal { get; set; }

        public TreasureTexts Texts { get; } = new("take: ", "coin ", "items : ", "left. ", "go back?");

        public bool HasCoins => Money > 0;

        public bool HasItems => Items.Count > 0;

        public bool Offers(TreasureCommand command) => command != TreasureCommand.Share || HasCoins;

        public IReadOnlyList<TreasureCoin> Coins => Money > 0 ? [new(1, $"Steel {Money}", Money, "How much? ")] : [];

        public IReadOnlyList<string> ItemRows => [.. Items];

        public string? TakeCoins(int id, ushort amount)
        {
            Taken.Add($"coin {id} {amount}");
            Money -= amount;
            return Refusal;
        }

        public string? TakeItem(int index)
        {
            if (Refusal is null)
            {
                Taken.Add($"item {Items[index]}");
                Items.RemoveAt(index);
            }
            return Refusal;
        }

        public void Pool() => Taken.Add("pool");

        public void Share() => Taken.Add("share");

        public int PartyCount => 2;

        public int CurrentIndex { get; private set; }

        // With two members, the one before and the one after are the same.
        public void SelectAdjacent(byte key) => CurrentIndex = 1 - CurrentIndex;

        public void SelectMember(int index) => CurrentIndex = index;

        public PartyPanelBounds RosterArea => new(17, 38, 4, 5);

        public bool LeaveQuestionChangesCharacter { get; set; }

        public double MessageMilliseconds => 400;

        public void DrawWindow(IndexedCanvas canvas) => CanvasText.ClearRect(canvas, 0, 0, 39, 24);

        public void DrawRoster(IndexedCanvas canvas)
        {
        }
    }
}
