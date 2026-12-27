using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// DKK viewchar.pas:UseItemMenu (417-567) and the routines under it.
public sealed class ItemsScreenTests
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

    private sealed class Item : IStackableItem
    {
        public byte Quantity { get; set; }
        public int NameKey => 1;
        public byte BaseType => 1;
        public sbyte Plus => 0;
        public sbyte SaveBonus => 0;
        public bool Cursed => false;
        public bool Equipped { get; set; }
        public ushort Weight => 1;
        public byte Charges => 0;
        public byte Effect => 0;
        public byte Special => 0;
    }

    private sealed class Host : IItemsHost
    {
        public List<Item> Items { get; } = [new(), new()];
        public List<string> Done { get; } = [];
        public IReadOnlyList<IPartyMember> Party { get; } = [new Member("Tas"), new Member("Flint")];
        public int CurrentIndex => 0;
        public InterfaceState Interface { get; set; } = InterfaceState.Camping;
        public byte TextDelay => 1;
        public ItemsOffer Offer => new(true, true);
        public IReadOnlyList<string> Rows => Items.Select(_ => "Mace").ToArray();
        public string Name(int item) => "Mace";
        public IStackableItem Item(int item) => Items[item];
        public bool IsReadable(int item) => false;
        public bool IsUsable(int item) => true;
        public void DrawListFrame(IndexedCanvas canvas) { }
        public IReadOnlyList<string> Ready(int item) => [];
        public bool Halve(int item) => false;
        public void Join(int item) => Done.Add("join");
        public int TradeTarget { get; set; }
        public void ShowTarget(IndexedCanvas canvas, int member) { }
        public bool Give(int item, int member) { Done.Add($"give {member}"); return true; }
        public void Drop(int item) => Items.RemoveAt(item);
        public void Deposit(int item) => Done.Add("deposit");
        public int SalePrice(int item) => 5;
        public bool Sell(int item) { Items.RemoveAt(item); return false; }
        public bool PayIdentify() => false;
        public bool HasHiddenName(int item) => false;
        public void Identify(int item) { }
        public void Recalculate() { }
    }

    private static (ItemsScreen Screen, Host Host, IndexedCanvas Canvas) Open(InterfaceState state = InterfaceState.Camping)
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var host = new Host { Interface = state };
        var canvas = new IndexedCanvas(320, 200);
        var screen = new ItemsScreen(text, new PartyRosterPanel(text), host);
        screen.Open(canvas);
        return (screen, host, canvas);
    }

    private static void Keys(ItemsScreen screen, IndexedCanvas canvas, string keys)
    {
        foreach (var key in keys)
        {
            screen.PressKey(canvas, key, false);
            screen.Advance(canvas, 60_000);
        }
    }

    [Theory]
    [InlineData("\r", 2)]
    [InlineData("Y", 1)]
    public void TheDropQuestionDefaultsToNo(string answer, int left)
    {
        var (screen, host, canvas) = Open();

        Keys(screen, canvas, "D" + answer);

        Assert.Equal(left, host.Items.Count);
        Assert.True(screen.IsOpen);
    }

    // VC-16 (user, 2026-12-27): DKK's Yes default, so Enter sells.
    [Fact]
    public void TheDealQuestionDefaultsToYes()
    {
        var (screen, host, canvas) = Open(InterfaceState.ShopTemple);

        Keys(screen, canvas, "S\r");

        Assert.Single(host.Items);
    }

    [Fact]
    public void TheListClosesWhenTheLastItemIsGone()
    {
        var (screen, _, canvas) = Open();

        Keys(screen, canvas, "DYDY");

        Assert.Equal(ItemsRequest.Closed, screen.Request);
        Assert.False(screen.IsOpen);
    }

    [Fact]
    public void AReadiedItemMustBeUnreadiedToDrop()
    {
        var (screen, host, canvas) = Open();
        host.Items[0].Equipped = true;

        Keys(screen, canvas, "DY");

        Assert.Equal(2, host.Items.Count);
    }

    [Fact]
    public void UseAsksTheHostAndTheListComesBack()
    {
        var (screen, host, canvas) = Open();
        host.Items[0].Equipped = true;

        Keys(screen, canvas, "U");

        Assert.Equal(ItemsRequest.Use, screen.Request);
        Assert.Equal(0, screen.UseItem);
        screen.Continue(canvas);
        Keys(screen, canvas, "E");
        Assert.Equal(ItemsRequest.Closed, screen.Request);
    }

    // viewchar.pas:682-703: the interface is drawn, then Down moves the highlight and Select gives the item.
    [Fact]
    public void TradeGivesTheItemToTheChosenMemberAndRemembersThem()
    {
        var (screen, host, canvas) = Open();

        Keys(screen, canvas, "T");
        Assert.Equal(ItemsRequest.Redraw, screen.Request);
        screen.Continue(canvas);
        screen.PressKey(canvas, (char)80, true);
        screen.PressKey(canvas, 'S', false);

        Assert.Equal(["give 1"], host.Done);
        Assert.Equal(1, host.TradeTarget);
    }

    [Fact]
    public void TheVaultDepositsInPlaceOfDrop()
    {
        var (screen, host, canvas) = Open(InterfaceState.InVault);

        Keys(screen, canvas, "D");
        screen.Advance(canvas, 60_000);

        Assert.Equal(["deposit"], host.Done);
    }
}
