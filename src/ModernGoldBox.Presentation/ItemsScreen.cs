using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>The words of the item menu, numbered by their place in <see cref="ItemsScreen.Words"/> (gdconsts.pas:itemsMenu, DKK 1209).</summary>
public enum ItemWord : byte
{
    Ready,
    Use,
    Trade,
    Deposit,
    Drop,
    Halve,
    Join,
    Sell,
    Id,
    Exit,
}

/// <summary>What decides which words the item menu offers for the current member.</summary>
/// <param name="MayUse">The member may use an item here.</param>
/// <param name="MayTrade">A player character (or one out of play or animated), not in combat.</param>
public readonly record struct ItemsOffer(bool MayUse, bool MayTrade);

/// <summary>What an <see cref="ItemsScreen"/> asks its host to do before <see cref="ItemsScreen.Continue"/>.</summary>
public enum ItemsRequest
{
    /// <summary>Nothing: the screen is taking input or showing a message.</summary>
    None,

    /// <summary>Draw the interface again (charhlp.pas:DisplayNoncombatInterface).</summary>
    Redraw,

    /// <summary>Use <see cref="ItemsScreen.UseItem"/> (viewchar.pas:UseItem), or in a fight close the screen for the fight to do it.</summary>
    Use,

    /// <summary>The screen is over: the list was left, or the member has no items.</summary>
    Closed,
}

/// <summary>The current member's items in one game. Items are given by their place in the list.</summary>
public interface IItemsHost
{
    IReadOnlyList<IPartyMember> Party { get; }

    int CurrentIndex { get; }

    InterfaceState Interface { get; }

    byte TextDelay { get; }

    ItemsOffer Offer { get; }

    /// <summary>The list's rows, with the Ready column.</summary>
    IReadOnlyList<string> Rows { get; }

    /// <summary>An item's name without the Ready column.</summary>
    string Name(int item);

    IStackableItem Item(int item);

    /// <summary>magic.pas:ItemReadable: a scroll or a scroll case.</summary>
    bool IsReadable(int item);

    /// <summary>A scroll, or an item with an effect of its own.</summary>
    bool IsUsable(int item);

    /// <summary>The frame behind the list.</summary>
    void DrawListFrame(IndexedCanvas canvas);

    /// <summary>viewchar.pas:ToggleReadyItem; the messages to show.</summary>
    IReadOnlyList<string> Ready(int item);

    /// <summary>False when there is no half.</summary>
    bool Halve(int item);

    void Join(int item);

    /// <summary>The member the last trade went to; the next list starts there.</summary>
    int TradeTarget { get; set; }

    /// <summary>The party list with <paramref name="member"/> highlighted.</summary>
    void ShowTarget(IndexedCanvas canvas, int member);

    /// <summary>Gives the item to a member; false when they cannot carry it.</summary>
    bool Give(int item, int member);

    void Drop(int item);

    void Deposit(int item);

    int SalePrice(int item);

    /// <summary>Takes the item and pays for it; true when some of the money went to the pool.</summary>
    bool Sell(int item);

    /// <summary>Takes the identification fee; false when there is not enough money.</summary>
    bool PayIdentify();

    /// <summary>Between the price a shop offers and the item's name.</summary>
    string SaleCurrencyText => ItemsScreen.SteelPiecesFor;

    /// <summary>The offer to identify, before the item's name.</summary>
    string IdentifyOffer => ItemsScreen.IdentifyOfferText;

    bool HasHiddenName(int item);

    void Identify(int item);

    /// <summary>charhlp.pas:RecalcStats, which ends each choice (viewchar.pas:562).</summary>
    void Recalculate();
}

/// <summary>
/// The current member's item list and its choices: viewchar.pas:UseItemMenu (DKK 417-567) with CheckItemAvail (398-415),
/// ItemTradeMenu (682-703), SellItem (832-867), IdentifyItem (869-905) and the Drop and Deposit choices, built from DKK's screen. Each
/// Pascal procedure waits on a menu, so each is an iterator that yields at a wait and is resumed by the answer. The host feeds it keys,
/// clicks and time, and after each looks at <see cref="Request"/>.
/// </summary>
// DECIDED (user, 2026-12-27, VC-15, VC-16): DKK's wording and its Yes default on the deal question in both games.
public sealed class ItemsScreen(CanvasText text, PartyRosterPanel panel, IItemsHost host)
{
    public const string Words = "Ready Use Trade Deposit Drop Halve Join Sell Id Exit";
    public const string Label = "Items";
    public const string ReadyItemLabel = "Ready Item";
    public const string MustBeReadied = "Must be readied";
    public const string MustBeUnreadied = "Must be unreadied";
    public const string ScribeMessage = " was going to scribe from that scroll";
    public const string TradeQuery = "Trade with Whom?";
    public const string DropYour = "Your ";
    public const string GoneForever = "will be gone forever";
    public const string LeftInVault = "will be left in the vault";
    public const string Overloaded = "Overloaded";
    public const string CannotHalve = "Can't halve that";
    public const string SellOfferPrefix = "I'll give you ";
    public const string SteelPiecesFor = " steel pieces for your ";
    public const string DealQuery = "is it a deal? ";
    public const string SoldText = "sold!";
    public const string OverloadPoolText = "overloaded. money will be put in pool.";
    public const string IdentifyOfferText = "for 100 steel pieces i'll identify your ";
    public const string IdentifyNoNewsText = "i cannot tell anything new about your ";
    public const string IdentifyKindText = "it looks like some sort of ";
    public const string NotEnoughMoneyText = "not enough money.";

    private const byte LightGreen = 10;
    private const byte Yellow = 14;
    private const byte White = 15;
    private const byte Escape = 27;
    private const byte No = 1;
    private const byte Yes = 0;

    private enum Wait
    {
        None,
        List,
        Question,
        Target,
        Message,
        Request,
    }

    private readonly HorizontalMenuView menu = new(text, new HorizontalMenu());
    private readonly MenuClickContext listClick = new() { Interface = InterfaceState.Camping };
    private readonly MessagePause pause = new(text);
    private readonly PartyTargetPrompt prompt = new(text);
    private VerticalMenuView? vertical;
    private IEnumerator<bool>? flow;
    private Wait wait;
    private bool yes;
    private (string Query, int Default) question;
    private PartyTargetAnswer targetAnswer;
    private int chosenMember;
    private bool available;
    private int index;
    private int top;
    private int choice = 1;
    private bool drawFrame;
    private bool drawList;
    private (byte Key, int? Row)? picked;

    private VerticalMenuView List => vertical ??= new VerticalMenuView(text, menu, listClick);

    public ItemsRequest Request { get; private set; } = ItemsRequest.Closed;

    /// <summary>True from <see cref="Open"/> until <see cref="ItemsRequest.Closed"/> or <see cref="Close"/>.</summary>
    public bool IsOpen => flow is not null;

    /// <summary>The item of an <see cref="ItemsRequest.Use"/>.</summary>
    public int UseItem { get; private set; }

    /// <summary>viewchar.pas:417-440: the list starts at the first item with the frame to draw.</summary>
    public void Open(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        index = 0;
        top = 0;
        choice = 1;
        drawFrame = true;
        drawList = false;
        Request = ItemsRequest.None;
        flow = Run(canvas).GetEnumerator();
        Resume(canvas);
    }

    /// <summary>Ends the screen where it is, for a host that takes over (the fight's Use).</summary>
    public void Close()
    {
        flow = null;
        wait = Wait.None;
        Request = ItemsRequest.Closed;
    }

    /// <summary>The host has done what <see cref="Request"/> asked for.</summary>
    public void Continue(IndexedCanvas canvas)
    {
        if (wait == Wait.Request)
        {
            Resume(canvas);
        }
    }

    /// <summary>The list again after something outside the screen changed the member's items.</summary>
    public void Refresh(IndexedCanvas canvas)
    {
        if (wait != Wait.List || host.Rows.Count == 0)
        {
            return;
        }
        drawFrame = true;
        OpenList(canvas);
    }

    /// <summary>One key.</summary>
    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        switch (wait)
        {
            case Wait.List:
                if (List.PressKey(canvas, key, extended) is { } result)
                {
                    Picked(canvas, result);
                }
                break;
            case Wait.Question:
                if (menu.PressKey(canvas, key, extended) is { } answer)
                {
                    Answered(canvas, answer, menu.Menu.ExtendedKey);
                }
                break;
            case Wait.Target:
                TargetAnswered(canvas, prompt.PressKey(canvas, key, extended));
                break;
        }
    }

    /// <summary>A click at a character cell.</summary>
    public void PressClick(IndexedCanvas canvas, int column, int row, MenuClickContext context)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(context);
        switch (wait)
        {
            case Wait.List:
                if (List.PressClick(canvas, column, row, context) is { } result)
                {
                    Picked(canvas, result);
                }
                break;
            case Wait.Question:
                if (menu.PressClick(canvas, column, row, context) is { } click)
                {
                    Answered(canvas, click.Value, click.Extended);
                }
                break;
            case Wait.Target:
                TargetAnswered(canvas, prompt.PressClick(canvas, column, row));
                break;
        }
    }

    /// <summary>Time passes: a message's pause runs out.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (wait != Wait.Message)
        {
            return;
        }
        pause.Advance(canvas, elapsedMilliseconds);
        if (!pause.IsWaiting)
        {
            Resume(canvas);
        }
    }

    private void Resume(IndexedCanvas canvas)
    {
        wait = Wait.None;
        Request = ItemsRequest.None;
        var running = flow;
        if (running is not null && !running.MoveNext() && ReferenceEquals(flow, running))
        {
            flow = null;
            Request = ItemsRequest.Closed;
        }
    }

    private void Picked(IndexedCanvas canvas, VerticalMenuResult result)
    {
        choice = menu.Menu.SelectedChoice;
        index = List.Index;
        top = List.Top;
        picked = (result.Key, result.Row);
        Resume(canvas);
    }

    private void Answered(IndexedCanvas canvas, byte answer, bool extended)
    {
        if (extended)
        {
            // YesNoMenu asks again on Escape or an arrow (menucore.pas:742-752).
            menu.OpenYesNo(canvas, question.Query, question.Default);
            return;
        }
        yes = answer == 0;
        Resume(canvas);
    }

    private void TargetAnswered(IndexedCanvas canvas, PartyTargetAnswer answer)
    {
        if (answer == PartyTargetAnswer.None && prompt.IsOpen)
        {
            return;
        }
        targetAnswer = answer;
        Resume(canvas);
    }

    private void Ask(IndexedCanvas canvas, string query, int byDefault)
    {
        question = (query, byDefault);
        menu.OpenYesNo(canvas, query, byDefault);
        wait = Wait.Question;
    }

    // charhlp.pas:PrintBottomLine.
    private void BottomLine(IndexedCanvas canvas, string message)
    {
        pause.TextDelay = host.TextDelay;
        PartyRosterPanel.PrintBottomLine(canvas, pause, message);
        wait = Wait.Message;
    }

    private void Pause()
    {
        pause.TextDelay = host.TextDelay;
        pause.PauseOnly();
        wait = Wait.Message;
    }

    // TextRend.DisplayMessageWindow(1, 21, 38, 22, Yellow, Black, True, text).
    private void Say(IndexedCanvas canvas, string message) =>
        new MessageWindow(text).Print(canvas, 1, 21, 38, 22, Yellow, 0, true, message);

    private static void ClearLines(IndexedCanvas canvas) => CanvasText.ClearRect(canvas, 1, 21, 38, 22);

    private void OpenList(IndexedCanvas canvas)
    {
        var rows = host.Rows.Select(row => new VerticalMenuRow(row, false)).ToArray();
        var table = menu.Menu;
        Array.Fill(table.Ordinals, (byte)255);
        byte count = 0;
        foreach (var word in Offered())
        {
            table.AppendChoice((byte)word, ref count);
        }
        if (drawFrame)
        {
            var member = host.Party[host.CurrentIndex];
            host.DrawListFrame(canvas);
            panel.DisplayCreatureName(canvas, member, 1, 1, true, host.Interface);
            text.DisplayString(canvas, member.Name.Length + 4, 1, LightGreen, 0, Label);
            text.DisplayString(canvas, 1, 3, White, 0, ReadyItemLabel);
        }
        index = Math.Min(index, rows.Length - 1);
        table.SelectedChoice = choice;
        wait = Wait.List;
        List.Open(canvas, "", Words, rows, 1, 5, 38, 22, true, 8, top, index, drawFrame || drawList);
        drawFrame = false;
        drawList = false;
    }

    // viewchar.pas:452-470: the words that apply. Deposit is the vault's, Drop everyone else's; Sell and Id are the shop's and the temple's.
    private IEnumerable<ItemWord> Offered()
    {
        var offer = host.Offer;
        var shop = host.Interface == InterfaceState.ShopTemple;
        yield return ItemWord.Ready;
        if (offer.MayUse)
        {
            yield return ItemWord.Use;
        }
        if (offer.MayTrade)
        {
            yield return ItemWord.Trade;
        }
        yield return host.Interface == InterfaceState.InVault ? ItemWord.Deposit : ItemWord.Drop;
        if (host.Rows.Count < 16)
        {
            yield return ItemWord.Halve;
        }
        yield return ItemWord.Join;
        if (shop && offer.MayTrade)
        {
            yield return ItemWord.Sell;
        }
        if (shop)
        {
            yield return ItemWord.Id;
        }
        yield return ItemWord.Exit;
    }

    // The loop of UseItemMenu: it ends on Exit or Escape, or when the member has no items.
    private IEnumerable<bool> Run(IndexedCanvas canvas)
    {
        while (host.Rows.Count > 0)
        {
            picked = null;
            OpenList(canvas);
            while (picked is null)
            {
                yield return true;
            }
            var (key, row) = picked.Value;
            var count = host.Rows.Count;
            if (key == Escape || key == (byte)ItemWord.Exit || row is not { } item || item >= count)
            {
                yield break;
            }
            foreach (var step in Choice(canvas, (ItemWord)key, item))
            {
                yield return step;
            }
            host.Recalculate();
            // viewchar.pas:563-565: when the number of items changed (Halve, Join, Drop, Trade), the list is drawn again.
            drawList = host.Rows.Count != count;
        }
    }

    private IEnumerable<bool> Choice(IndexedCanvas canvas, ItemWord word, int item)
    {
        switch (word)
        {
            case ItemWord.Ready:
                foreach (var message in host.Ready(item))
                {
                    BottomLine(canvas, message);
                    yield return true;
                }
                break;
            case ItemWord.Use:
                if (!host.Item(item).Equipped)
                {
                    BottomLine(canvas, MustBeReadied);
                    yield return true;
                }
                else if (host.IsUsable(item))
                {
                    UseItem = item;
                    Request = ItemsRequest.Use;
                    wait = Wait.Request;
                    yield return true;
                    drawFrame = true;
                }
                break;
            case ItemWord.Id:
                foreach (var step in IdentifyFlow(canvas, item))
                {
                    yield return step;
                }
                break;
            case ItemWord.Halve:
                if (!host.Halve(item))
                {
                    BottomLine(canvas, CannotHalve);
                    yield return true;
                }
                break;
            case ItemWord.Join:
                host.Join(item);
                break;
            default:
                foreach (var step in AvailFlow(canvas, item))
                {
                    yield return step;
                }
                if (word == ItemWord.Trade)
                {
                    if (available)
                    {
                        foreach (var step in TradeFlow(canvas, item))
                        {
                            yield return step;
                        }
                    }
                    drawFrame = true;
                }
                else if (available)
                {
                    var next = word switch
                    {
                        ItemWord.Deposit => DepositFlow(canvas, item),
                        ItemWord.Sell => SellFlow(canvas, item),
                        _ => DropFlow(canvas, item),
                    };
                    foreach (var step in next)
                    {
                        yield return step;
                    }
                }
                break;
        }
    }

    // viewchar.pas:398-415 CheckItemAvail; the answer is left in available.
    private IEnumerable<bool> AvailFlow(IndexedCanvas canvas, int item)
    {
        available = false;
        switch (ItemStackRules.CheckRemoval(host.Item(item), host.IsReadable(item)))
        {
            case ItemRemovalAvailability.MustUnready:
                BottomLine(canvas, MustBeUnreadied);
                yield return true;
                break;
            case ItemRemovalAvailability.Available:
                available = true;
                break;
            default:
                var member = host.Party[host.CurrentIndex];
                panel.DisplayCreatureName(canvas, member, 1, 21, false, host.Interface);
                var window = new MessageWindow(text) { Column = member.Name.Length + 2, Row = 21 };
                window.Print(canvas, 1, 21, 38, 22, Yellow, 0, false, ScribeMessage);
                Ask(canvas, CastScreen.LoseQuery, No);
                yield return true;
                available = yes;
                break;
        }
        ClearLines(canvas);
    }

    // viewchar.pas:682-703 ItemTradeMenu and charhlp.pas:1657-1720 SelectChar: the interface is drawn, a member is chosen, and the item
    // goes to them if they can carry it. The cursor starts on the member last traded to (viewchar.pas:685-692).
    private IEnumerable<bool> TradeFlow(IndexedCanvas canvas, int item)
    {
        Request = ItemsRequest.Redraw;
        wait = Wait.Request;
        yield return true;
        var cursor = host.TradeTarget;
        do
        {
            host.ShowTarget(canvas, cursor);
            prompt.Open(canvas, TradeQuery);
            targetAnswer = PartyTargetAnswer.None;
            wait = Wait.Target;
            yield return true;
            var members = host.Party.Count;
            if (targetAnswer == PartyTargetAnswer.Next)
            {
                cursor = cursor + 1 >= members ? 0 : cursor + 1;
            }
            else if (targetAnswer == PartyTargetAnswer.Previous)
            {
                cursor = cursor <= 0 ? members - 1 : cursor - 1;
            }
        }
        while (targetAnswer is PartyTargetAnswer.Previous or PartyTargetAnswer.Next or PartyTargetAnswer.None);
        chosenMember = targetAnswer == PartyTargetAnswer.Select ? cursor : -1;
        if (chosenMember < 0)
        {
            yield break;
        }
        host.TradeTarget = chosenMember;
        if (!host.Give(item, chosenMember))
        {
            BottomLine(canvas, Overloaded);
            yield return true;
        }
    }

    // The Drop choice: the item, its warning, and the question; Yes removes it.
    private IEnumerable<bool> DropFlow(IndexedCanvas canvas, int item)
    {
        Say(canvas, DropYour + host.Name(item) + GoneForever);
        Ask(canvas, CastScreen.LoseQuery, No);
        yield return true;
        if (yes)
        {
            host.Drop(item);
        }
        ClearLines(canvas);
    }

    // viewchar.pas:480-505: in the vault the item is left there and taken off the member.
    private IEnumerable<bool> DepositFlow(IndexedCanvas canvas, int item)
    {
        if (host.Interface != InterfaceState.InVault)
        {
            yield break;
        }
        Say(canvas, DropYour + host.Name(item) + LeftInVault);
        Pause();
        yield return true;
        host.Deposit(item);
    }

    // viewchar.pas:832-867: half the item's value (times the quantity), for a yes to "is it a deal?".
    private IEnumerable<bool> SellFlow(IndexedCanvas canvas, int item)
    {
        Say(canvas, SellOfferPrefix + host.SalePrice(item) + host.SaleCurrencyText + host.Name(item));
        Ask(canvas, DealQuery, Yes);
        yield return true;
        if (yes)
        {
            BottomLine(canvas, SoldText);
            yield return true;
            if (host.Sell(item))
            {
                BottomLine(canvas, OverloadPoolText);
                yield return true;
            }
        }
        ClearLines(canvas);
    }

    // viewchar.pas:869-905: 100 steel from the member, or from the member and the pool, to learn what the item is.
    private IEnumerable<bool> IdentifyFlow(IndexedCanvas canvas, int item)
    {
        var paid = false;
        Say(canvas, host.IdentifyOffer + host.Name(item));
        Ask(canvas, DealQuery, Yes);
        yield return true;
        if (yes)
        {
            paid = host.PayIdentify();
            if (!paid)
            {
                BottomLine(canvas, NotEnoughMoneyText);
                yield return true;
            }
        }
        if (paid)
        {
            if (!host.HasHiddenName(item))
            {
                Say(canvas, IdentifyNoNewsText + host.Name(item));
            }
            else
            {
                host.Identify(item);
                Say(canvas, IdentifyKindText + host.Name(item));
                Pause();
                yield return true;
                drawFrame = true;
            }
            Pause();
            yield return true;
        }
        ClearLines(canvas);
    }
}
