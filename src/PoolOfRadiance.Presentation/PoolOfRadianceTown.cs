using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Treasure;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;
using PoolOfRadiance.Core.Town;

namespace PoolOfRadiance.Presentation;

/// <summary>The shop (OVL06.PAS:ShopMain) and temple (OVL04.PAS:VisitTemple), on the shared screens.</summary>
// DECIDED (user, 2026-12-27): the shared screens with DKK's words; prices are in gold.
public sealed partial class PoolOfRadianceFrontEnd
{
    private readonly PoolTreasure treasure;
    private ShopTempleScreen? town;
    private TreasureScreen? take;
    private ShopTempleKind townKind;

    /// <summary>The party is in a shop or temple.</summary>
    public bool Visiting => town is not null || loot is not null;

    /// <summary>The party enters a shop or temple a script opened. The money pooled there starts empty.</summary>
    public void Visit(IndexedCanvas canvas, IPoolCampView view, ShopTempleKind kind)
    {
        ArgumentNullException.ThrowIfNull(view);
        campView = view;
        townKind = kind;
        treasure.ClearMoney();
        current = Math.Clamp(current, 0, party.Count - 1);
        town = new ShopTempleScreen(text, InterfaceState.ShopTemple, new TownHost(this));
        DrawTown(canvas);
        town.Open(canvas);
        Pump(canvas);
    }

    // The screen behind a shop or temple, or behind the treasure menu.
    private void DrawTown(IndexedCanvas canvas)
    {
        if (loot is not null)
        {
            campView!.DrawLoot(canvas, current);
        }
        else
        {
            campView!.DrawVisit(canvas, current);
        }
    }

    private InterfaceState ViewingState =>
        viewingFight ? InterfaceState.InCombat : loot is not null ? InterfaceState.Loot : town is null ? InterfaceState.MainMenu : InterfaceState.ShopTemple;

    // True while the shop or temple waits for input; false once it has been moved on.
    private bool PumpTown(IndexedCanvas canvas)
    {
        if (view is not null)
        {
            return true;
        }
        if (take is not null)
        {
            if (take.Request != TreasureRequest.Closed)
            {
                return true;
            }
            take = null;
            town!.Continue(canvas);
            return false;
        }
        switch (town!.Request)
        {
            case ShopTempleRequest.View:
                view = new CharacterViewScreen(text, new ViewHost(this));
                view.Open(canvas);
                return false;
            case ShopTempleRequest.TakeMoney:
                take = new TreasureScreen(text, InterfaceState.ShopTemple, new TakeHost(this, loot: false));
                take.OpenTakeMoney(canvas);
                return false;
            case ShopTempleRequest.Redraw:
                DrawTown(canvas);
                town.Continue(canvas);
                return false;
            case ShopTempleRequest.Closed:
                town = null;
                return false;
            default:
                return true;
        }
    }

    private void DrawTownRoster(IndexedCanvas canvas) =>
        roster.DisplayParty(canvas, party, current, InterfaceState.ShopTemple, false);

    private IReadOnlyList<IMoneyHolder> Holders => [.. party.Select(member => new PoolMoneyHolder(member))];

    private static int[] CoinTypes => [.. Enumerable.Range(0, PoolMoneyHolder.Kinds)];

    private void PoolPartyMoney() => PartyMoneyRules.Pool(Holders, treasure.Money, CoinTypes);

    private void SharePoolMoney() => PartyMoneyRules.Share(Holders, treasure.Money, CoinTypes);

    private void SelectAdjacentMember(byte key) => current = PartyOrder.Adjacent(party.Count, current, key);

    private sealed class TownHost(PoolOfRadianceFrontEnd end) : IShopTempleHost
    {
        private PoolCharacter Member => end.party[end.current];

        public ShopTempleKind Kind => end.townKind;

        public bool HasMoney => end.treasure.HasMoney;

        public void Pool() => end.PoolPartyMoney();

        public void Share() => end.SharePoolMoney();

        public IReadOnlyList<ShopGoods> Goods =>
            [.. end.treasure.Items.Select(item => new ShopGoods(
                PoolItemNames.Build(item, readiedColumn: false, PoolItemNames.DetectsMagic(end.party)), PoolShopRules.Price(item)))];

        // The values in gold pieces.
        public long MemberSteel => PoolCoins.GoldValue(Member);

        public long PooledSteel => PoolCoins.GoldValue(end.treasure.Money);

        public ShopSale Buy(int index)
        {
            var item = end.treasure.Items[index];
            var result = PoolShopRules.Buy(Member, end.treasure, item);
            if (result != PoolBuyResult.Bought)
            {
                return new ShopSale(result == PoolBuyResult.Overloaded
                    ? ShopSaleResult.Overloaded
                    : ShopSaleResult.NotEnoughMoney);
            }
            PoolCombatValues.Recalculate(Member, end.baseItems);
            return new ShopSale(ShopSaleResult.Bought, Member.Name,
                PoolItemNames.Build(item, readiedColumn: false, PoolItemNames.DetectsMagic(end.party)), item.Quantity > 0);
        }

        public int Gems => Member.Coins[(int)CoinKind.Gems];

        public int Jewelry => Member.Coins[(int)CoinKind.Jewelry];

        public ushort Appraise(bool gem) => PoolShopRules.Appraise(Member, gem, end.random);

        public string ValueSuffix => " gp.";

        public bool MayKeep => PoolShopRules.MayKeep(Member);

        public bool Resolve(bool gem, ushort value, bool keep) =>
            PoolShopRules.Resolve(Member, end.treasure, gem, value, keep);

        public void Recalculate() => PoolCombatValues.Recalculate(Member, end.baseItems);

        public IReadOnlyList<string> Services => [.. PoolTempleRules.Services.Select(service => service.Name)];

        public int ServiceListTop => 3;

        public TemplePatientLine Patient => new(Member.Name, Member.CurrentHitPoints, Member.MaximumHitPoints);

        public IEnumerable<TempleStep> Serve(int service)
        {
            var member = Member;
            var (cure, name, price) = PoolTempleRules.Services[service];
            return TempleCharge.Steps(
                end.text, end.roster, member, PoolTempleRules.NotNeeded(member, cure), name, price, "gold",
                () =>
                {
                    if (!PoolShopRules.Pay(member, end.treasure, price))
                    {
                        return null;
                    }
                    var more = PoolTempleRules.Apply(member, cure, end.random);
                    PoolCombatValues.Recalculate(member, end.baseItems);
                    return more is null ? ["is cured."] : ["is cured.", more];
                });
        }

        public int PartyCount => end.party.Count;

        public int CurrentIndex => end.current;

        public void SelectAdjacent(byte key) => end.SelectAdjacentMember(key);

        public void SelectMember(int index) => end.current = index;

        public PartyPanelBounds RosterArea => end.roster.Bounds;

        public bool LeaveQuestionChangesCharacter => false;

        public bool LeaveDefaultsToYes => Kind == ShopTempleKind.Shop;

        public bool ShowsLeaveNotice => true;

        public double MessageMilliseconds => end.TextDelay * 100;

        public void DrawWindow(IndexedCanvas canvas) =>
            PoolOfRadianceFrame.Window(canvas, end.graphics, 1, 1, 38, 22);

        public void DrawRowDivider(IndexedCanvas canvas)
        {
            PoolOfRadianceFrame.Window(canvas, end.graphics, 1, 1, 38, 15);
            PoolOfRadianceFrame.Window(canvas, end.graphics, 1, 17, 38, 22);
        }

        public void DrawName(IndexedCanvas canvas, int column, int row) =>
            end.roster.DisplayCreatureName(canvas, Member, column, row, false, InterfaceState.ShopTemple);

        public void DrawRoster(IndexedCanvas canvas) => end.DrawTownRoster(canvas);
    }

    // In a shop or temple only money is taken from the pool; found treasure has items too (OVL05.PAS:475-558).
    private sealed class TakeHost(PoolOfRadianceFrontEnd end, bool loot) : ITreasureHost
    {
        private List<int> Kinds => [.. CoinTypes.Where(kind => end.treasure.Money[kind] > 0)];

        public TreasureTexts Texts { get; } =
            new("Take: ", CharacterViewScreen.SelectCoinQuery, ShopTempleScreen.ItemsQuery,
                "There is still treasure left.  ", "Do you want to go back and claim your treasure?");

        public bool HasCoins => end.treasure.HasMoney;

        public bool HasItems => loot && end.treasure.Items.Count > 0;

        public bool Offers(TreasureCommand command) => command switch
        {
            TreasureCommand.Take => HasCoins || HasItems,
            TreasureCommand.Share => HasCoins,
            TreasureCommand.Detect => HasItems && end.TreasureDetect() is not null,
            _ => true,
        };

        public IReadOnlyList<TreasureCoin> Coins =>
            [.. Kinds.Select(kind => new TreasureCoin(
                kind, $"{PoolOfRadianceSheet.CoinNames[kind]} {end.treasure.Money[kind]}",
                (ushort)Math.Min(end.treasure.Money[kind], ushort.MaxValue),
                $"How much {PoolOfRadianceSheet.CoinNames[kind]} will you take? "))];

        public IReadOnlyList<string> ItemRows =>
            [.. end.treasure.Items.Select(item => PoolItemNames.Build(item, readiedColumn: false, PoolItemNames.DetectsMagic(end.party)))];

        public string? TakeCoins(int id, ushort amount) => PartyMoneyRules.Take(
            new PoolMoneyHolder(end.party[end.current]), end.treasure.Money, id, amount, out _)
            ? null
            : ItemsScreen.Overloaded;

        // OVL05.PAS:TakeLootItems (382-427): the item leaves the treasure unless the member cannot carry it.
        public string? TakeItem(int index)
        {
            var member = end.party[end.current];
            if (!PoolInventory.Give(member, end.treasure.Items[index]))
            {
                return ItemsScreen.Overloaded;
            }
            end.treasure.Items.RemoveAt(index);
            PoolCombatValues.Recalculate(member, end.baseItems);
            return null;
        }

        public void Pool() => end.PoolPartyMoney();

        public void Share() => end.SharePoolMoney();

        public int PartyCount => end.party.Count;

        public int CurrentIndex => end.current;

        public void SelectAdjacent(byte key) => end.SelectAdjacentMember(key);

        public void SelectMember(int index) => end.current = index;

        public PartyPanelBounds RosterArea => end.roster.Bounds;

        public bool LeaveQuestionChangesCharacter => false;

        public double MessageMilliseconds => end.TextDelay * 100;

        public void DrawWindow(IndexedCanvas canvas) =>
            PoolOfRadianceFrame.Window(canvas, end.graphics, 1, 1, 38, 22);

        public void DrawRoster(IndexedCanvas canvas) => end.DrawTownRoster(canvas);
    }
}
