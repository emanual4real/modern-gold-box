using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;
using ChampionsOfKrynn.Core.Temple;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.Temple;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Shop;

/// <summary>
/// Runs a shop's menus, as shop.pas:ShopMainMenu and ShopBuyMenu with the
/// money.pas Take, Pool, Share and Appraise menus they call. The goods are
/// the pending treasure items and the money pool starts empty.
/// <see cref="ForTemple"/> runs a temple instead (temple.pas:TempleMainMenu),
/// which shares the SHOP_TEMPLE interface state, the View, Take, Pool,
/// Share and Appraise commands and the pool, with Heal in place of Buy.
/// </summary>
public sealed class ShopScreenSession
{
    public const int BuyRowWidth = 30;

    /// <summary>
    /// The shortest time a bottom-line message shows. The source pause is
    /// gameDelay * 100 ms, which is 0 at the fastest speed; this floor is
    /// an intentional, documented deviation so messages stay readable.
    /// </summary>
    public const double MinimumMessageSeconds = 0.5;

    // gdconsts.pas:moneyNames, indexed by CoinType.
    private static readonly string[] MoneyNames =
    [
        "Silver",
        "Copper",
        "Bronze",
        "Platinum",
        "Steel",
        "Gems",
        "Jewelry",
    ];

    private readonly ShopSession shop;
    private readonly BaseItemCatalog catalog;
    private readonly IRandom? random;
    private readonly byte priceLevel;
    private readonly double messageSeconds;
    private readonly TempleService? temple;
    private readonly PresentationPause messagePause = new();
    private string? message;
    private IReadOnlyList<string>? shownCollection;
    private readonly List<CoinType> coinChoices = [];
    private BoundedNumberInput? amount;
    private CoinType takeCoin;

    public ShopScreenSession(
        Party party,
        IReadOnlyList<Item> stock,
        ushort priceLevel,
        BaseItemCatalog catalog,
        IRandom? random = null,
        byte gameDelay = 0)
    {
        Party = party ?? throw new ArgumentNullException(nameof(party));
        Stock = stock ?? throw new ArgumentNullException(nameof(stock));
        this.catalog = catalog ??
            throw new ArgumentNullException(nameof(catalog));
        this.random = random;
        // zone1^.priceLevel is a word; the source compares it against
        // the byte levels 1..128, so any value above a byte matches none.
        this.priceLevel = priceLevel > byte.MaxValue
            ? (byte)0
            : (byte)priceLevel;
        // shop.pas:ShopMainMenu, line 214: the pool starts empty.
        shop = new(party, catalog, Money.Empty, random);
        // textrend.pas:PauseOnly, line 516: Delay(gameDelay * 100).
        // Intentional deviation: a message stays at least
        // MinimumMessageSeconds so it can be read at fast game speeds.
        messageSeconds = Math.Max(
            MinimumMessageSeconds,
            gameDelay / 10.0);
    }

    private ShopScreenSession(
        Party party,
        BaseItemCatalog catalog,
        IRandom random,
        byte gameDelay)
        : this(party, [], 0, catalog, random, gameDelay)
    {
        temple = new(random);
    }

    /// <summary>
    /// A temple (temple.pas:TempleMainMenu, lines 411-470): the pool starts
    /// empty (line 427) and there are no goods.
    /// </summary>
    public static ShopScreenSession ForTemple(
        Party party,
        BaseItemCatalog catalog,
        IRandom? random = null,
        byte gameDelay = 0) =>
        new(party, catalog, random ?? new SystemRandom(), gameDelay);

    public bool IsTemple => temple is not null;

    /// <summary>The temple's Heal menu while it is open.</summary>
    public TempleHealSession? Heal { get; private set; }

    public Party Party { get; }
    public IReadOnlyList<Item> Stock { get; }
    public ShopScreenMode Mode { get; private set; } =
        ShopScreenMode.Menu;
    public Money Pool => shop.Pool;
    public Character? CurrentCharacter => Party.Current;
    public bool ExitRequested { get; private set; }

    /// <summary>
    /// The bottom-line message (charhlp.pas:PrintBottomLine, lines
    /// 965-971): shown for the game-speed pause, then cleared. The source
    /// takes no input until the pause ends.
    /// </summary>
    public string? Message
    {
        get => message;
        private set
        {
            message = value;
            if (value is null)
            {
                messagePause.Cancel();
            }
            else
            {
                messagePause.Start(messageSeconds);
            }
        }
    }

    /// <summary>
    /// True while a bottom-line message, or the temple's "is cured.",
    /// is showing; neither takes input until its pause ends.
    /// </summary>
    public bool ShowingMessage =>
        message is not null || Heal?.ShowingCured == true;

    /// <summary>
    /// Advances the bottom-line pause; the message clears when it ends.
    /// </summary>
    public void AdvanceMessage(double elapsedSeconds)
    {
        if (message is not null)
        {
            if (messagePause.Advance(elapsedSeconds))
            {
                message = null;
            }
            return;
        }
        Heal?.Advance(elapsedSeconds);
    }

    public int MenuSelection { get; private set; }
    public int BuySelection { get; private set; }
    public int CoinSelection { get; private set; }

    /// <summary>
    /// The highlighted command under the Buy list (Buy, Exit). The list's
    /// command row is a MenuHorizontal (menucore.pas:MenuVertical, line
    /// 695), so Left/Right move it and Enter chooses it.
    /// </summary>
    public int BuyActionSelection { get; private set; }

    /// <summary>The highlighted command under the coin list (Select, Exit).</summary>
    public int CoinActionSelection { get; private set; }
    public int AppraiseSelection { get; private set; }
    public int AppraiseActionSelection { get; private set; }
    public int LeaveSelection { get; private set; }
    public AppraisalOffer? Offer { get; private set; }
    public CharacterViewSession? CharacterView { get; private set; }

    public bool HasMoney => Pool != Money.Empty;

    /// <summary>
    /// shop.pas:ShopMainMenu, lines 224-227; temple.pas:TempleMainMenu,
    /// lines 432-435.
    /// </summary>
    public IReadOnlyList<string> MenuOptions => (IsTemple, HasMoney) switch
    {
        (false, true) =>
            ["Buy", "View", "Take", "Pool", "Share", "Appraise", "Exit"],
        (false, false) => ["Buy", "View", "Pool", "Appraise", "Exit"],
        (true, true) =>
            ["Heal", "View", "Take", "Pool", "Share", "Appraise", "Exit"],
        (true, false) => ["Heal", "View", "Pool", "Appraise", "Exit"],
    };

    /// <summary>
    /// The Buy list rows (shop.pas:ShopBuyItemSelection, lines 64-86): 30
    /// columns with the price right-aligned and the item name written over
    /// the left.
    /// </summary>
    public IReadOnlyList<string> BuyRows =>
        Stock.Select(FormatBuyRow).ToArray();

    public IReadOnlyList<string> BuyOptions { get; } = ["Buy", "Exit"];

    /// <summary>
    /// The pooled coin types with an amount (money.pas:TakeMoneyMenu,
    /// lines 481-496): each is put at the front, so Jewelry comes first.
    /// </summary>
    public IReadOnlyList<string> CoinRows =>
        coinChoices
            .Select(coin => $"{MoneyNames[(int)coin]} {Pool[coin]}")
            .ToArray();

    public IReadOnlyList<string> CoinOptions { get; } = ["Select", "Exit"];

    public string AmountPrompt => takeCoin == CoinType.Gems
        ? $"How Many {TakeTypeName(takeCoin)}will you take? "
        : $"How much {TakeTypeName(takeCoin)}will you take? ";

    public string AmountText => amount?.Text ?? string.Empty;

    /// <summary>
    /// money.pas:AppraiseMenu, lines 777-788. The source draws these
    /// before taking the gem or jewel (line 800) and does not redraw them
    /// until Sell or Keep is chosen, so while a value is shown they keep
    /// the counts from before it was taken.
    /// </summary>
    public IReadOnlyList<string> CollectionLines
    {
        get
        {
            if (Mode == ShopScreenMode.AppraiseAction &&
                shownCollection is { } shown)
            {
                return shown;
            }
            return CurrentCharacter is { } current
                ? BuildCollectionLines(current)
                : [];
        }
    }

    /// <summary>money.pas:AppraiseMenu, lines 793-797.</summary>
    public IReadOnlyList<string> AppraiseOptions
    {
        get
        {
            var options = new List<string>();
            if (CurrentCharacter?.Money.Gems > 0)
            {
                options.Add("Gems");
            }
            if (CurrentCharacter?.Money.Jewelry > 0)
            {
                options.Add("Jewelry");
            }
            options.Add("Exit");
            return options;
        }
    }

    public string OfferText => Offer is null
        ? string.Empty
        : Offer.Kind == AppraisalKind.Gem
            ? $"The Gem is Valued at {Offer.Value} steel."
            : $"The Jewel is Valued at {Offer.Value} steel.";

    public IReadOnlyList<string> AppraiseActionOptions =>
        Offer?.MustSell == true ? ["Sell"] : ["Sell", "Keep"];

    public IReadOnlyList<string> LeaveOptions { get; } = ["Yes", "No"];

    /// <summary>
    /// shop.pas:ShopMainMenu, lines 245-247. SOURCE DEFECT: the temple
    /// prints its priest's notice (temple.pas, lines 450-451) and then
    /// clears the window to print the question (lines 452-453, clearFirst
    /// True), so the notice is never left on screen; it is null here.
    /// </summary>
    public string? LeaveNotice => IsTemple
        ? null
        : "As you Leave the Shopkeeper says, \"Excuse me but you have " +
          "Left Some Money here.\"";

    /// <summary>
    /// White in a shop (shop.pas, line 247), light green in a temple
    /// (temple.pas, line 452).
    /// </summary>
    public string LeaveQuestion => IsTemple
        ? "Do you want to go back and retrieve your money?"
        : "Do you want to go back and get your Money?";

    public IReadOnlyList<string> CurrentOptions => Mode switch
    {
        ShopScreenMode.Menu => MenuOptions,
        ShopScreenMode.Buy => BuyOptions,
        ShopScreenMode.TakeCoin => CoinOptions,
        ShopScreenMode.Appraise => AppraiseOptions,
        ShopScreenMode.AppraiseAction => AppraiseActionOptions,
        ShopScreenMode.ConfirmLeave => LeaveOptions,
        ShopScreenMode.Heal => Heal?.CurrentOptions ?? [],
        _ => [],
    };

    public int CurrentOptionSelection => Mode switch
    {
        ShopScreenMode.Menu => MenuSelection,
        ShopScreenMode.Buy => BuyActionSelection,
        ShopScreenMode.TakeCoin => CoinActionSelection,
        ShopScreenMode.Appraise => AppraiseSelection,
        ShopScreenMode.AppraiseAction => AppraiseActionSelection,
        ShopScreenMode.ConfirmLeave => LeaveSelection,
        ShopScreenMode.Heal => Heal?.CurrentOptionSelection ?? 0,
        _ => 0,
    };

    public string FormatBuyRow(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var row = Enumerable.Repeat(' ', BuyRowWidth).ToArray();
        var price = ShopPricingRules.ListingPrice(item, priceLevel)
            .ToString(System.Globalization.CultureInfo.InvariantCulture);
        price.CopyTo(0, row, BuyRowWidth - price.Length, price.Length);
        var name = ItemName(item);
        name.CopyTo(
            0,
            row,
            0,
            Math.Min(name.Length, BuyRowWidth));
        return new string(row);
    }

    /// <summary>
    /// Moves the highlight of the horizontal menu on screen, or the list
    /// highlight in Buy and Take.
    /// </summary>
    public void MoveSelection(int amount)
    {
        Message = null;
        switch (Mode)
        {
            case ShopScreenMode.Menu:
                MenuSelection = SelectionCursor.Move(
                    MenuSelection,
                    amount,
                    MenuOptions.Count);
                break;
            case ShopScreenMode.Buy:
                BuyActionSelection = SelectionCursor.Move(
                    BuyActionSelection,
                    amount,
                    BuyOptions.Count);
                break;
            case ShopScreenMode.TakeCoin:
                CoinActionSelection = SelectionCursor.Move(
                    CoinActionSelection,
                    amount,
                    CoinOptions.Count);
                break;
            case ShopScreenMode.Appraise:
                AppraiseSelection = SelectionCursor.Move(
                    AppraiseSelection,
                    amount,
                    AppraiseOptions.Count);
                break;
            case ShopScreenMode.AppraiseAction:
                AppraiseActionSelection = SelectionCursor.Move(
                    AppraiseActionSelection,
                    amount,
                    AppraiseActionOptions.Count);
                break;
            case ShopScreenMode.ConfirmLeave:
                LeaveSelection = SelectionCursor.Move(
                    LeaveSelection,
                    amount,
                    LeaveOptions.Count);
                break;
            case ShopScreenMode.Heal:
                Heal?.MoveSelection(amount);
                break;
            case ShopScreenMode.View:
                CharacterView?.MoveHorizontal(amount);
                break;
        }
    }

    /// <summary>
    /// Up and Down: the list highlight in Buy and Take; in the main menu
    /// the previous or next character, wrapping
    /// (viewchar.pas:SelectPrevNextChar).
    /// </summary>
    public void MoveVertical(int amount)
    {
        Message = null;
        switch (Mode)
        {
            case ShopScreenMode.Menu:
                if (amount < 0)
                {
                    Party.SelectPrevious();
                }
                else if (amount > 0)
                {
                    Party.SelectNext();
                }
                break;
            case ShopScreenMode.Buy when Stock.Count > 0:
                BuySelection = SelectionCursor.Move(
                    BuySelection,
                    amount,
                    Stock.Count);
                break;
            case ShopScreenMode.TakeCoin when coinChoices.Count > 0:
                CoinSelection = SelectionCursor.Move(
                    CoinSelection,
                    amount,
                    coinChoices.Count);
                break;
            case ShopScreenMode.View:
                CharacterView?.MoveSelection(amount);
                break;
            case ShopScreenMode.Heal:
                Heal?.MoveVertical(amount);
                break;
        }
    }

    /// <summary>Enter: chooses the highlighted option.</summary>
    public void Activate()
    {
        Message = null;
        switch (Mode)
        {
            case ShopScreenMode.Menu:
                Choose(MenuOptions[MenuSelection][0]);
                break;
            case ShopScreenMode.Buy:
                if (BuyActionSelection == 0)
                {
                    BuySelected();
                }
                else
                {
                    Mode = ShopScreenMode.Menu;
                }
                break;
            case ShopScreenMode.TakeCoin:
                if (CoinActionSelection == 0)
                {
                    ChooseCoin();
                }
                else
                {
                    Mode = ShopScreenMode.Menu;
                }
                break;
            case ShopScreenMode.TakeAmount:
                SubmitAmount(canceled: false);
                break;
            case ShopScreenMode.Appraise:
                ChooseAppraisal(AppraiseOptions[AppraiseSelection][0]);
                break;
            case ShopScreenMode.AppraiseAction:
                ChooseAppraisalAction(
                    AppraiseActionOptions[AppraiseActionSelection][0]);
                break;
            case ShopScreenMode.ConfirmLeave:
                AnswerLeave(LeaveSelection);
                break;
            case ShopScreenMode.View:
                if (CharacterView is { } view)
                {
                    HandleViewResult(view.Activate());
                }
                break;
            case ShopScreenMode.Heal:
                Heal?.Activate();
                EndHealIfDone();
                break;
        }
    }

    /// <summary>A letter key: the option whose first letter it is.</summary>
    public bool ActivateHotkey(char key)
    {
        var upper = char.ToUpperInvariant(key);
        if (Mode == ShopScreenMode.TakeAmount)
        {
            return false;
        }
        if (Mode == ShopScreenMode.View)
        {
            return false;
        }
        if (Mode == ShopScreenMode.Heal)
        {
            Message = null;
            var handled = Heal?.ActivateHotkey(upper) == true;
            EndHealIfDone();
            return handled;
        }
        var options = CurrentOptions;
        var index = -1;
        for (var candidate = 0; candidate < options.Count; candidate++)
        {
            if (options[candidate][0] == upper)
            {
                index = candidate;
                break;
            }
        }
        if (index < 0)
        {
            return false;
        }
        Message = null;
        switch (Mode)
        {
            case ShopScreenMode.Menu:
                MenuSelection = index;
                Choose(upper);
                break;
            case ShopScreenMode.Buy:
                BuyActionSelection = index;
                if (upper == 'B')
                {
                    BuySelected();
                }
                else
                {
                    Mode = ShopScreenMode.Menu;
                }
                break;
            case ShopScreenMode.TakeCoin:
                CoinActionSelection = index;
                if (upper == 'S')
                {
                    ChooseCoin();
                }
                else
                {
                    Mode = ShopScreenMode.Menu;
                }
                break;
            case ShopScreenMode.Appraise:
                AppraiseSelection = index;
                ChooseAppraisal(upper);
                break;
            case ShopScreenMode.AppraiseAction:
                AppraiseActionSelection = index;
                ChooseAppraisalAction(upper);
                break;
            case ShopScreenMode.ConfirmLeave:
                LeaveSelection = index;
                AnswerLeave(index);
                break;
        }
        return true;
    }

    /// <summary>
    /// Escape. The shop's main menu ignores it, as MenuHorizontal returns no
    /// key the shop handles; the temple's leaves like Exit; the lists close; the amount prompt takes 0; a
    /// valued gem or jewel is sold (money.pas:AppraiseMenu, lines 813-829).
    /// </summary>
    public void Cancel()
    {
        Message = null;
        switch (Mode)
        {
            // DECIDED (user, 2026-12-26): temple.pas:TempleMainMenu (CoK 437-463) ignores Escape; as in DKK (temple.pas:278-339) it
            // acts as Exit.
            case ShopScreenMode.Menu when IsTemple:
                Choose('E');
                break;
            case ShopScreenMode.Buy:
            case ShopScreenMode.TakeCoin:
            case ShopScreenMode.Appraise:
                Mode = ShopScreenMode.Menu;
                break;
            case ShopScreenMode.TakeAmount:
                SubmitAmount(canceled: true);
                break;
            case ShopScreenMode.AppraiseAction:
                ChooseAppraisalAction('\0');
                break;
            case ShopScreenMode.ConfirmLeave:
                // eclmenu.pas:MenuHorizontalCharacterSelect, lines
                // 947-955, waits for a hotkey; Escape is not one.
                break;
            case ShopScreenMode.View:
                if (CharacterView is { } view && view.Cancel())
                {
                    EndView();
                }
                break;
            case ShopScreenMode.Heal:
                Heal?.Cancel();
                EndHealIfDone();
                break;
        }
    }

    public void Type(char value)
    {
        if (Mode == ShopScreenMode.TakeAmount)
        {
            amount?.Type(value);
        }
        else if (Mode == ShopScreenMode.View &&
                 CharacterView is { } view)
        {
            HandleViewResult(view.Type(value));
        }
    }

    public void Backspace()
    {
        if (Mode == ShopScreenMode.TakeAmount)
        {
            amount?.Backspace();
        }
        else if (Mode == ShopScreenMode.View)
        {
            CharacterView?.Backspace();
        }
    }

    /// <summary>
    /// shop.pas:ShopMainMenu, lines 230-262; temple.pas:TempleMainMenu,
    /// lines 437-463.
    /// </summary>
    private void Choose(char key)
    {
        switch (key)
        {
            case 'H' when temple is not null:
                if (CurrentCharacter is { } patient)
                {
                    Heal = new(
                        shop,
                        patient,
                        temple,
                        text => Message = text,
                        messageSeconds);
                    Mode = ShopScreenMode.Heal;
                }
                break;
            case 'B' when temple is null:
                // shop.pas:ShopBuyMenu, lines 144-145: the cursor starts at
                // the first item on each visit; an empty list returns.
                BuySelection = 0;
                BuyActionSelection = 0;
                if (Stock.Count > 0)
                {
                    Mode = ShopScreenMode.Buy;
                }
                break;
            case 'V':
                if (CurrentCharacter is { } current)
                {
                    CharacterView = new(
                        Party,
                        current,
                        catalog,
                        shop,
                        random: random);
                    Mode = ShopScreenMode.View;
                }
                break;
            case 'T':
                if (HasMoney)
                {
                    CoinSelection = 0;
                    CoinActionSelection = 0;
                    BeginTake();
                }
                break;
            case 'P':
                shop.PoolMoney();
                ClampMenuSelection();
                break;
            case 'S':
                if (HasMoney)
                {
                    shop.ShareMoney();
                    ClampMenuSelection();
                }
                break;
            case 'A':
                BeginAppraise();
                break;
            case 'E':
                if (HasMoney)
                {
                    LeaveSelection = 0;
                    Mode = ShopScreenMode.ConfirmLeave;
                }
                else
                {
                    ExitRequested = true;
                }
                break;
        }
    }

    /// <summary>shop.pas:ShopBuyMenu, lines 152-191.</summary>
    private void BuySelected()
    {
        if (CurrentCharacter is not { } buyer ||
            (uint)BuySelection >= (uint)Stock.Count)
        {
            return;
        }
        var item = Stock[BuySelection];
        var result = shop.Buy(buyer, item, priceLevel);
        Message = result.Outcome switch
        {
            ShopPurchaseOutcome.Bought => item.Quantity > 0
                ? $"{buyer.Identity.Name} buys {ItemName(item)}"
                : $"{buyer.Identity.Name} buys a {ItemName(item)}",
            ShopPurchaseOutcome.InsufficientFunds => "Not enough Money.",
            // shop.pas:GiveItemCopyToCreature, line 106.
            ShopPurchaseOutcome.Overloaded => "OverLoaded",
            // SOURCE DEFECT: shop.pas:ShopBuyMenu leaves the price unset
            // for a level outside the eight named ones; the port refuses
            // the sale instead of charging an undefined price.
            _ => "This shop sets no price.",
        };
    }

    /// <summary>money.pas:TakeMoneyMenu, lines 479-497.</summary>
    private void BeginTake()
    {
        coinChoices.Clear();
        for (var index = (int)CoinType.Jewelry;
             index >= (int)CoinType.Silver;
             index--)
        {
            var coin = (CoinType)index;
            if (Pool[coin] > 0)
            {
                coinChoices.Add(coin);
            }
        }
        if (coinChoices.Count == 0)
        {
            Mode = ShopScreenMode.Menu;
            return;
        }
        CoinSelection = Math.Min(CoinSelection, coinChoices.Count - 1);
        Mode = ShopScreenMode.TakeCoin;
    }

    private void ChooseCoin()
    {
        if ((uint)CoinSelection >= (uint)coinChoices.Count)
        {
            return;
        }
        takeCoin = coinChoices[CoinSelection];
        // TMoneyW(treasureMoney)[mType].lo: the low word of the amount.
        amount = new(unchecked((ushort)Pool[takeCoin]));
        Mode = ShopScreenMode.TakeAmount;
    }

    /// <summary>money.pas:TakeMoneyMenu, lines 505-518, and TakeMoney.</summary>
    private void SubmitAmount(bool canceled)
    {
        var requested = amount?.Confirm(canceled) ?? 0;
        amount = null;
        if (CurrentCharacter is { } current)
        {
            var result = shop.Take(current, takeCoin, requested);
            if (!result.Succeeded)
            {
                Message = "Overloaded";
            }
        }
        if (HasMoney)
        {
            BeginTake();
        }
        else
        {
            Mode = ShopScreenMode.Menu;
            ClampMenuSelection();
        }
    }

    /// <summary>money.pas:AppraiseMenu, lines 769-773.</summary>
    private void BeginAppraise()
    {
        if (CurrentCharacter is not { } current)
        {
            return;
        }
        if (current.Money.Gems == 0 && current.Money.Jewelry == 0)
        {
            Message = "No Gems or Jewelry";
            return;
        }
        AppraiseSelection = 0;
        Mode = ShopScreenMode.Appraise;
    }

    private void ChooseAppraisal(char key)
    {
        if (CurrentCharacter is not { } current)
        {
            Mode = ShopScreenMode.Menu;
            return;
        }
        var kind = key switch
        {
            'G' when current.Money.Gems > 0 => AppraisalKind.Gem,
            'J' when current.Money.Jewelry > 0 => AppraisalKind.Jewelry,
            _ => (AppraisalKind?)null,
        };
        if (kind is null)
        {
            Mode = ShopScreenMode.Menu;
            ClampMenuSelection();
            return;
        }
        shownCollection = BuildCollectionLines(current);
        Offer = shop.BeginAppraisal(current, kind.Value);
        AppraiseActionSelection = 0;
        Mode = ShopScreenMode.AppraiseAction;
    }

    private void ChooseAppraisalAction(char key)
    {
        if (Offer is not { } offer ||
            CurrentCharacter is not { } current)
        {
            Mode = ShopScreenMode.Menu;
            return;
        }
        shop.CompleteAppraisal(
            current,
            offer,
            key == 'K' ? AppraisalAction.Keep : AppraisalAction.Sell);
        Offer = null;
        if (current.Money.Gems == 0 && current.Money.Jewelry == 0)
        {
            Mode = ShopScreenMode.Menu;
            ClampMenuSelection();
            return;
        }
        AppraiseSelection = Math.Min(
            AppraiseSelection,
            AppraiseOptions.Count - 1);
        Mode = ShopScreenMode.Appraise;
    }

    /// <summary>shop.pas:ShopMainMenu, lines 248-252: 1 (No) leaves.</summary>
    private void AnswerLeave(int index)
    {
        if (index == 1)
        {
            ExitRequested = true;
            return;
        }
        Mode = ShopScreenMode.Menu;
    }

    /// <summary>
    /// temple.pas:HealMenu, lines 406-408: back to the temple menu, whose
    /// options follow the pool a cure may have spent.
    /// </summary>
    private void EndHealIfDone()
    {
        if (Heal?.ExitRequested != true)
        {
            return;
        }
        Heal = null;
        Mode = ShopScreenMode.Menu;
        ClampMenuSelection();
    }

    /// <summary>
    /// Runs what a View input asked for, whether Enter or a hotkey chose
    /// it. The shop view is opened without Use (viewchar.pas:485-489
    /// offers it only camping, exploring or in combat).
    /// </summary>
    private void HandleViewResult(CharacterViewResult result)
    {
        switch (result.Kind)
        {
            case CharacterViewResultKind.Continue:
                return;
            case CharacterViewResultKind.Exit:
                EndView();
                return;
            case CharacterViewResultKind.UseItem:
                throw new InvalidOperationException(
                    "The shop view does not offer Use.");
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(result),
                    result.Kind,
                    "Unknown character view result.");
        }
    }

    private void EndView()
    {
        CharacterView = null;
        Mode = ShopScreenMode.Menu;
    }

    private void ClampMenuSelection() =>
        MenuSelection = Math.Min(MenuSelection, MenuOptions.Count - 1);

    private static string ItemName(Item item) =>
        ItemDisplayNameService.Format(item);

    private static IReadOnlyList<string> BuildCollectionLines(
        Character current) =>
    [
        CollectionLine(current.Money.Gems, "Gem", "Gems"),
        CollectionLine(
            current.Money.Jewelry,
            "piece of Jewelry",
            "pieces of Jewelry"),
    ];

    private static string CollectionLine(
        long count,
        string singular,
        string plural) =>
        count switch
        {
            0 => string.Empty,
            1 => $"1 {singular}",
            _ => $"{count} {plural}",
        };

    // money.pas:ParseMoneyType, lines 418-455.
    private static string TakeTypeName(CoinType coin) =>
        coin switch
        {
            CoinType.Gems => "Gems ",
            CoinType.Platinum => "platinum ",
            CoinType.Bronze => "bronze ",
            CoinType.Silver => "silver ",
            CoinType.Steel => "steel ",
            CoinType.Copper => "Copper ",
            CoinType.Jewelry => "Jewelry ",
            _ => string.Empty,
        };
}
