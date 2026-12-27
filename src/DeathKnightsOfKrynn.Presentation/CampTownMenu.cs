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
/// The town screens: vault.pas:PoolVault (11-) here, the shop and temple on <see cref="ShopTempleScreen"/>. The view, items and spells of
/// a character are the camp's flows, which read <see cref="ICampState.Interface"/> for the words that apply.
/// </summary>
// Unimplemented: the vault file on disk (saveload.pas:LoadVault, WriteVaultFile); the session keeps the vault in memory.
// Unimplemented: the picture behind the screens (charhlp.pas:DisplayNoncombatInterface for SHOP_TEMPLE and IN_VAULT draw a portrait,
// which needs the picture formats, A5); the host draws the exploration view instead.
public sealed partial class CampMenu
{
    public const string VaultWords = "View Take Pool Money Items Exit";
    public const string SelectMenuText = "Select";
    public const string TakePromptTail = " will you take? ";
    public const string HowMany = "How many ";

    private TownKind town;
    private int townChoice = 1;
    private InterfaceState townReturn;
    private byte choiceAnswer;
    private bool choiceExtended;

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
        shopTemple = null;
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
        if (town == TownKind.Loot)
        {
            ReopenLoot(canvas);
            return;
        }
        if (town != TownKind.Vault)
        {
            ReopenShopTemple(canvas);
            return;
        }
        mode = Mode.Town;
        var (coins, items) = Treasure();
        var table = menu.Menu;
        Array.Fill(table.Ordinals, (byte)255);
        byte count = 0;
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
        table.SelectedChoice = townChoice;
        menu.Open(canvas, "", VaultWords);
    }

    private void RedisplayParty(IndexedCanvas canvas) =>
        panel.DisplayParty(canvas, state.Party, state.CurrentIndex, state.Interface, false);

    // vault.pas:PoolVault's menu; the shop's and temple's are ShopTempleScreen's.
    private void TownAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        townChoice = menu.Menu.SelectedChoice;
        if (extended)
        {
            if (answer != Escape)
            {
                if (answer is Up or Down)
                {
                    SelectAdjacent(canvas, answer);
                }
                RedisplayParty(canvas);
                ReopenTown(canvas);
                return;
            }
            // vault.pas:51-53: Escape is Exit.
            answer = 5;
        }
        VaultAnswer(canvas, answer);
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
                StartDropMoney(canvas, AfterMoneyRedraw);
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
                StartTake(canvas, false, AfterMoneyRedraw);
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
