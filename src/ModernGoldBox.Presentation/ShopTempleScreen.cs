using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

public enum ShopTempleKind
{
    Shop,
    Temple,
}

/// <summary>What a <see cref="ShopTempleScreen"/> asks its host to do before <see cref="ShopTempleScreen.Continue"/>.</summary>
public enum ShopTempleRequest
{
    /// <summary>Nothing: the screen is taking input or showing a message.</summary>
    None,

    /// <summary>Show the current member's character sheet.</summary>
    View,

    /// <summary>Take coins from the pool (money.pas:TakeMoneyMenu, <see cref="TreasureScreen.OpenTakeMoney"/>).</summary>
    TakeMoney,

    /// <summary>Draw the interface again (charhlp.pas:DisplayNoncombatInterface).</summary>
    Redraw,

    /// <summary>The screen is over.</summary>
    Closed,
}

/// <summary>What is behind the text the screen draws, for a host that draws its frames apart from it.</summary>
public enum ShopTempleLayer
{
    /// <summary>The shop's or temple's interface, with the party.</summary>
    Interface,

    /// <summary>The window frame (the goods and the appraisal).</summary>
    Window,

    /// <summary>The frame with the line across it (the Heal list).</summary>
    ServiceList,
}

/// <summary>One line of the shop's list.</summary>
public readonly record struct ShopGoods(string Name, long Price);

public enum ShopSaleResult
{
    Bought,
    Overloaded,
    NotEnoughMoney,

    /// <summary>The price level names no price, so nothing is sold.</summary>
    NoPrice,
}

/// <summary>What Buy did. <paramref name="Counted"/> is an item with a quantity, which is named without "a".</summary>
public readonly record struct ShopSale(ShopSaleResult Result, string Buyer = "", string Item = "", bool Counted = false);

/// <summary>The member the temple's Heal menu is for.</summary>
public readonly record struct TemplePatientLine(string Name, int HitPoints, int MaximumHitPoints);

/// <summary>Something a temple service does that the screen waits on. The host draws the message window.</summary>
public abstract record TempleStep;

/// <summary>A Yes/No question under the message <paramref name="Show"/> draws; No is the default.</summary>
/// <param name="ClearsAfter">Whether the message window is cleared when the question is answered.</param>
public sealed record TempleQuestion(Action<IndexedCanvas> Show, string Query, Action<bool> Answer, bool ClearsAfter = true) : TempleStep;

/// <summary>A message that stays for the text delay; the message window is then cleared.</summary>
public sealed record TempleNotice(Action<IndexedCanvas> Show) : TempleStep;

/// <summary>A message on the bottom line that stays for the text delay.</summary>
public sealed record TempleRefusal(string Message) : TempleStep;

/// <summary>The money, goods, services and party of one game, and the parts of the screen it draws itself.</summary>
public interface IShopTempleHost
{
    ShopTempleKind Kind { get; }

    /// <summary>The pool holds money, which offers Take and Share and makes Exit ask first.</summary>
    bool HasMoney { get; }

    void Pool();

    void Share();

    IReadOnlyList<ShopGoods> Goods { get; }

    /// <summary>The current member's steel.</summary>
    long MemberSteel { get; }

    long PooledSteel { get; }

    ShopSale Buy(int index);

    /// <summary>What follows an appraised value: the coin it is told in.</summary>
    string ValueSuffix => ShopTempleScreen.GoldValueSuffix;

    int Gems { get; }

    int Jewelry { get; }

    /// <summary>Takes a gem or a piece of jewelry from the current member and says what it is worth.</summary>
    ushort Appraise(bool gem);

    /// <summary>The current member may keep what was appraised.</summary>
    bool MayKeep { get; }

    /// <summary>Keeps or sells what was appraised; true when the member could not carry the money and it went to the pool.</summary>
    bool Resolve(bool gem, ushort value, bool keep);

    /// <summary>charhlp.pas:RecalcStats of the current member.</summary>
    void Recalculate();

    IReadOnlyList<string> Services { get; }

    /// <summary>The first row of the service list (temple.pas: CoK 4, DKK 3).</summary>
    int ServiceListTop { get; }

    TemplePatientLine Patient { get; }

    /// <summary>Runs a service on the current member; the screen waits on each step before asking for the next.</summary>
    IEnumerable<TempleStep> Serve(int service);

    int PartyCount { get; }

    int CurrentIndex { get; }

    /// <summary>viewchar.pas:SelectAdjacentCharacter: 72 (Up) or 80 (Down).</summary>
    void SelectAdjacent(byte key);

    void SelectMember(int index);

    /// <summary>The roster a click can pick a member from.</summary>
    PartyPanelBounds RosterArea { get; }

    /// <summary>
    /// The leave question is a command row on which Up and Down change the character (CoK eclmenu.pas:947-951), not a Yes/No menu that
    /// takes only Yes or No (DKK menucore.pas:YesNoMenu).
    /// </summary>
    bool LeaveQuestionChangesCharacter { get; }

    /// <summary>The leave question starts on Yes.</summary>
    bool LeaveDefaultsToYes { get; }

    /// <summary>The leaving notice stays on screen with the question.</summary>
    bool ShowsLeaveNotice { get; }

    /// <summary>How long a message stays.</summary>
    double MessageMilliseconds { get; }

    /// <summary>The window frame behind the goods and the appraisal.</summary>
    void DrawWindow(IndexedCanvas canvas);

    /// <summary>The line across the temple's service list screen (border.pas:DrawRowDivider).</summary>
    void DrawRowDivider(IndexedCanvas canvas);

    /// <summary>The current member's name at the top of the appraisal.</summary>
    void DrawName(IndexedCanvas canvas, int column, int row);

    /// <summary>The party list after a change of member or money.</summary>
    void DrawRoster(IndexedCanvas canvas);
}

/// <summary>
/// The shop and temple menus: shop.pas:ShopMainMenu and ShopBuyMenu (CoK 131-262, DKK 108-224), temple.pas:HealMenu and
/// TempleMainMenu (CoK 355-470, DKK 203-339) and money.pas:AppraiseMenu (CoK 753-911, DKK 438-594), built from DKK's screens, whose
/// words both games use. Each Pascal procedure waits on a menu, so each is an iterator that yields at a wait and is resumed by the
/// answer. The host feeds it keys, clicks and time, and after each looks at <see cref="Request"/>.
/// </summary>
// DECIDED (user, 2026-12-27): both games show DKK's words on these screens (CoK's differ in capitals, "the Shopkeeper says" for "a man
// says", "cast cure anyway: " and the temple's "a priest says ... retrieve your money").
public sealed class ShopTempleScreen(CanvasText text, InterfaceState interfaceState, IShopTempleHost host)
{
    public const string ShopWords = "Buy View Take Pool Share Appraise Exit";
    public const string TempleWords = "Heal View Take Pool Share Appraise Exit";
    public const string BuyWord = "Buy";
    public const string ItemsQuery = "items : ";
    public const string GoldLabel = "Personal funds:";
    public const string PoolLabel = "Pooled Funds:  ";
    public const string BuysText = " buys ";
    public const string BuysAText = " buys a ";
    public const string NotEnoughMoneyText = "not enough money.";
    public const string NoPriceText = "this shop sets no price.";
    public const string LeftNotice = "as you leave a man says, \"excuse me but you have left some money here.\" ";
    public const string LeftQuestion = "do you want to go back and get your money?";
    public const string HealWord = "Heal";
    // DECIDED (user, 2026-12-23, Fix; T-D3): DKK gdconsts.pas:703 declares howCanWeHelp as String[20], which cuts the greeting to
    // ", how can we help yo"; the whole greeting is shown, as CoK (temple.pas:384) does.
    public const string HowCanWeHelp = ", how can we help you?";
    public const string CastAnywayPrompt = "cast cure anyway? ";
    public const string AppraiseQuery = "Appraise : ";
    public const string AppraiseWords = "Gems Jewelry Exit";
    public const string SellKeepWords = "Sell Keep";
    public const string NoGemsMessage = "no gems or jewelry";
    public const string CollectionMessage = "You have a fine collection of:";
    public const string GemsCountLabel = "gems : ";
    public const string JewelryCountLabel = "jewelry : ";
    public const string GemValuePrefix = "The gem is valued at ";
    public const string JewelValuePrefix = "The jewel is valued at ";
    public const string GoldValueSuffix = " steel.";

    private const byte LightGreen = 10;
    private const byte LightMagenta = 13;
    private const byte White = 15;
    private const byte Up = 72;
    private const byte Down = 80;
    private const byte Escape = 27;
    private const byte Exit = 6;
    private const int MessageRow = 24;
    private const int ListWidth = 30;
    private const int TitleLength = 40;

    private enum Wait
    {
        None,
        Row,
        Question,
        List,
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
    private double messageLeft;
    private int menuChoice = 1;
    private bool atMenu;

    private VerticalMenuView List => vertical ??= new VerticalMenuView(text, menu, listClick);

    public ShopTempleRequest Request { get; private set; } = ShopTempleRequest.Closed;

    /// <summary>True from <see cref="Open"/> until <see cref="ShopTempleRequest.Closed"/>.</summary>
    public bool IsOpen => flow is not null;

    /// <summary>True while the main menu is up, over the party list.</summary>
    public bool AtMenu => atMenu;

    public ShopTempleLayer Layer { get; private set; }

    /// <summary>True while a message holds the input.</summary>
    public bool ShowingMessage => wait == Wait.Message;

    public void Open(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        menuChoice = 1;
        Layer = ShopTempleLayer.Interface;
        flow = MainFlow(canvas).GetEnumerator();
        Resume(canvas);
    }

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
        if (messageLeft <= 0)
        {
            Resume(canvas);
        }
    }

    private void Resume(IndexedCanvas canvas)
    {
        wait = Wait.None;
        atMenu = false;
        Request = ShopTempleRequest.None;
        if (flow is not null && flow.MoveNext())
        {
            return;
        }
        flow = null;
        wait = Wait.None;
        Request = ShopTempleRequest.Closed;
    }

    private bool Ask(ShopTempleRequest request)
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

    private bool OpenList(
        IndexedCanvas canvas, string query, string word, IReadOnlyList<VerticalMenuRow> rows,
        (int Left, int Top, int Right, int Bottom) window, int top, int index)
    {
        listRow = -1;
        menu.Menu.EnableChoices(0);
        menu.Menu.SelectedChoice = 1;
        wait = Wait.List;
        var immediate = List.Open(
            canvas, query, word, rows, window.Left, window.Top, window.Right, window.Bottom, true, 0, top, index, true);
        return immediate is null;
    }

    private bool Pause()
    {
        messageLeft = host.MessageMilliseconds;
        wait = Wait.Message;
        return true;
    }

    // charhlp.pas:PrintBottomLine: light green on the message row, then a pause; the line is cleared when it ends.
    private IEnumerable<bool> BottomLine(IndexedCanvas canvas, string message)
    {
        CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
        text.DisplayString(canvas, 0, MessageRow, LightGreen, 0, message);
        yield return Pause();
        CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
    }

    // shop.pas:ShopMainMenu (CoK 194-262, DKK 163-224) and temple.pas:TempleMainMenu (CoK 411-470, DKK 261-339).
    // DECIDED (user, 2026-12-26 temple; 2026-12-27 shop, SH-8): CoK's menus ignore Escape (shop.pas:230-262, temple.pas:437-463); as in
    // DKK it acts as Exit.
    private IEnumerable<bool> MainFlow(IndexedCanvas canvas)
    {
        var shop = host.Kind == ShopTempleKind.Shop;
        while (true)
        {
            Layer = ShopTempleLayer.Interface;
            var table = menu.Menu;
            Array.Fill(table.Ordinals, (byte)255);
            byte count = 0;
            for (byte choice = 0; choice <= Exit; choice++)
            {
                // Take (2) and Share (4) are for a pool that holds money.
                if (host.HasMoney || (choice != 2 && choice != 4))
                {
                    table.AppendChoice(choice, ref count);
                }
            }
            table.SelectedChoice = menuChoice;
            menu.Open(canvas, "", shop ? ShopWords : TempleWords);
            wait = Wait.Row;
            atMenu = true;
            yield return true;
            menuChoice = table.SelectedChoice;
            var picked = answer;
            if (extended)
            {
                if (clickedMember >= 0 || answer != Escape)
                {
                    ChangeMember(canvas);
                    continue;
                }
                picked = Exit;
            }
            switch (picked)
            {
                case 0 when shop:
                    foreach (var step in BuyFlow(canvas))
                    {
                        yield return step;
                    }
                    yield return Ask(ShopTempleRequest.Redraw);
                    break;
                case 0:
                    foreach (var step in HealFlow(canvas))
                    {
                        yield return step;
                    }
                    yield return Ask(ShopTempleRequest.Redraw);
                    break;
                case 1:
                    yield return Ask(ShopTempleRequest.View);
                    break;
                case 2:
                    yield return Ask(ShopTempleRequest.TakeMoney);
                    yield return Ask(ShopTempleRequest.Redraw);
                    break;
                case 3:
                    // DECIDED (user, 2026-12-23, Fix; SH-D6): DKK shop.pas:219-220 redraw the interface after Pool when the last Appraise
                    // found something, a flag Pool leaves alone; Pool does not redraw it here.
                    host.Pool();
                    host.DrawRoster(canvas);
                    break;
                case 4:
                    host.Share();
                    host.DrawRoster(canvas);
                    break;
                case 5:
                    var appraised = false;
                    foreach (var step in AppraiseFlow(canvas, ok => appraised = ok))
                    {
                        yield return step;
                    }
                    // DKK shop.pas:219 redraws the interface after every Appraise; temple.pas:309-311 only when something was appraised.
                    if (shop || appraised)
                    {
                        yield return Ask(ShopTempleRequest.Redraw);
                    }
                    break;
                case Exit:
                    if (!host.HasMoney)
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

    // shop.pas:ShopMainMenu (CoK 242-257, DKK 210-218) and temple.pas (CoK 446-461, DKK 325-334): leaving with money in the pool asks
    // first, white in a shop and light green in a temple.
    // DECIDED (user, 2026-12-23, Fix; T-D4): DKK's temple.pas clears the window for the second line, so the notice is gone before the
    // question can be read; the shop adds to it, and the temple does the same here.
    private IEnumerable<bool> LeaveQuestion(IndexedCanvas canvas, Action<bool> answered)
    {
        var color = host.Kind == ShopTempleKind.Shop ? White : LightGreen;
        var window = new MessageWindow(text);
        if (host.ShowsLeaveNotice)
        {
            window.Print(canvas, 1, 17, 38, 22, LightGreen, 0, true, LeftNotice);
        }
        window.Print(canvas, 1, 17, 38, 22, color, 0, !host.ShowsLeaveNotice, LeftQuestion);
        var selected = host.LeaveDefaultsToYes ? 1 : 2;
        while (true)
        {
            if (host.LeaveQuestionChangesCharacter)
            {
                CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
                menu.Menu.EnableChoices(1);
                menu.Menu.SelectedChoice = selected;
                menu.Open(canvas, "", HorizontalMenuView.YesNoOptions, allowExitKeys: true);
                wait = Wait.Row;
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
                menu.OpenYesNo(canvas, "", host.LeaveDefaultsToYes ? 0 : 1);
                wait = Wait.Question;
                yield return true;
            }
            break;
        }
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        answered(answer == 0);
    }

    // shop.pas:ShopBuyItemSelection (DKK 42-83): the item's name with its price right-aligned in 30 columns.
    private static VerticalMenuRow GoodsRow(ShopGoods goods)
    {
        var price = goods.Price.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var name = goods.Name.Length + price.Length > ListWidth ? goods.Name[..(ListWidth - price.Length)] : goods.Name;
        return new VerticalMenuRow(name + new string(' ', ListWidth - name.Length - price.Length) + price, false);
    }

    // shop.pas:ShopBuyMenu (CoK 131-192, DKK 108-161): the list of what the shop sells, bought until Escape or Exit. The cursor starts
    // at the first item on each visit; an empty list returns.
    // DECIDED (user, 2026-12-27, SH-5): DKK shows the buyer's and the pool's steel under the list (shop.pas:24-33) and CoK shows
    // neither, on a list of 22 rows (shop.pas:90-91); both show the funds, over 18 rows.
    private IEnumerable<bool> BuyFlow(IndexedCanvas canvas)
    {
        var index = 0;
        var top = 0;
        Layer = ShopTempleLayer.Window;
        while (true)
        {
            host.DrawWindow(canvas);
            text.DisplayString(canvas, 1, 20, White, 0, GoldLabel + host.MemberSteel.ToString().PadLeft(10));
            text.DisplayString(canvas, 1, 21, White, 0, PoolLabel + host.PooledSteel.ToString().PadLeft(10));
            var rows = host.Goods.Select(GoodsRow).ToArray();
            listRow = -1;
            if (rows.Length == 0)
            {
                yield break;
            }
            if (OpenList(canvas, ItemsQuery, BuyWord, rows, (1, 1, 38, 18), top, index))
            {
                yield return true;
            }
            if (listRow < 0 || listRow >= rows.Length)
            {
                yield break;
            }
            index = List.Index;
            top = List.Top;
            var sale = host.Buy(listRow);
            var line = sale.Result switch
            {
                ShopSaleResult.Overloaded => ItemsScreen.Overloaded,
                ShopSaleResult.NotEnoughMoney => NotEnoughMoneyText,
                ShopSaleResult.NoPrice => NoPriceText,
                _ => sale.Buyer + (sale.Counted ? BuysText : BuysAText) + sale.Item,
            };
            foreach (var step in BottomLine(canvas, line))
            {
                yield return step;
            }
        }
    }

    // temple.pas:HealMenu (CoK 355-409, DKK 203-259).
    // DECIDED (user, 2026-12-26): CoK shows no hit points; this is DKK's line.
    private IEnumerable<bool> HealFlow(IndexedCanvas canvas)
    {
        var rows = host.Services.Select(name => new VerticalMenuRow(name, false)).ToArray();
        CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
        host.DrawRowDivider(canvas);
        Layer = ShopTempleLayer.ServiceList;
        var index = 0;
        var top = 0;
        while (true)
        {
            var patient = host.Patient;
            CanvasText.ClearRect(canvas, 1, 19, 38, 19);
            text.DisplayString(canvas, 1, 19, White, 0, patient.Name);
            var current = patient.HitPoints.ToString();
            text.DisplayString(canvas, 18, 19, patient.HitPoints != patient.MaximumHitPoints ? LightMagenta : White, 0, current);
            text.DisplayString(canvas, current.Length + 18, 19, White, 0, "/" + patient.MaximumHitPoints);
            var title = patient.Name + HowCanWeHelp;
            text.DisplayString(canvas, 1, 1, White, 0, title.Length > TitleLength ? title[..TitleLength] : title);
            if (OpenList(canvas, "", HealWord, rows, (2, host.ServiceListTop, 38, 15), top, index))
            {
                yield return true;
            }
            if (listRow < 0 || listRow >= rows.Length)
            {
                yield break;
            }
            index = List.Index;
            top = List.Top;
            foreach (var step in host.Serve(listRow))
            {
                foreach (var waiting in Run(canvas, step))
                {
                    yield return waiting;
                }
            }
        }
    }

    private IEnumerable<bool> Run(IndexedCanvas canvas, TempleStep step)
    {
        switch (step)
        {
            case TempleQuestion question:
                question.Show(canvas);
                menu.OpenYesNo(canvas, question.Query, 1);
                wait = Wait.Question;
                yield return true;
                if (question.ClearsAfter)
                {
                    PartyRosterPanel.ClearMessageWindow(canvas, interfaceState);
                }
                question.Answer(answer == 0);
                break;
            case TempleNotice notice:
                notice.Show(canvas);
                yield return Pause();
                PartyRosterPanel.ClearMessageWindow(canvas, interfaceState);
                break;
            case TempleRefusal refusal:
                foreach (var waiting in BottomLine(canvas, refusal.Message))
                {
                    yield return waiting;
                }
                break;
        }
    }

    // money.pas:AppraiseMenu: the gems and jewelry of the current member are valued, then sold or kept as items.
    // DECIDED (user, 2026-12-27, M-3 and M-4): CoK (money.pas:777-797, 829) shows "3 Gems", leaves a zero line blank and asks
    // "You can : " before Sell and Keep; both games show DKK's (money.pas:468-516) labels and no question.
    private IEnumerable<bool> AppraiseFlow(IndexedCanvas canvas, Action<bool> appraised)
    {
        if (host.Gems == 0 && host.Jewelry == 0)
        {
            foreach (var step in BottomLine(canvas, NoGemsMessage))
            {
                yield return step;
            }
            appraised(false);
            yield break;
        }
        appraised(true);
        Layer = ShopTempleLayer.Window;
        while (host.Gems != 0 || host.Jewelry != 0)
        {
            CanvasText.ClearRect(canvas, 1, 1, 38, 22);
            host.DrawName(canvas, 1, 1);
            text.DisplayString(canvas, 1, 7, White, 0, CollectionMessage);
            text.DisplayString(canvas, 1, 9, White, 0, GemsCountLabel + host.Gems);
            text.DisplayString(canvas, 1, 10, White, 0, JewelryCountLabel + host.Jewelry);
            Array.Fill(menu.Menu.Ordinals, (byte)255);
            byte count = 0;
            if (host.Gems != 0)
            {
                menu.Menu.AppendChoice(0, ref count);
            }
            if (host.Jewelry != 0)
            {
                menu.Menu.AppendChoice(1, ref count);
            }
            menu.Menu.AppendChoice(2, ref count);
            menu.Menu.SelectedChoice = 1;
            menu.Open(canvas, AppraiseQuery, AppraiseWords);
            wait = Wait.Row;
            yield return true;
            if (extended ? answer == Escape : answer == 2)
            {
                yield break;
            }
            if (!extended && answer is 0 or 1)
            {
                var gem = answer == 0;
                if ((gem ? host.Gems : host.Jewelry) != 0)
                {
                    foreach (var step in AppraiseOne(canvas, gem))
                    {
                        yield return step;
                    }
                }
            }
            host.Recalculate();
        }
    }

    private IEnumerable<bool> AppraiseOne(IndexedCanvas canvas, bool gem)
    {
        var value = host.Appraise(gem);
        text.DisplayString(canvas, 1, 12, White, 0, (gem ? GemValuePrefix : JewelValuePrefix) + value + host.ValueSuffix);
        // The stone may be kept only while the member can carry it and has fewer than sixteen items.
        var mustSell = !host.MayKeep;
        Array.Fill(menu.Menu.Ordinals, (byte)255);
        menu.Menu.Ordinals[0] = 0;
        if (!mustSell)
        {
            menu.Menu.Ordinals[1] = 1;
        }
        menu.Menu.SelectedChoice = 1;
        menu.Open(canvas, "", SellKeepWords);
        wait = Wait.Row;
        yield return true;
        if (host.Resolve(gem, value, !extended && answer == 1 && !mustSell))
        {
            foreach (var step in BottomLine(canvas, ItemsScreen.OverloadPoolText))
            {
                yield return step;
            }
        }
    }
}
