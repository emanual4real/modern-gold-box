using ModernGoldBox.Core;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>shop.pas and temple.pas on the shared <see cref="ShopTempleScreen"/>.</summary>
public sealed partial class CampMenu
{
    private ShopTempleScreen? shopTemple;

    /// <summary>The dice of the appraisals (money.pas:RollDice and Random).</summary>
    public IRandom Random { get; set; } = new SystemRandom();

    // Opens the screen, or lets it go on after what it asked for.
    private void ReopenShopTemple(IndexedCanvas canvas)
    {
        mode = Mode.ShopTemple;
        shopTemple ??= new ShopTempleScreen(text, InterfaceState.ShopTemple, new ShopTempleHost(this, state, panel, frames));
        if (shopTemple.Request == ShopTempleRequest.Closed)
        {
            shopTemple.Open(canvas);
        }
        else
        {
            shopTemple.Continue(canvas);
        }
        ShopTempleAnswered(canvas);
    }

    // What the shared screen asks of the camp after a key, a click or time.
    private void ShopTempleAnswered(IndexedCanvas canvas)
    {
        switch (shopTemple!.Request)
        {
            case ShopTempleRequest.View:
                flowEnd = null;
                StartView(canvas);
                return;
            case ShopTempleRequest.TakeMoney:
                StartTake(canvas, true, ReopenShopTemple);
                return;
            case ShopTempleRequest.Redraw:
                // The interface is drawn again (charhlp.pas:DisplayNoncombatInterface), then the screen goes on.
                RedrawRequested = true;
                afterRedraw = ReopenShopTemple;
                mode = Mode.Pause;
                return;
            case ShopTempleRequest.Closed:
                EndTown(canvas);
                return;
        }
    }

    private void DrawMessage(IndexedCanvas canvas, DeathKnightsCharacter who, string message) => BeginMessage(canvas, who, message, false);

    /// <summary>The camp's money pool, a shop's goods and the temple's services.</summary>
    private sealed class ShopTempleHost(CampMenu camp, ICampState state, PartyPanel panel, DkkFrames frames) : IShopTempleHost
    {
        private DeathKnightsCharacter Current => state.Current!;

        public ShopTempleKind Kind => camp.town == TownKind.Temple ? ShopTempleKind.Temple : ShopTempleKind.Shop;

        public bool HasMoney => camp.Treasure().Coins;

        public void Pool() => camp.PoolParty();

        public void Share() => camp.SharePool();

        public IReadOnlyList<ShopGoods> Goods =>
            state.TreasureItems.Select(item => new ShopGoods(camp.NameOf(item), ShopRules.Price(item.Value, item.Quantity, state.PriceLevel)))
                .ToArray();

        public long MemberSteel => Current.Money.Steel;

        public long PooledSteel => state.PooledMoney.Steel;

        public ShopSale Buy(int index)
        {
            var item = state.TreasureItems[index];
            var character = Current;
            var pool = camp.Pool();
            switch (ShopRules.Buy(character, pool, item, state.PriceLevel, state.BaseItems!, state.PartyMoveModifier))
            {
                case BuyResult.Overloaded:
                    return new ShopSale(ShopSaleResult.Overloaded);
                case BuyResult.NotEnoughMoney:
                    return new ShopSale(ShopSaleResult.NotEnoughMoney);
                default:
                    state.Current = character;
                    camp.StorePool(pool);
                    return new ShopSale(ShopSaleResult.Bought, character.Identity.Name, camp.NameOf(item), item.Quantity > 0);
            }
        }

        public int Gems => Current.Money.Gems;

        public int Jewelry => Current.Money.Jewelry;

        public ushort Appraise(bool gem)
        {
            MoneyRules.TakeAppraisedCoin(Current, gem);
            var roll = camp.Random.Next(1, 100);
            return gem ? AppraisalValues.Gem(roll) : AppraisalValues.Jewel(roll, camp.Random);
        }

        public bool MayKeep => MoneyRules.MayKeepAppraised(Current);

        public bool Resolve(bool gem, ushort value, bool keep)
        {
            var character = Current;
            var pool = camp.Pool();
            var overflowed = MoneyRules.ResolveAppraised(character, pool, gem, value, keep);
            state.Current = character;
            camp.StorePool(pool);
            return overflowed;
        }

        public void Recalculate() => camp.RecalcCurrent();

        public IReadOnlyList<string> Services => TempleServices.ServiceNames().ToArray();

        public int ServiceListTop => 3;

        public TemplePatientLine Patient => new(Current.Identity.Name, Current.HitPoints.Current, Current.HitPoints.Maximum);

        public IEnumerable<TempleStep> Serve(int service) => camp.ServeTemple(service);

        public int PartyCount => state.Party.Count;

        public int CurrentIndex => state.CurrentIndex;

        public void SelectAdjacent(byte key) => state.SelectAdjacent(key);

        public void SelectMember(int index) => state.SelectMember(index);

        public PartyPanelBounds RosterArea => panel.Bounds;

        public bool LeaveQuestionChangesCharacter => false;

        // shop.pas:217 starts it on Yes, temple.pas:334 on No.
        public bool LeaveDefaultsToYes => Kind == ShopTempleKind.Shop;

        public bool ShowsLeaveNotice => true;

        public double MessageMilliseconds => state.TextDelay * 100;

        public void DrawWindow(IndexedCanvas canvas) => frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);

        public void DrawRowDivider(IndexedCanvas canvas) => frames.DrawRowDivider(canvas, state.MoonPhases);

        public void DrawName(IndexedCanvas canvas, int column, int row) =>
            panel.DisplayCreatureName(canvas, Current, column, row, false, state.Interface);

        public void DrawRoster(IndexedCanvas canvas) => camp.RedisplayParty(canvas);
    }
}
