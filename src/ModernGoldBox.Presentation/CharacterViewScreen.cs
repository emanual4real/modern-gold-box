using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>What a <see cref="CharacterViewScreen"/> asks its host to do before <see cref="CharacterViewScreen.Continue"/>.</summary>
public enum CharacterViewRequest
{
    /// <summary>Nothing: the screen is taking input or showing a message.</summary>
    None,

    /// <summary>Draw the interface again (charhlp.pas:DisplayNoncombatInterface).</summary>
    Redraw,

    /// <summary>Run the current member's item list (<see cref="ItemsScreen"/>).</summary>
    Items,

    /// <summary>List the current member's memorized spells.</summary>
    Spells,

    /// <summary>The screen is over.</summary>
    Closed,
}

/// <summary>The viewed member of one game.</summary>
public interface ICharacterViewHost
{
    IReadOnlyList<IPartyMember> Party { get; }

    int CurrentIndex { get; }

    InterfaceState Interface { get; }

    byte TextDelay { get; }

    ViewCharacterOffer Offer { get; }

    /// <summary>viewchar.pas:DisplayChar, frame and all.</summary>
    void DrawSheet(IndexedCanvas canvas);

    /// <summary>viewchar.pas:PrintMoney, the sheet's money box alone.</summary>
    void DrawMoney(IndexedCanvas canvas);

    /// <summary>The money box's columns, on rows 9 to 15.</summary>
    (int Left, int Right) MoneyBox => (CharacterSheetLayout.Standard.MoneyLeft, CharacterSheetLayout.Standard.MoneyRight);

    /// <summary>The coins the member holds, in the list's order; each is named to <see cref="DropCoins"/> by its place here.</summary>
    IReadOnlyList<SheetMoney> Coins { get; }

    void DropCoins(int coin, ushort amount);

    /// <summary>Gives coins to another member; false when they cannot carry them.</summary>
    bool TradeCoins(int coin, int member, ushort amount);

    /// <summary>The member the last trade went to; the next list starts there.</summary>
    int TradeTarget { get; set; }

    /// <summary>The party list with <paramref name="member"/> highlighted.</summary>
    void ShowTarget(IndexedCanvas canvas, int member);

    /// <summary>viewchar.pas:PaladinLayOnHands on a member; the bottom-line message.</summary>
    string LayOnHands(int member);

    /// <summary>viewchar.pas:PaladinCureDisease on a member; the bottom-line message.</summary>
    string CureDisease(int member);
}

/// <summary>
/// View Character: viewchar.pas:ViewCharMenu (DKK 315-396) with TradeTreasureMenu (907-992), DropMoneyMenu (994-1080),
/// PaladinLayOnHands and PaladinCureDisease (1200-1234), and money.pas:InputNumberMax (134-181), built from DKK's screen. Each Pascal
/// procedure waits on a menu, so each is an iterator that yields at a wait and is resumed by the answer. The host feeds it keys, clicks
/// and time, and after each looks at <see cref="Request"/>.
/// </summary>
public sealed class CharacterViewScreen(CanvasText text, ICharacterViewHost host)
{
    public const string SelectCoinQuery = "select type of coin ";
    public const string SelectWord = "Select";
    public const string TradeToQuery = "trade to?";
    public const string HealQuery = "Heal whom?";
    public const string CureQuery = "Cure whom?";
    public const string HowMuch = "How much ";
    public const string TradeAmountText = "will you trade? ";
    public const string DropAmountText = "will you drop? ";
    public const string DepositAmountText = "will you deposit? ";

    private const byte LightGreen = 10;
    private const byte White = 15;
    private const byte Up = 72;
    private const byte Down = 80;
    private const int MessageRow = 24;

    private enum Wait
    {
        None,
        Menu,
        List,
        Amount,
        Target,
        Message,
        Request,
    }

    private readonly ViewCharacterMenu words = new(text);
    private readonly HorizontalMenuView menu = new(text, new HorizontalMenu());
    private readonly MenuClickContext listClick = new() { Interface = InterfaceState.Camping };
    private readonly MessagePause pause = new(text);
    private readonly PartyTargetPrompt prompt = new(text);
    private VerticalMenuView? vertical;
    private IEnumerator<bool>? flow;
    private Wait wait;
    private ViewCharacterWord? word;
    private PartyTargetAnswer targetAnswer;
    private int chosenMember;
    private int chosenCoin;
    private BoundedNumberInput? input;
    private string amountQuery = "";
    private ushort amount;

    private VerticalMenuView List => vertical ??= new VerticalMenuView(text, menu, listClick);

    public CharacterViewRequest Request { get; private set; } = CharacterViewRequest.Closed;

    /// <summary>True until <see cref="CharacterViewRequest.Closed"/>.</summary>
    public bool IsOpen => flow is not null;

    /// <summary>True while the sheet's own menu is up.</summary>
    public bool OnMenu => wait == Wait.Menu;

    /// <summary>The sheet and its menu; a new View starts on the first word.</summary>
    public void Open(IndexedCanvas canvas)
    {
        words.ResetChoice();
        Start(canvas, ViewFlow(canvas));
    }

    /// <summary>
    /// The coin list of Drop (or Deposit) alone, which the town menus call. viewchar.pas:DropMoneyMenu (DKK 994-1080): on the sheet the
    /// list is in the money box; else (the vault, vault.pas:64-66) it is in the lower window and nothing else is drawn.
    /// </summary>
    public void OpenDropMoney(IndexedCanvas canvas, bool onSheet = true) => Start(canvas, DropFlow(canvas, onSheet));

    /// <summary>The host has done what <see cref="Request"/> asked for.</summary>
    public void Continue(IndexedCanvas canvas)
    {
        if (wait == Wait.Request)
        {
            Resume(canvas);
        }
    }

    /// <summary>The sheet again after something outside the screen changed the member.</summary>
    public void Refresh(IndexedCanvas canvas)
    {
        if (wait != Wait.Menu)
        {
            return;
        }
        host.DrawSheet(canvas);
        words.Open(canvas, host.Offer);
    }

    /// <summary>One key.</summary>
    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        switch (wait)
        {
            case Wait.Menu:
                Chosen(canvas, words.PressKey(canvas, key, extended));
                break;
            case Wait.List:
                if (List.PressKey(canvas, key, extended) is { } result)
                {
                    Picked(canvas, result);
                }
                break;
            case Wait.Amount when !extended:
                AmountKey(canvas, key);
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
            case Wait.Menu:
                Chosen(canvas, words.PressClick(canvas, column, row));
                break;
            case Wait.List:
                if (List.PressClick(canvas, column, row, context) is { } result)
                {
                    Picked(canvas, result);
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

    private void Start(IndexedCanvas canvas, IEnumerable<bool> steps)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        flow = steps.GetEnumerator();
        Resume(canvas);
    }

    private void Resume(IndexedCanvas canvas)
    {
        wait = Wait.None;
        Request = CharacterViewRequest.None;
        var running = flow;
        if (running is not null && !running.MoveNext() && ReferenceEquals(flow, running))
        {
            flow = null;
            Request = CharacterViewRequest.Closed;
        }
    }

    private void Chosen(IndexedCanvas canvas, ViewCharacterWord? chosen)
    {
        if (chosen is null)
        {
            return;
        }
        word = chosen;
        Resume(canvas);
    }

    private void Picked(IndexedCanvas canvas, VerticalMenuResult result)
    {
        chosenCoin = result.Key == 0 && result.Row is { } row ? row : -1;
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

    private bool Ask(CharacterViewRequest request)
    {
        Request = request;
        wait = Wait.Request;
        return true;
    }

    // charhlp.pas:PrintBottomLine.
    private void BottomLine(IndexedCanvas canvas, string message)
    {
        pause.TextDelay = host.TextDelay;
        PartyRosterPanel.PrintBottomLine(canvas, pause, message);
        wait = Wait.Message;
    }

    // viewchar.pas:315-396: the sheet, its menu, the chosen word, and again until Exit.
    private IEnumerable<bool> ViewFlow(IndexedCanvas canvas)
    {
        while (host.CurrentIndex >= 0)
        {
            host.DrawSheet(canvas);
            word = null;
            words.Open(canvas, host.Offer);
            while (word is null)
            {
                wait = Wait.Menu;
                yield return true;
            }
            switch (word)
            {
                case ViewCharacterWord.Exit:
                    yield break;
                case ViewCharacterWord.Items:
                    yield return Ask(CharacterViewRequest.Items);
                    break;
                case ViewCharacterWord.Spells:
                    yield return Ask(CharacterViewRequest.Spells);
                    break;
                case ViewCharacterWord.Trade:
                    foreach (var step in TradeFlow(canvas))
                    {
                        yield return step;
                    }
                    break;
                case ViewCharacterWord.Deposit or ViewCharacterWord.Drop:
                    foreach (var step in DropFlow(canvas))
                    {
                        yield return step;
                    }
                    break;
                default:
                    var heal = word == ViewCharacterWord.Heal;
                    yield return Ask(CharacterViewRequest.Redraw);
                    foreach (var step in ChooseMemberFlow(canvas, heal ? HealQuery : CureQuery, 0))
                    {
                        yield return step;
                    }
                    // DECIDED (user, 2026-12-29): Cure cures; viewchar.pas:1229-1233 does nothing with the answer.
                    if (chosenMember >= 0)
                    {
                        BottomLine(canvas, heal ? host.LayOnHands(chosenMember) : host.CureDisease(chosenMember));
                        yield return true;
                    }
                    break;
            }
        }
    }

    // charhlp.pas:1657-1720 SelectChar: Select chooses the member at the cursor, Escape none (chosenMember -1).
    private IEnumerable<bool> ChooseMemberFlow(IndexedCanvas canvas, string question, int start)
    {
        var cursor = start;
        do
        {
            host.ShowTarget(canvas, cursor);
            prompt.Open(canvas, question);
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
    }

    // The coin list, in the box beside the stats or the lower window; the chosen place is left in chosenCoin, -1 for none.
    private IEnumerable<bool> CoinFlow(IndexedCanvas canvas, bool trade, bool onSheet = true)
    {
        if (onSheet)
        {
            host.DrawMoney(canvas);
        }
        var (left, right) = host.MoneyBox;
        // Both forms of the drop list pad to the money box's width.
        var width = right - left + 1;
        var (top, bottom) = (9, 15);
        if (!onSheet)
        {
            (left, right, top, bottom) = (1, 38, 17, 22);
        }
        var rows = host.Coins.Select(coin =>
        {
            var number = coin.Amount.ToString();
            var gap = trade ? width - 5 - coin.Name.Length : width - 1 - coin.Name.Length - number.Length;
            return new VerticalMenuRow(coin.Name + new string(' ', Math.Max(gap, 0)) + number, false);
        }).ToArray();
        chosenCoin = -1;
        if (rows.Length == 0)
        {
            yield break;
        }
        menu.Menu.EnableChoices(trade ? (byte)0 : (byte)1);
        menu.Menu.SelectedChoice = 1;
        wait = Wait.List;
        if (List.Open(canvas, SelectCoinQuery, SelectWord, rows, left, top, right, bottom, true, trade ? 0 : 1, 0, 0, true) is null)
        {
            yield return true;
        }
        if (chosenCoin >= host.Coins.Count)
        {
            chosenCoin = -1;
        }
    }

    // money.pas:134-181 InputNumberMax: the question on the bottom line, digits in white; Escape gives 0.
    private IEnumerable<bool> AmountFlow(IndexedCanvas canvas, long held, string action)
    {
        var coin = host.Coins[chosenCoin];
        amountQuery = HowMuch + coin.Name + " " + action;
        CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
        text.DisplayString(canvas, 0, MessageRow, LightGreen, 0, amountQuery);
        input = new BoundedNumberInput((ushort)Math.Min(held, ushort.MaxValue));
        wait = Wait.Amount;
        yield return true;
    }

    // A digit adds (a number above the maximum becomes the maximum), backspace takes one off, Enter or Escape ends.
    // PORT DEFECT: money.pas:134-181 backspace blanks the column after the last digit, so the digit taken off stays on screen; the
    // screen redraws the text (the intent), as the player has no use for the stale digit.
    private void AmountKey(IndexedCanvas canvas, char key)
    {
        if (key == '\b')
        {
            input!.Backspace();
        }
        else
        {
            input!.Type(key);
        }
        CanvasText.ClearRect(canvas, amountQuery.Length, MessageRow, 39, MessageRow);
        text.DisplayString(canvas, amountQuery.Length, MessageRow, White, 0, input.Text);
        if (key is '\r' or '\n' or '\u001b')
        {
            amount = input.Confirm(canceled: key == '\u001b');
            CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
            Resume(canvas);
        }
    }

    // viewchar.pas:994-1080: choose a coin, say how much, drop it; again while coins are left.
    private IEnumerable<bool> DropFlow(IndexedCanvas canvas, bool onSheet = true)
    {
        do
        {
            foreach (var step in CoinFlow(canvas, false, onSheet))
            {
                yield return step;
            }
            if (chosenCoin < 0)
            {
                yield break;
            }
            var action = host.Interface == InterfaceState.InVault ? DepositAmountText : DropAmountText;
            foreach (var step in AmountFlow(canvas, host.Coins[chosenCoin].Amount, action))
            {
                yield return step;
            }
            host.DropCoins(chosenCoin, amount);
        }
        while (host.Coins.Count > 0);
    }

    // viewchar.pas:907-992: choose who to trade to, then the coins to give them; Escape on the member ends it.
    private IEnumerable<bool> TradeFlow(IndexedCanvas canvas)
    {
        while (true)
        {
            yield return Ask(CharacterViewRequest.Redraw);
            foreach (var step in ChooseMemberFlow(canvas, TradeToQuery, host.TradeTarget))
            {
                yield return step;
            }
            if (chosenMember < 0)
            {
                yield break;
            }
            host.TradeTarget = chosenMember;
            host.DrawSheet(canvas);
            while (true)
            {
                foreach (var step in CoinFlow(canvas, true))
                {
                    yield return step;
                }
                if (chosenCoin < 0)
                {
                    // previous = nil: the inner loop ends and the member is asked for again.
                    break;
                }
                foreach (var step in AmountFlow(canvas, host.Coins[chosenCoin].Amount, TradeAmountText))
                {
                    yield return step;
                }
                if (host.TradeTarget != host.CurrentIndex && !host.TradeCoins(chosenCoin, host.TradeTarget, amount))
                {
                    BottomLine(canvas, ItemsScreen.Overloaded);
                    yield return true;
                }
                // viewchar.pas:975-986: the trade ends the whole menu when no coins are left.
                if (host.Coins.Count == 0)
                {
                    yield break;
                }
            }
        }
    }
}
