using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>The words of the treasure menu, numbered by their place in <see cref="TreasureScreen.Words"/>.</summary>
public enum TreasureCommand : byte
{
    View,
    Take,
    Pool,
    Share,
    Detect,
    Exit,
}

/// <summary>A coin type still in the treasure.</summary>
/// <param name="Id">The game's own number for the coin.</param>
/// <param name="Label">The list row, the name and the amount.</param>
/// <param name="Maximum">The most that may be typed.</param>
/// <param name="Prompt">The "how much will you take?" question.</param>
public readonly record struct TreasureCoin(int Id, string Label, ushort Maximum, string Prompt);

/// <summary>A game's captions.</summary>
public sealed record TreasureTexts(string TakeQuery, string CoinQuery, string ItemQuery, string LeftNotice, string LeftQuestion);

/// <summary>What a <see cref="TreasureScreen"/> asks its host to do before <see cref="TreasureScreen.Continue"/>.</summary>
public enum TreasureRequest
{
    /// <summary>Nothing: the screen is taking input or showing a message.</summary>
    None,

    /// <summary>Show the current member's character sheet.</summary>
    View,

    /// <summary>Cast Detect Magic.</summary>
    Detect,

    /// <summary>Draw the loot interface again (charhlp.pas:DisplayNoncombatInterface).</summary>
    Redraw,

    /// <summary>The screen is over.</summary>
    Closed,
}

/// <summary>The treasure and the party of one game, and the parts of the screen it draws itself.</summary>
public interface ITreasureHost
{
    TreasureTexts Texts { get; }

    bool HasCoins { get; }

    bool HasItems { get; }

    /// <summary>postcbt.pas:LootMenu (CoK 466-486, DKK 436-449): whether the menu offers the word.</summary>
    bool Offers(TreasureCommand command);

    /// <summary>The coins left, in the list's order.</summary>
    IReadOnlyList<TreasureCoin> Coins { get; }

    /// <summary>The treasure items' names, in the list's order.</summary>
    IReadOnlyList<string> ItemRows { get; }

    /// <summary>Gives coins to the current member; the bottom-line message when it is refused.</summary>
    string? TakeCoins(int id, ushort amount);

    /// <summary>Gives an item to the current member; the bottom-line message when it is refused.</summary>
    string? TakeItem(int index);

    void Pool();

    void Share();

    int PartyCount { get; }

    int CurrentIndex { get; }

    /// <summary>viewchar.pas:SelectAdjacentCharacter: 72 (Up) or 80 (Down).</summary>
    void SelectAdjacent(byte key);

    void SelectMember(int index);

    /// <summary>The roster a click can pick a member from.</summary>
    PartyPanelBounds RosterArea { get; }

    /// <summary>
    /// The leave question is a command row on which Up and Down change the character (CoK eclmenu.pas:947-951), not a Yes/No menu that
    /// takes only Yes or No (DKK postcbt.pas:474).
    /// </summary>
    bool LeaveQuestionChangesCharacter { get; }

    /// <summary>How long a bottom-line message stays.</summary>
    double MessageMilliseconds { get; }

    /// <summary>The window frame behind a coin or item list.</summary>
    void DrawWindow(IndexedCanvas canvas);

    /// <summary>The party list after a change of member or money.</summary>
    void DrawRoster(IndexedCanvas canvas);
}

/// <summary>
/// The treasure menu and its Take menus: postcbt.pas:LootMenu, LootTakeMenu, LootTakeItemMenu and LootTakeItemSelection (CoK 334-517,
/// DKK 294-480) with money.pas:TakeMoneyMenu (CoK 462-526, DKK 359-424), built from DKK's screen. Each Pascal procedure waits on a menu,
/// so each is an iterator that yields at a wait and is resumed by the answer. The host feeds it keys, clicks and time, and after each
/// looks at <see cref="Request"/>.
/// </summary>
public sealed class TreasureScreen(CanvasText text, InterfaceState interfaceState, ITreasureHost host)
{
    public const string Words = "View Take Pool Share Detect Exit";
    public const string MoneyItemsWords = "Money Items Exit";
    public const string TakeWord = "Take";
    public const string SelectWord = "Select";

    private const byte LightGreen = 10;
    private const byte White = 15;
    private const byte Up = 72;
    private const byte Down = 80;
    private const byte Escape = 27;
    private const int MessageRow = 24;

    private enum Wait
    {
        None,
        Row,
        Question,
        List,
        Amount,
        Message,
        Request,
    }

    private readonly HorizontalMenuView menu = new(text, new HorizontalMenu());
    private readonly MenuClickContext listClick = new() { Interface = interfaceState };
    private VerticalMenuView? vertical;
    private IEnumerator<bool>? flow;
    private Wait wait;
    private byte answer;
    private bool extended;
    private int clickedMember = -1;
    private int listRow = -1;
    private BoundedNumberInput? input;
    private string amountPrompt = "";
    private ushort amount;
    private double messageLeft;
    private int menuChoice = 1;

    private VerticalMenuView List => vertical ??= new VerticalMenuView(text, menu, listClick);

    public TreasureRequest Request { get; private set; } = TreasureRequest.Closed;

    /// <summary>True from <see cref="Open"/> or one of the Take entries until <see cref="TreasureRequest.Closed"/>.</summary>
    public bool IsOpen => flow is not null;

    /// <summary>True while a coin or item list, or the amount line, is up: the window frame is behind it rather than the loot interface.</summary>
    public bool OverWindow { get; private set; }

    /// <summary>True while a bottom-line message holds the input.</summary>
    public bool ShowingMessage => wait == Wait.Message;

    /// <summary>True while a list is on screen.</summary>
    public bool ListShown => wait == Wait.List || (wait is Wait.Amount or Wait.Message && OverWindow);

    /// <summary>The list's window in character cells, when a list is on screen.</summary>
    public (int Left, int Top, int Right, int Bottom)? ListWindow { get; private set; }

    /// <summary>True while the leave question is up: its notice is in rows 17 to 22.</summary>
    public bool AskingToLeave { get; private set; }

    /// <summary>True while the treasure or Take menu waits, which play the picture (DKK postcbt.pas:372, 450).</summary>
    public bool AnimatesPicture => wait == Wait.Row && !OverWindow;

    /// <summary>The treasure menu, with the leave question behind Exit.</summary>
    public void Open(IndexedCanvas canvas)
    {
        menuChoice = 1;
        Start(canvas, MenuFlow(canvas));
    }

    /// <summary>The Take menu alone (vault.pas:60-62 calls postcbt.pas:LootTakeMenu).</summary>
    public void OpenTake(IndexedCanvas canvas) => Start(canvas, TakeFlow(canvas));

    /// <summary>money.pas:TakeMoneyMenu alone, which the shop and the temple call.</summary>
    public void OpenTakeMoney(IndexedCanvas canvas) => Start(canvas, TakeMoneyFlow(canvas));

    /// <summary>The host has done what <see cref="Request"/> asked for.</summary>
    public void Continue(IndexedCanvas canvas)
    {
        if (wait == Wait.Request)
        {
            Resume(canvas);
        }
    }

    /// <summary>One key.</summary>
    public void PressKey(IndexedCanvas canvas, char key, bool extendedKey)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        switch (wait)
        {
            case Wait.Row:
            case Wait.Question:
                if (menu.PressKey(canvas, key, extendedKey) is { } value)
                {
                    answer = value;
                    extended = menu.Menu.ExtendedKey;
                    clickedMember = -1;
                    Resume(canvas);
                }
                break;
            case Wait.List:
                if (List.PressKey(canvas, key, extendedKey) is { } picked)
                {
                    Picked(canvas, picked);
                }
                break;
            case Wait.Amount:
                if (!extendedKey)
                {
                    AmountKey(canvas, key);
                }
                break;
        }
    }

    /// <summary>A click at a character cell.</summary>
    public void PressClick(IndexedCanvas canvas, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        var context = new MenuClickContext
        {
            Interface = interfaceState,
            PartyCount = host.PartyCount,
            CurrentIndex = host.CurrentIndex,
            PartyPanel = (host.RosterArea.Left, host.RosterArea.Right, host.RosterArea.Top, host.RosterArea.Bottom),
        };
        switch (wait)
        {
            case Wait.Row:
            case Wait.Question:
                if (menu.PressClick(canvas, column, row, context) is not { } click)
                {
                    return;
                }
                if (wait == Wait.Question && click.Extended)
                {
                    // A question takes Yes or No only and is asked again.
                    menu.OpenYesNo(canvas, "", 0);
                    return;
                }
                answer = click.Value;
                extended = click.Extended;
                clickedMember = click.PartyIndex ?? -1;
                Resume(canvas);
                break;
            case Wait.List:
                if (List.PressClick(canvas, column, row, context) is { } picked)
                {
                    Picked(canvas, picked);
                }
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
        messageLeft -= elapsedMilliseconds;
        if (messageLeft > 0)
        {
            return;
        }
        CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
        Resume(canvas);
    }

    private void Start(IndexedCanvas canvas, IEnumerable<bool> steps)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        OverWindow = false;
        AskingToLeave = false;
        flow = steps.GetEnumerator();
        Resume(canvas);
    }

    private void Resume(IndexedCanvas canvas)
    {
        wait = Wait.None;
        Request = TreasureRequest.None;
        if (flow is not null && flow.MoveNext())
        {
            return;
        }
        flow = null;
        wait = Wait.None;
        Request = TreasureRequest.Closed;
    }

    private bool Ask(TreasureRequest request)
    {
        Request = request;
        wait = Wait.Request;
        return true;
    }

    private void Picked(IndexedCanvas canvas, VerticalMenuResult result)
    {
        listRow = result.Key == 0 && result.Row is { } row ? row : -1;
        Resume(canvas);
    }

    private void OpenRow(IndexedCanvas canvas, string query, string words, int choices, int selected)
    {
        CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
        menu.Menu.EnableChoices((byte)(choices - 1));
        menu.Menu.SelectedChoice = selected;
        menu.Open(canvas, query, words, allowExitKeys: true);
        wait = Wait.Row;
    }

    private bool OpenList(
        IndexedCanvas canvas, string query, string word, IReadOnlyList<string> rows, (int Left, int Top, int Right, int Bottom) window,
        int choices, int top, int index)
    {
        listRow = -1;
        ListWindow = window;
        menu.Menu.EnableChoices((byte)choices);
        menu.Menu.SelectedChoice = 1;
        wait = Wait.List;
        var immediate = List.Open(
            canvas, query, word, rows.Select(row => new VerticalMenuRow(row, false)).ToArray(), window.Left, window.Top, window.Right,
            window.Bottom, true, choices, top, index, true);
        return immediate is null;
    }

    // charhlp.pas:PrintBottomLine: light green on the message row, then a pause.
    private bool ShowMessage(IndexedCanvas canvas, string message)
    {
        CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
        text.DisplayString(canvas, 0, MessageRow, LightGreen, 0, message);
        messageLeft = host.MessageMilliseconds;
        wait = Wait.Message;
        return true;
    }

    // money.pas:134-181 InputNumberMax: a digit adds (a number above the maximum becomes the maximum), backspace takes one off, Enter or
    // Escape ends, and Escape gives 0.
    private void AmountKey(IndexedCanvas canvas, char key)
    {
        var entry = input!;
        if (key == '\b')
        {
            entry.Backspace();
        }
        else
        {
            entry.Type(key);
        }
        CanvasText.ClearRect(canvas, amountPrompt.Length, MessageRow, 39, MessageRow);
        text.DisplayString(canvas, amountPrompt.Length, MessageRow, White, 0, entry.Text);
        if (key is '\r' or '\n' or (char)Escape)
        {
            amount = entry.Confirm(canceled: key == (char)Escape);
            input = null;
            CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
            Resume(canvas);
        }
    }

    private void OpenAmount(IndexedCanvas canvas, TreasureCoin coin)
    {
        CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
        text.DisplayString(canvas, 0, MessageRow, LightGreen, 0, coin.Prompt);
        amountPrompt = coin.Prompt;
        input = new BoundedNumberInput(coin.Maximum);
        amount = 0;
        wait = Wait.Amount;
    }

    // Selects the member clicked, or the one before or after with Up and Down; the roster is drawn again.
    private void ChangeMember(IndexedCanvas canvas)
    {
        if (clickedMember >= 0)
        {
            host.SelectMember(clickedMember);
        }
        else if (answer is Up or Down)
        {
            host.SelectAdjacent(answer);
        }
        host.DrawRoster(canvas);
    }

    // postcbt.pas:LootMenu (CoK 440-517, DKK 402-480).
    private IEnumerable<bool> MenuFlow(IndexedCanvas canvas)
    {
        while (true)
        {
            var offered = Enum.GetValues<TreasureCommand>().Where(host.Offers).ToArray();
            var table = menu.Menu;
            Array.Fill(table.Ordinals, (byte)255);
            byte count = 0;
            foreach (var command in offered)
            {
                table.AppendChoice((byte)command, ref count);
            }
            CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
            table.SelectedChoice = Math.Min(menuChoice, offered.Length);
            menu.Open(canvas, "", Words, allowExitKeys: true);
            wait = Wait.Row;
            yield return true;
            menuChoice = table.SelectedChoice;
            var picked = (TreasureCommand)answer;
            if (extended)
            {
                if (clickedMember >= 0 || answer != Escape)
                {
                    ChangeMember(canvas);
                    continue;
                }
                picked = TreasureCommand.Exit;
            }
            switch (picked)
            {
                case TreasureCommand.View:
                    yield return Ask(TreasureRequest.View);
                    break;
                case TreasureCommand.Take:
                    foreach (var step in TakeFlow(canvas))
                    {
                        yield return step;
                    }
                    yield return Ask(TreasureRequest.Redraw);
                    break;
                case TreasureCommand.Pool:
                    host.Pool();
                    host.DrawRoster(canvas);
                    break;
                case TreasureCommand.Share:
                    host.Share();
                    host.DrawRoster(canvas);
                    break;
                case TreasureCommand.Detect:
                    yield return Ask(TreasureRequest.Detect);
                    break;
                default:
                    if (!(host.HasCoins || host.HasItems))
                    {
                        yield break;
                    }
                    var goBack = false;
                    foreach (var step in LeaveQuestion(canvas, back => goBack = back))
                    {
                        yield return step;
                    }
                    if (!goBack)
                    {
                        yield break;
                    }
                    break;
            }
        }
    }

    // DECIDED (user, 2026-12-24, PC-6): the question starts on Yes in both games, as CoK's (postcbt.pas:499-508) does; DKK
    // (postcbt.pas:470-475) starts it on No.
    private IEnumerable<bool> LeaveQuestion(IndexedCanvas canvas, Action<bool> answered)
    {
        var window = new MessageWindow(text);
        window.Print(canvas, 1, 17, 38, 22, LightGreen, 0, true, host.Texts.LeftNotice);
        window.Print(canvas, 1, 17, 38, 22, White, 0, false, host.Texts.LeftQuestion);
        AskingToLeave = true;
        var selected = 1;
        while (true)
        {
            if (host.LeaveQuestionChangesCharacter)
            {
                OpenRow(canvas, "", HorizontalMenuView.YesNoOptions, 2, selected);
                yield return true;
                selected = menu.Menu.SelectedChoice;
                if (extended)
                {
                    // Escape waits for Yes or No.
                    if (clickedMember >= 0 || answer != Escape)
                    {
                        ChangeMember(canvas);
                    }
                    continue;
                }
            }
            else
            {
                CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
                menu.OpenYesNo(canvas, "", 0);
                wait = Wait.Question;
                yield return true;
            }
            break;
        }
        AskingToLeave = false;
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        answered(answer == 0);
    }

    // postcbt.pas:LootTakeMenu (CoK 406-438, DKK 359-398): with money and items both left, the menu asks which, until one of them is gone.
    private IEnumerable<bool> TakeFlow(IndexedCanvas canvas)
    {
        if (!host.HasCoins || !host.HasItems)
        {
            foreach (var step in host.HasCoins ? TakeMoneyFlow(canvas) : TakeItemFlow(canvas))
            {
                yield return step;
            }
            yield break;
        }
        var choice = 1;
        var done = false;
        while (!done)
        {
            OpenRow(canvas, host.Texts.TakeQuery, MoneyItemsWords, 3, choice);
            yield return true;
            choice = menu.Menu.SelectedChoice;
            if (extended)
            {
                if (clickedMember < 0 && answer == Escape)
                {
                    done = true;
                }
                else
                {
                    ChangeMember(canvas);
                }
            }
            else if (answer == 0)
            {
                foreach (var step in TakeMoneyFlow(canvas))
                {
                    yield return step;
                }
                yield return Ask(TreasureRequest.Redraw);
            }
            else if (answer == 1)
            {
                foreach (var step in TakeItemFlow(canvas))
                {
                    yield return step;
                }
            }
            else
            {
                done = true;
            }
            host.DrawRoster(canvas);
            done |= !host.HasCoins || !host.HasItems;
        }
    }

    // money.pas:TakeMoneyMenu: choose a coin, say how many, take it; again while there is money.
    private IEnumerable<bool> TakeMoneyFlow(IndexedCanvas canvas)
    {
        do
        {
            OverWindow = true;
            host.DrawWindow(canvas);
            var coins = host.Coins;
            listRow = -1;
            if (coins.Count > 0 &&
                OpenList(canvas, host.Texts.CoinQuery, SelectWord, coins.Select(coin => coin.Label).ToArray(), (2, 2, 15, 8), 1, 0, 0))
            {
                yield return true;
            }
            if (listRow < 0 || listRow >= coins.Count)
            {
                break;
            }
            var chosen = coins[listRow];
            OpenAmount(canvas, chosen);
            yield return true;
            if (host.TakeCoins(chosen.Id, amount) is { } refusal)
            {
                yield return ShowMessage(canvas, refusal);
            }
        }
        while (host.HasCoins);
        OverWindow = false;
    }

    // postcbt.pas:LootTakeItemMenu (CoK 369-404, DKK 321-357): the picked item goes to the current character; a refused one stays. The
    // list keeps its page and cursor between takes.
    private IEnumerable<bool> TakeItemFlow(IndexedCanvas canvas)
    {
        var index = 0;
        var top = 0;
        while (host.HasItems)
        {
            OverWindow = true;
            host.DrawWindow(canvas);
            var rows = host.ItemRows;
            if (OpenList(canvas, host.Texts.ItemQuery, TakeWord, rows, (1, 1, 38, 22), 0, top, index))
            {
                yield return true;
            }
            if (listRow < 0 || listRow >= rows.Count)
            {
                break;
            }
            index = List.Index;
            top = List.Top;
            if (host.TakeItem(listRow) is { } refusal)
            {
                yield return ShowMessage(canvas, refusal);
            }
        }
        OverWindow = false;
    }
}
