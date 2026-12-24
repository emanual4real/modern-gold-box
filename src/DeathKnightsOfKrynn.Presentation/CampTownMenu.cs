using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>The three town screens that share the camp's character sheet, items and money flows.</summary>
public enum TownKind
{
    None,
    Shop,
    Temple,
    Vault,

    /// <summary>The treasure screen after a fight (postcbt.pas:LootMenu).</summary>
    Loot,

    /// <summary>The party menu (chargen.pas:MainMenu).</summary>
    Party,
}

/// <summary>
/// shop.pas:ShopMainMenu (163-224), temple.pas:TempleMainMenu (261-) and vault.pas:PoolVault (11-): the horizontal menu of each, with the
/// money choices (Take, Pool, Share, the vault's Money) and the question on leaving with money left. The view, items and spells of a
/// character are the camp's flows, which read <see cref="ICampState.Interface"/> for the words that apply.
/// </summary>
// Unimplemented: the vault file on disk (saveload.pas:LoadVault, WriteVaultFile); the session keeps the vault in memory.
// Unimplemented: the picture behind the screens (charhlp.pas:DisplayNoncombatInterface for SHOP_TEMPLE and IN_VAULT draw a portrait,
// which needs the picture formats, A5); the host draws the exploration view instead.
public sealed partial class CampMenu
{
    public const string ShopWords = "Buy View Take Pool Share Appraise Exit";
    public const string TempleWords = "Heal View Take Pool Share Appraise Exit";
    public const string VaultWords = "View Take Pool Money Items Exit";
    public const string SelectMenuText = "Select";
    public const string TakePromptTail = " will you take? ";
    public const string HowMany = "How many ";
    public const string LeftMoney1 = "as you leave a man says, \"excuse me but you have left some money here.\" ";
    public const string LeftMoney2 = "do you want to go back and get your money?";

    private TownKind town;
    private int townChoice = 1;
    private InterfaceState townReturn;

    /// <summary>Called when a town screen ends, after the interface state is put back.</summary>
    public Action? TownClosed { get; set; }

    /// <summary>The interface state the menus are for, so the host passes the click rules the right one.</summary>
    public InterfaceState Interface => state.Interface;

    /// <summary>Opens the shop, temple or vault: the pool starts empty (not in the vault) and the menu comes up with its first choice after Buy.</summary>
    public void BeginTown(IndexedCanvas canvas, TownKind kind, IEnumerable<DeathKnightsOfKrynn.Core.Characters.Item>? stock = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        town = kind;
        townReturn = state.Interface;
        state.Interface = kind == TownKind.Vault ? InterfaceState.InVault : InterfaceState.ShopTemple;
        verticalClick.Interface = state.Interface;
        if (kind == TownKind.Vault)
        {
            // vault.pas:30-36: the treasure list is emptied and the vault is loaded into it.
            state.LoadVault();
        }
        else
        {
            // shop.pas:178, temple.pas:272: FillChar(pooledMoney, 0).
            state.PooledMoney = (0, 0, 0);
            if (stock is not null)
            {
                state.TreasureItems.Clear();
                foreach (var item in stock)
                {
                    state.TreasureItems.Add(item);
                }
            }
        }
        townChoice = 1;
        IsOpen = true;
        ReopenTown(canvas);
    }

    private MoneyPool Pool()
    {
        var pool = new MoneyPool();
        var (steel, gems, jewelry) = state.PooledMoney;
        pool.Coins[MoneyRules.Steel] = steel;
        pool.Coins[MoneyRules.Gems] = gems;
        pool.Coins[MoneyRules.Jewelry] = jewelry;
        return pool;
    }

    private void StorePool(MoneyPool pool) =>
        state.PooledMoney = ((int)pool.Coins[MoneyRules.Steel], (int)pool.Coins[MoneyRules.Gems], (int)pool.Coins[MoneyRules.Jewelry]);

    // money.pas:DetermineTreasure.
    private (bool Coins, bool Items) Treasure() =>
        MoneyRules.DetermineTreasure(Pool(), state.TreasureItems.Count > 0);

    private void ReopenTown(IndexedCanvas canvas)
    {
        if (town == TownKind.None)
        {
            return;
        }
        if (town == TownKind.Party)
        {
            flowEnd = EndParty;
            StartFlow(canvas, PartyFlow(canvas));
            return;
        }
        mode = Mode.Town;
        var (coins, items) = Treasure();
        var table = menu.Menu;
        Array.Fill(table.Ordinals, (byte)255);
        byte count = 0;
        if (town == TownKind.Loot)
        {
            ReopenLoot(canvas, coins, items, table, ref count);
            return;
        }
        if (town == TownKind.Vault)
        {
            table.AppendChoice(0, ref count);
            if (coins || items)
            {
                table.AppendChoice(1, ref count);
            }
            table.AppendChoice(2, ref count);
            if (state.Current is { } current && HasCoins(current))
            {
                table.AppendChoice(3, ref count);
            }
            if (state.Current is { Items.Count: > 0 })
            {
                table.AppendChoice(4, ref count);
            }
            table.AppendChoice(5, ref count);
        }
        else
        {
            for (byte i = 0; i <= 6; i++)
            {
                // Take (2) and Share (4) are for a pool that holds money.
                if (coins || (i != 2 && i != 4))
                {
                    table.AppendChoice(i, ref count);
                }
            }
        }
        table.SelectedChoice = townChoice;
        menu.Open(canvas, "", town switch { TownKind.Shop => ShopWords, TownKind.Temple => TempleWords, _ => VaultWords });
    }

    private void RedisplayParty(IndexedCanvas canvas) =>
        panel.DisplayParty(canvas, state.Party, state.CurrentIndex, state.Interface, false);

    private void TownAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        townChoice = menu.Menu.SelectedChoice;
        var vault = town == TownKind.Vault;
        if (town == TownKind.Loot)
        {
            LootAnswer(canvas, answer, extended);
            return;
        }
        if (extended)
        {
            if (answer == Escape)
            {
                // shop.pas:196-198, temple.pas:287-289 and vault.pas:51-53: Escape is Exit.
                answer = vault ? (byte)5 : (byte)6;
            }
            else
            {
                if (answer is Up or Down)
                {
                    SelectAdjacent(canvas, answer);
                }
                RedisplayParty(canvas);
                ReopenTown(canvas);
                return;
            }
        }
        if (vault)
        {
            VaultAnswer(canvas, answer);
        }
        else
        {
            ShopTempleAnswer(canvas, answer);
        }
    }

    private void ShopTempleAnswer(IndexedCanvas canvas, byte answer)
    {
        switch (answer)
        {
            case 1:
                flowEnd = null;
                StartView(canvas);
                return;
            case 2:
                flowEnd = AfterMoneyRedraw;
                StartFlow(canvas, TakeMoneyFlow(canvas));
                return;
            case 3:
                // DECIDED (user, 2026-12-23, Fix; SH-D6): shop.pas:219-220 redraw the interface after Pool when the last Appraise found something,
                // a flag Pool leaves alone; Pool does not redraw it here.
                PoolParty();
                RedisplayParty(canvas);
                ReopenTown(canvas);
                return;
            case 4:
                SharePool();
                RedisplayParty(canvas);
                ReopenTown(canvas);
                return;
            case 5:
                // shop.pas:219 redraws the interface after every Appraise; temple.pas:309-311 only when something was appraised.
                appraiseOk = true;
                flowEnd = town == TownKind.Shop ? AfterMoneyRedraw : c => { if (appraiseOk) { AfterMoneyRedraw(c); } else { ReopenTown(c); } };
                StartFlow(canvas, AppraiseFlow(canvas));
                return;
            case 6:
                flowEnd = ReopenTown;
                StartFlow(canvas, LeaveTownFlow(canvas));
                return;
            case 0 when town == TownKind.Shop:
                flowEnd = AfterMoneyRedraw;
                StartFlow(canvas, BuyFlow(canvas));
                return;
            case 0 when town == TownKind.Temple:
                flowEnd = AfterMoneyRedraw;
                StartFlow(canvas, HealFlow(canvas));
                return;
            default:
                ReopenTown(canvas);
                return;
        }
    }

    private void VaultAnswer(IndexedCanvas canvas, byte answer)
    {
        switch (answer)
        {
            case 0:
                StartView(canvas);
                return;
            case 2:
                PoolParty();
                RedisplayParty(canvas);
                ReopenTown(canvas);
                return;
            case 3:
                // vault.pas:64-66: DropMoneyMenu(False), which the sheet's form stands in for.
                // PORT DEFECT: vault.pas:64-66 call DropMoneyMenu in its lower-window form (onSheet = False); the camp has only the sheet's
                // form, so the vault drops money from the character sheet (the choices and amounts are the same).
                flowEnd = AfterMoneyRedraw;
                StartFlow(canvas, DropMoneyFlow(canvas));
                return;
            case 4:
                // vault.pas:67-70: UseItemMenu, then the interface is drawn again.
                itemsFromTown = true;
                StartItems(canvas);
                return;
            case 5:
                EndTown(canvas);
                return;
            default:
                // vault.pas:60-62: PostCbt.LootTakeMenu.
                flowEnd = AfterMoneyRedraw;
                StartFlow(canvas, LootTakeFlow(canvas));
                return;
        }
    }

    // The interface is drawn again (charhlp.pas:DisplayNoncombatInterface), then the menu comes back.
    private void AfterMoneyRedraw(IndexedCanvas canvas)
    {
        RedrawRequested = true;
        afterRedraw = ReopenTown;
        mode = Mode.Pause;
    }

    private void PoolParty()
    {
        var pool = Pool();
        var party = state.Party.ToList();
        MoneyRules.PoolMoney(party, pool);
        ReplaceChanged(party);
        StorePool(pool);
    }

    private void SharePool()
    {
        var pool = Pool();
        var party = state.Party.ToList();
        MoneyRules.ShareMoney(party, pool);
        ReplaceChanged(party);
        StorePool(pool);
    }

    private void ReplaceChanged(List<DeathKnightsCharacter> party)
    {
        for (var i = 0; i < party.Count; i++)
        {
            if (!ReferenceEquals(party[i], state.Party[i]))
            {
                state.ReplaceMember(i, party[i]);
            }
        }
    }

    // money.pas:359-424 TakeMoneyMenu: choose a coin of the pool, say how many, take it; again while the pool holds money.
    private IEnumerable<bool> TakeMoneyFlow(IndexedCanvas canvas)
    {
        while (true)
        {
            frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);
            var pool = Pool();
            var rows = new List<VerticalMenuRow>();
            coinTypes = [];
            // The source prepends each row as it goes from steel to jewelry, so the list reads jewelry, gems, steel.
            for (var type = MoneyRules.Jewelry; type >= MoneyRules.Steel; type--)
            {
                if (pool.Coins[type] > 0)
                {
                    rows.Add(new VerticalMenuRow(MoneyNames[4 + type] + " " + pool.Coins[type], false));
                    coinTypes.Add(type);
                }
            }
            coinResult = -1;
            if (rows.Count > 0)
            {
                menu.Menu.EnableChoices(1);
                menu.Menu.SelectedChoice = 1;
                mode = Mode.Coin;
                if (vertical.Open(canvas, SelectCoinQuery, SelectMenuText, rows, 2, 2, 15, 8, true, 1, 0, 0, true) is null)
                {
                    yield return true;
                }
            }
            if (coinResult < 0 || coinResult >= coinTypes.Count)
            {
                yield break;
            }
            var chosen = coinTypes[coinResult];
            var typeName = MoneyNames[4 + chosen] + " ";
            var query = (chosen == MoneyRules.Gems ? HowMany : HowMuch) + typeName + TakePromptTail;
            foreach (var step in AmountFlow(canvas, (ushort)pool.Coins[chosen], query))
            {
                yield return step;
            }
            var character = state.Current!;
            // money.pas:TakeMoney: an amount that would overload the character is refused whole.
            if (!MoneyRules.TakeMoney(character, pool, amountResult, chosen))
            {
                BeginBottomLine(canvas, Overloaded);
                yield return true;
            }
            state.Current = character;
            StorePool(pool);
            if (!MoneyRules.RefreshTreasureActive(pool))
            {
                continue;
            }
            yield break;
        }
    }

    // shop.pas:210-218 and temple.pas:293-302: leaving with money in the pool asks first.
    private IEnumerable<bool> LeaveTownFlow(IndexedCanvas canvas)
    {
        var (leftCoins, leftItems) = Treasure();
        if (town == TownKind.Loot ? !(leftCoins || leftItems) : !leftCoins)
        {
            EndTown(canvas);
            yield break;
        }
        var shop = town == TownKind.Shop;
        var window = new MessageWindow(text);
        if (town == TownKind.Loot)
        {
            // postcbt.pas:476-481: the treasure left, the question defaults to No.
            window.Print(canvas, 1, 17, 38, 22, LightGreen, 0, true, TreasureLeft1);
            window.Print(canvas, 1, 17, 38, 22, White, 0, false, TreasureLeft2);
            menu.OpenYesNo(canvas, "", 1);
            mode = Mode.Question;
            yield return true;
            if (!questionYes)
            {
                EndTown(canvas);
                yield break;
            }
            CanvasText.ClearRect(canvas, 1, 17, 38, 22);
            yield break;
        }
        window.Print(canvas, 1, 17, 38, 22, LightGreen, 0, true, LeftMoney1);
        // DECIDED (user, 2026-12-23, Fix; T-D4): temple.pas clears the window for the second line, so the notice is gone before the question can be
        // read; the shop adds to it (shop.pas), and the temple does the same here.
        window.Print(canvas, 1, 17, 38, 22, shop ? White : LightGreen, 0, false, LeftMoney2);
        menu.OpenYesNo(canvas, "", shop ? 0 : 1);
        mode = Mode.Question;
        yield return true;
        if (!questionYes)
        {
            EndTown(canvas);
            yield break;
        }
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
    }

    private void EndTown(IndexedCanvas canvas)
    {
        if (town == TownKind.Vault)
        {
            // vault.pas:95: SaveLoad.WriteVaultFile.
            state.WriteVault();
        }
        else if (town == TownKind.Loot)
        {
            // postcbt.pas:566-572: what is left of the treasure is freed.
            state.TreasureItems.Clear();
        }
        // PORT DEFECT: temple.pas:261-313 never put the interface state back and shop.pas:223 does; both are put back so the host's
        // exploration screen is the one it left.
        state.Interface = townReturn;
        verticalClick.Interface = townReturn;
        town = TownKind.None;
        IsOpen = false;
        flowEnd = null;
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        TownClosed?.Invoke();
    }
}
