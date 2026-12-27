using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;
using ChampionsOfKrynn.Core.Temple;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Shop;

/// <summary>
/// CoK's shop (shop.pas:ShopMainMenu) and, with <see cref="ForTemple"/>, its temple (temple.pas:TempleMainMenu) on the shared
/// <see cref="ShopTempleScreen"/>, <see cref="TreasureScreen"/> and character view, with CoK's rules behind them. The goods are the
/// pending treasure items and the money pool starts empty. The host gives it a canvas with <see cref="Open"/>, feeds it keys, clicks and
/// time, and after each looks at <see cref="ExitRequested"/>. <see cref="Layer"/> says which frame belongs behind the canvas.
/// </summary>
// DECIDED (user, 2026-12-27, compare/shop.md and money.md M-3, M-4): the shared screens, with DKK's wording, funds under the goods and
// Escape leaving, in place of CoK's (shop.pas:53-262, temple.pas:355-470, money.pas:753-911).
public sealed class ShopScreenSession
{
    /// <summary>
    /// The shortest time a message shows. The source pause is
    /// gameDelay * 100 ms, which is 0 at the fastest speed; this floor is
    /// an intentional, documented deviation so messages stay readable.
    /// </summary>
    public const double MinimumMessageSeconds = 0.5;

    /// <summary>The roster's columns and first row on the main screen (charhlp.pas:DisplayParty).</summary>
    public const int PanelLeft = 17;

    public const int PanelRight = 38;
    public const int PanelTop = 4;

    private readonly ShopSession shop;
    private readonly BaseItemCatalog catalog;
    private readonly IRandom? random;
    private readonly byte priceLevel;
    private readonly byte gameDelay;
    private readonly TempleService? temple;
    private IndexedCanvas? canvas;
    private CanvasText? text;
    private PartyRosterPanel? panel;
    private ShopTempleScreen? screen;
    private TreasureScreen? take;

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
        this.gameDelay = gameDelay;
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

    public Party Party { get; }
    public IReadOnlyList<Item> Stock { get; }
    public Money Pool => shop.Pool;
    public Character? CurrentCharacter => Party.Current;
    public bool ExitRequested { get; private set; }

    /// <summary>The character view while it is up.</summary>
    public CharacterViewSession? CharacterView { get; private set; }

    /// <summary>The result of the last paid temple cure, for callers and tests.</summary>
    public TempleServiceResult? LastCure { get; private set; }

    /// <summary>The frame behind what the canvas shows.</summary>
    public ShopLayer Layer =>
        CharacterView is not null ? ShopLayer.View
        : take is not null ? (take.OverWindow ? ShopLayer.Window : ShopLayer.Scene)
        : screen?.Layer switch
        {
            ShopTempleLayer.Window => ShopLayer.Window,
            ShopTempleLayer.ServiceList => ShopLayer.ServiceList,
            _ => ShopLayer.Scene,
        };

    private double MessageMilliseconds => Math.Max(MinimumMessageSeconds, gameDelay / 10.0) * 1000;

    /// <summary>Draws the menu into <paramref name="target"/>; does nothing when it is already there.</summary>
    public void Open(CanvasText canvasText, IndexedCanvas target)
    {
        ArgumentNullException.ThrowIfNull(canvasText);
        ArgumentNullException.ThrowIfNull(target);
        if (ReferenceEquals(canvas, target))
        {
            return;
        }
        canvas = target;
        text = canvasText;
        panel = new PartyRosterPanel(canvasText);
        screen = new ShopTempleScreen(canvasText, InterfaceState.ShopTemple, new ScreenHost(this));
        ClearCanvas(target);
        screen.Open(target);
        Answer();
    }

    /// <summary>One key, as <see cref="ShopTempleScreen.PressKey"/> reads it.</summary>
    public void PressKey(char key, bool extended = false)
    {
        if (CharacterView is { } view)
        {
            view.PressKey(key, extended);
            ViewAnswered();
        }
        else if (take is not null)
        {
            take.PressKey(canvas!, key, extended);
            TakeAnswered();
        }
        else if (screen is not null)
        {
            screen.PressKey(canvas!, key, extended);
            Answer();
        }
    }

    /// <summary>A click at a character cell.</summary>
    public void PressClick(int column, int row)
    {
        if (CharacterView is { } view)
        {
            view.PressClick(column, row);
            ViewAnswered();
        }
        else if (take is not null)
        {
            take.PressClick(canvas!, column, row);
            TakeAnswered();
        }
        else if (screen is not null)
        {
            screen.PressClick(canvas!, column, row);
            Answer();
        }
    }

    /// <summary>Time passes: a message's pause runs out.</summary>
    public void Advance(double elapsedMilliseconds)
    {
        if (CharacterView is { } view)
        {
            view.Advance(elapsedMilliseconds);
            ViewAnswered();
        }
        else if (take is not null)
        {
            take.Advance(canvas!, elapsedMilliseconds);
            TakeAnswered();
        }
        else if (screen is not null)
        {
            screen.Advance(canvas!, elapsedMilliseconds);
            Answer();
        }
    }

    /// <summary>After the view has had a key, a click or time: goes back to the menu when it was left.</summary>
    public void ViewAnswered()
    {
        if (CharacterView is not { } view)
        {
            return;
        }
        switch (view.Result.Kind)
        {
            case CharacterViewResultKind.Continue:
                return;
            case CharacterViewResultKind.Exit:
                CharacterView = null;
                ClearCanvas(canvas!);
                screen!.Continue(canvas!);
                Answer();
                return;
            default:
                // viewchar.pas:485-489 offers Use only camping, exploring or in combat.
                throw new InvalidOperationException("The shop view does not offer Use.");
        }
    }

    private static void ClearCanvas(IndexedCanvas target) => CanvasText.ClearRect(target, 0, 0, 39, 24);

    // What the shared screen asks for after a key, a click or time.
    private void Answer()
    {
        switch (screen!.Request)
        {
            case ShopTempleRequest.View when CharacterView is null:
                if (CurrentCharacter is not { } current)
                {
                    screen.Continue(canvas!);
                    Answer();
                    return;
                }
                CharacterView = new(Party, current, catalog, shop, random: random) { TextDelay = gameDelay };
                CharacterView.Open(text!, canvas!);
                break;
            case ShopTempleRequest.TakeMoney when take is null:
                take = new TreasureScreen(text!, InterfaceState.ShopTemple, new TakeHost(this));
                take.OpenTakeMoney(canvas!);
                TakeAnswered();
                break;
            case ShopTempleRequest.Redraw:
                // The interface behind the canvas is drawn every frame; only what was over it has to go.
                ClearCanvas(canvas!);
                screen.Continue(canvas!);
                Answer();
                break;
            case ShopTempleRequest.Closed:
                ExitRequested = true;
                break;
        }
    }

    private void TakeAnswered()
    {
        if (take?.Request != TreasureRequest.Closed)
        {
            return;
        }
        take = null;
        screen!.Continue(canvas!);
        Answer();
    }

    private void SelectAdjacent(byte key)
    {
        if (key == 72)
        {
            Party.SelectPrevious();
        }
        else
        {
            Party.SelectNext();
        }
    }

    private int CurrentIndex => Party.Members.ToList().FindIndex(member => ReferenceEquals(member, Party.Current));

    private PartyPanelBounds RosterArea => new(PanelLeft, PanelRight, PanelTop, PanelTop + Party.Members.Count - 1);

    // charhlp.pas:PrintCreatureMessage (lines 985-990): the name on row 18 and the text from row 19.
    private void DrawCreatureMessage(IndexedCanvas target, Character character, string message)
    {
        CanvasText.ClearRect(target, 1, 17, 38, 22);
        panel!.DisplayCreatureName(target, new PartyMemberView(character), 1, 18, false, InterfaceState.ShopTemple);
        new MessageWindow(text!).Print(target, 1, 19, 38, 22, 10, 0, true, message);
    }

    // temple.pas:HealMenu (355-409) with ConfirmCureAnyway and ConfirmCureCost (36-79): the price is asked, the character's coins or
    // else the pool pay it, and "is cured." follows any paid cure.
    private IEnumerable<TempleStep> Serve(int index)
    {
        var character = CurrentCharacter!;
        var kind = (TempleServiceKind)index;
        var cureAnyway = false;
        if (!TempleService.HasTreatableCondition(character, kind))
        {
            var yes = false;
            yield return new TempleQuestion(
                target => DrawCreatureMessage(target, character, NotNeededMessage(character, kind)),
                ShopTempleScreen.CastAnywayPrompt, answer => yes = answer);
            if (!yes)
            {
                yield break;
            }
            cureAnyway = true;
        }

        var pay = false;
        var price = $"{ServiceNames[index]} will only cost {TempleService.CostInSteel(kind)} steel pieces.";
        // A declined or unaffordable price stays in the window: ConfirmCureCost clears it only after a payment (lines 74-77).
        yield return new TempleQuestion(
            target =>
            {
                CanvasText.ClearRect(target, 1, 17, 38, 22);
                new MessageWindow(text!).Print(target, 1, 17, 38, 22, 10, 0, true, price);
            },
            "pay for cure ", answer => pay = answer, ClearsAfter: false);
        if (!pay)
        {
            yield break;
        }

        var result = temple!.Execute(character, kind, shop.Pool, acceptPayment: true, acceptCureWithoutCondition: cureAnyway);
        shop.ReplacePool(result.Pool);
        LastCure = result;
        if (result.Outcome == TempleServiceOutcome.InsufficientFunds)
        {
            yield return new TempleRefusal(ShopTempleScreen.NotEnoughMoneyText);
            yield break;
        }
        yield return new TempleNotice(target => DrawCreatureMessage(target, character, "is cured."));
    }

    private static string NotNeededMessage(Character character, TempleServiceKind kind) =>
        kind switch
        {
            TempleServiceKind.CureBlindness => "is not blind.",
            TempleServiceKind.CureDisease => "is not Diseased.",
            TempleServiceKind.NeutralizePoison => "is not poisoned.",
            TempleServiceKind.RemoveCurse => "is not cursed.",
            TempleServiceKind.StoneToFlesh => "is not stoned.",
            // temple.pas:RaiseDead, lines 214-220: a Silvanesti or Qualinesti elf cannot be raised, dead or not.
            TempleServiceKind.RaiseDead => character.Identity.Race < Race.HalfElf ? "cannot be raised." : "is not dead.",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "This service never asks first."),
        };

    // gdconsts.pas:templeMenuItems[1..10]. HealMenu allocates only ten list members (temple.pas, line 370), so the eleventh, "Exit",
    // is never listed.
    // SOURCE DEFECT: temple.pas:HealMenu passes its local selectionIndex to MenuVertical uninitialized (lines 362 and 386-387), so the
    // first highlight depends on stack contents; C# has to start on a defined row, the first.
    private static readonly string[] ServiceNames =
    [
        "Cure Blindness",
        "Cure Disease",
        "Cure Light Wounds",
        "Cure Serious Wounds",
        "Cure Critical Wounds",
        "Heal",
        "Neutralize Poison",
        "Raise Dead",
        "Remove Curse",
        "Stone to Flesh",
    ];

    private static int Count(long coins) => (int)Math.Min(coins, int.MaxValue);

    /// <summary>The pool, the goods and the temple's services of CoK.</summary>
    private sealed class ScreenHost(ShopScreenSession owner) : IShopTempleHost
    {
        private AppraisalOffer? offer;

        private Character Current => owner.CurrentCharacter!;

        public ShopTempleKind Kind => owner.IsTemple ? ShopTempleKind.Temple : ShopTempleKind.Shop;

        public bool HasMoney => owner.Pool != Money.Empty;

        public void Pool() => owner.shop.PoolMoney();

        public void Share() => owner.shop.ShareMoney();

        public IReadOnlyList<ShopGoods> Goods =>
            owner.Stock.Select(item => new ShopGoods(
                ItemDisplayNameService.Format(item), ShopPricingRules.ListingPrice(item, owner.priceLevel))).ToArray();

        public long MemberSteel => MoneyRules.CoinValueInSteel(Current.Money);

        public long PooledSteel => MoneyRules.CoinValueInSteel(owner.Pool);

        public ShopSale Buy(int index)
        {
            var buyer = Current;
            var item = owner.Stock[index];
            return owner.shop.Buy(buyer, item, owner.priceLevel).Outcome switch
            {
                ShopPurchaseOutcome.Bought => new ShopSale(
                    ShopSaleResult.Bought, buyer.Identity.Name, ItemDisplayNameService.Format(item), item.Quantity > 0),
                ShopPurchaseOutcome.InsufficientFunds => new ShopSale(ShopSaleResult.NotEnoughMoney),
                ShopPurchaseOutcome.Overloaded => new ShopSale(ShopSaleResult.Overloaded),
                // SOURCE DEFECT: shop.pas:ShopBuyMenu leaves the price unset for a level outside the eight named ones; the port
                // refuses the sale instead of charging an undefined price.
                _ => new ShopSale(ShopSaleResult.NoPrice),
            };
        }

        public int Gems => Count(Current.Money.Gems);

        public int Jewelry => Count(Current.Money.Jewelry);

        public ushort Appraise(bool gem)
        {
            offer = owner.shop.BeginAppraisal(Current, gem ? AppraisalKind.Gem : AppraisalKind.Jewelry);
            return offer.Value;
        }

        public bool MayKeep => offer?.MustSell == false;

        public bool Resolve(bool gem, ushort value, bool keep)
        {
            var before = owner.Pool;
            owner.shop.CompleteAppraisal(Current, offer!, keep ? AppraisalAction.Keep : AppraisalAction.Sell);
            offer = null;
            return owner.Pool != before;
        }

        // The appraisal keeps the character's load itself.
        public void Recalculate()
        {
        }

        public IReadOnlyList<string> Services => ServiceNames;

        public int ServiceListTop => 4;

        public TemplePatientLine Patient => new(Current.Identity.Name, Current.CurrentHitPoints, Current.MaximumHitPoints);

        public IEnumerable<TempleStep> Serve(int service) => owner.Serve(service);

        public int PartyCount => owner.Party.Members.Count;

        public int CurrentIndex => owner.CurrentIndex;

        public void SelectAdjacent(byte key) => owner.SelectAdjacent(key);

        public void SelectMember(int index) => owner.Party.TrySelectIndex(index);

        public PartyPanelBounds RosterArea => owner.RosterArea;

        // eclmenu.pas:MenuHorizontalCharacterSelect, lines 947-951.
        public bool LeaveQuestionChangesCharacter => true;

        public bool LeaveDefaultsToYes => true;

        // DECIDED (user, 2026-12-27): temple.pas:TempleMainMenu (CoK 450-453) clears the window for the question, so the priest's
        // notice is never read; DKK's stays on screen with the question, as here.
        public bool ShowsLeaveNotice => true;

        public double MessageMilliseconds => owner.MessageMilliseconds;

        // The frames and the roster are on the text grid; the canvas over it only has to lose what was drawn before.
        public void DrawWindow(IndexedCanvas canvas) => ClearCanvas(canvas);

        public void DrawRowDivider(IndexedCanvas canvas) => ClearCanvas(canvas);

        public void DrawName(IndexedCanvas canvas, int column, int row) =>
            owner.panel!.DisplayCreatureName(canvas, new PartyMemberView(Current), column, row, false, InterfaceState.ShopTemple);

        public void DrawRoster(IndexedCanvas canvas)
        {
        }
    }

    /// <summary>The pool's coins for money.pas:TakeMoneyMenu; a shop has no treasure items to take and no treasure menu.</summary>
    private sealed class TakeHost(ShopScreenSession owner) : ITreasureHost
    {
        public TreasureTexts Texts { get; } = new("Take: ", "Select type of coin ", "Items: ", "", "");

        public bool HasCoins => owner.Pool != Money.Empty;

        public bool HasItems => false;

        public bool Offers(TreasureCommand command) => false;

        public IReadOnlyList<TreasureCoin> Coins => TreasureCoinRows.Of(owner.Pool);

        public IReadOnlyList<string> ItemRows => [];

        // money.pas:TakeMoneyMenu, lines 505-518, and TakeMoney.
        public string? TakeCoins(int id, ushort amount) =>
            owner.CurrentCharacter is { } current && !owner.shop.Take(current, (CoinType)id, amount).Succeeded
                ? "Overloaded"
                : null;

        public string? TakeItem(int index) => null;

        public void Pool() => owner.shop.PoolMoney();

        public void Share() => owner.shop.ShareMoney();

        public int PartyCount => owner.Party.Members.Count;

        public int CurrentIndex => owner.CurrentIndex;

        public void SelectAdjacent(byte key) => owner.SelectAdjacent(key);

        public void SelectMember(int index) => owner.Party.TrySelectIndex(index);

        public PartyPanelBounds RosterArea => owner.RosterArea;

        public bool LeaveQuestionChangesCharacter => true;

        public double MessageMilliseconds => owner.MessageMilliseconds;

        public void DrawWindow(IndexedCanvas canvas) => ClearCanvas(canvas);

        public void DrawRoster(IndexedCanvas canvas)
        {
        }
    }
}
