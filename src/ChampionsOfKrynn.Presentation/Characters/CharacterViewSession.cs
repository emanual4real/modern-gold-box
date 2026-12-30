using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.MainMenu;
using Krynn.Core.Characters;
using Krynn.Core.Items;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using Item = ChampionsOfKrynn.Core.Items.Item;

namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>
/// CoK's View Character: viewchar.pas:ViewCharMenu and UseItemMenu on the shared <see cref="CharacterViewScreen"/> and
/// <see cref="ItemsScreen"/>, with CoK's rules behind them. The host gives it a canvas with <see cref="Open"/>, feeds it keys, clicks and
/// time, and after each acts on the result. <see cref="Layer"/> says which frame belongs behind the canvas.
/// </summary>
// DECIDED (user, 2026-12-27, compare/viewchar.md VC-15, VC-16): the shared screens, with DKK's wording and its Yes default on a deal, in
// place of CoK's (viewchar.pas:300-1191).
public sealed class CharacterViewSession
{
    private const byte Down = 80;

    private readonly Party party;
    private readonly BaseItemCatalog? baseItems;
    private readonly ShopSession? shop;
    private readonly Action<CoinType, long>? moneyDropped;
    private readonly CharacterSheetBuilder sheetBuilder = new();
    private readonly PartyMoneyService money = new();
    private readonly bool inCombat;
    // Receives a removal whose handler the core could not finish (viewchar.pas:598-602, fxengine.pas:286-287).
    private readonly IRandom? random;
    private readonly bool itemUseAllowed;
    private readonly bool antiMagic;
    private readonly bool itemMenuOnly;
    private Character? lastTradeTarget;
    private IndexedCanvas? canvas;
    private CanvasText? text;
    private PartyRosterPanel? panel;
    private CharacterSheetPanel? sheetPanel;
    private CharacterViewScreen? view;
    private ItemsScreen? items;
    private SpellListMenu? spells;
    private MessagePause? useMessage;
    private MenuClickContext? clickContext;
    private bool spellsShown;
    private bool exit;

    public CharacterViewSession(
        Party party,
        Character character,
        BaseItemCatalog? baseItems = null,
        ShopSession? shop = null,
        bool inCombat = false,
        bool itemUseAllowed = false,
        bool itemMenuOnly = false,
        bool antiMagic = false,
        Action<CoinType, long>? moneyDropped = null,
        IRandom? random = null)
    {
        this.random = random;
        // money.pas:387-393 DropMoney: in the LOOT and SHOP_TEMPLE interface states the dropped coins go into treasureMoney, the pool;
        // elsewhere they are lost. A shop's pool is the default.
        this.moneyDropped = moneyDropped ?? (shop is not null ? shop.AddDroppedMoney : null);
        this.party = party ?? throw new ArgumentNullException(nameof(party));
        Character = character ?? throw new ArgumentNullException(nameof(character));
        if (!party.Members.Contains(character))
        {
            throw new ArgumentException("The character must belong to the party.", nameof(character));
        }
        this.baseItems = baseItems;
        // viewchar.pas:ItemMenu, lines 498-501: Sell and Id are offered only in a shop or temple (interface state SHOP_TEMPLE).
        this.shop = shop;
        // viewchar.pas:ViewCharMenu line 357 and UseItemMenu line 491: Trade is not offered while the interface is IN_COMBAT.
        this.inCombat = inCombat;
        // viewchar.pas:UseItemMenu lines 485-489: Use needs an interface of CAMPING, OVERLAND or VIEW_3D, or IN_COMBAT with the round's
        // itemUseAllowed set; the host decides that.
        this.itemUseAllowed = itemUseAllowed;
        // viewchar.pas:UseItemMenu line 485: Use is also withheld while zone 0's ANTI_MAGIC word ($4BE5) is nonzero.
        this.antiMagic = antiMagic;
        // combat.pas:257-262: the combat Use command runs UseItemMenu by itself; leaving it returns to the caller, not to a sheet.
        this.itemMenuOnly = itemMenuOnly;
        if (itemMenuOnly && character.Inventory.Count == 0)
        {
            throw new ArgumentException("The item menu needs at least one item.", nameof(character));
        }
    }

    public Character Character { get; }

    /// <summary>The frame behind what the canvas shows.</summary>
    public CharacterViewLayer Layer { get; private set; } = CharacterViewLayer.Sheet;

    /// <summary>GDVars options gameDelay: how long a message stays.</summary>
    public byte TextDelay { get; set; } = 4;

    /// <summary>The host's last message about an item's use (<see cref="CompleteItemUse"/>).</summary>
    public string Status { get; private set; } = string.Empty;

    /// <summary>
    /// The readied, usable item the player chose Use for (viewchar.pas:520-528). The host runs viewchar.pas:UseItem for it, then calls
    /// <see cref="CompleteItemUse"/>.
    /// </summary>
    public Item? ItemUseRequest { get; private set; }

    public CharacterViewResult Result =>
        ItemUseRequest is { } item ? CharacterViewResult.UseItem(item)
        : exit ? CharacterViewResult.Exit
        : CharacterViewResult.Continue;

    private InterfaceState Interface =>
        shop is not null ? InterfaceState.ShopTemple : inCombat ? InterfaceState.InCombat : InterfaceState.Camping;

    // Each input returns what it changed: the result is given once, by the input that made it, so a host that asks again every frame does
    // not act twice on one Use or Exit.
    /// <summary>Draws the view into <paramref name="target"/>; does nothing when it is already there.</summary>
    public CharacterViewResult Open(CanvasText canvasText, IndexedCanvas target)
    {
        ArgumentNullException.ThrowIfNull(canvasText);
        ArgumentNullException.ThrowIfNull(target);
        if (ReferenceEquals(canvas, target))
        {
            return CharacterViewResult.Continue;
        }
        canvas = target;
        text = canvasText;
        panel = new PartyRosterPanel(canvasText);
        sheetPanel = new CharacterSheetPanel(canvasText, panel);
        view = new CharacterViewScreen(canvasText, new ViewHost(this));
        items = new ItemsScreen(canvasText, panel, new ItemsHost(this));
        spells = new SpellListMenu(canvasText);
        useMessage = new MessagePause(canvasText);
        clickContext = new MenuClickContext { Interface = Interface };
        CanvasText.ClearRect(target, 0, 0, 39, 24);
        if (itemMenuOnly)
        {
            items.Open(target);
            ItemsAnswered();
        }
        else
        {
            view.Open(target);
            ViewAnswered();
        }
        return Result;
    }

    /// <summary>One key, as <see cref="ItemsScreen.PressKey"/> reads it.</summary>
    public CharacterViewResult PressKey(char key, bool extended = false)
    {
        if (!TakesInput)
        {
            return CharacterViewResult.Continue;
        }
        if (spellsShown)
        {
            if (spells!.PressKey(canvas!, key, extended))
            {
                LeaveSpells();
            }
        }
        else if (items!.IsOpen)
        {
            items.PressKey(canvas!, key, extended);
            ItemsAnswered();
        }
        else
        {
            view!.PressKey(canvas!, key, extended);
            ViewAnswered();
        }
        return Result;
    }

    /// <summary>A click at a character cell.</summary>
    public CharacterViewResult PressClick(int column, int row)
    {
        if (!TakesInput)
        {
            return CharacterViewResult.Continue;
        }
        if (spellsShown)
        {
            if (spells!.PressClick(canvas!, column, row))
            {
                LeaveSpells();
            }
        }
        else if (items!.IsOpen)
        {
            items.PressClick(canvas!, column, row, clickContext!);
            ItemsAnswered();
        }
        else
        {
            view!.PressClick(canvas!, column, row, clickContext!);
            ViewAnswered();
        }
        return Result;
    }

    /// <summary>Time passes: a message's pause runs out.</summary>
    public CharacterViewResult Advance(double elapsedMilliseconds)
    {
        if (canvas is null || exit || ItemUseRequest is not null)
        {
            return CharacterViewResult.Continue;
        }
        if (useMessage!.IsWaiting)
        {
            useMessage.Advance(canvas, elapsedMilliseconds);
            if (!useMessage.IsWaiting)
            {
                ContinueItems();
            }
        }
        else if (items!.IsOpen)
        {
            items.Advance(canvas, elapsedMilliseconds);
            ItemsAnswered();
        }
        else if (view!.IsOpen)
        {
            view.Advance(canvas, elapsedMilliseconds);
            ViewAnswered();
        }
        return Result;
    }

    /// <summary>
    /// The host finished (or abandoned) the requested use: the item menu is shown again with the list refreshed, as when UseItem leaves
    /// done False (viewchar.pas:525-526), after <paramref name="status"/> when there is one.
    /// </summary>
    public void CompleteItemUse(string? status = null)
    {
        ItemUseRequest = null;
        Status = status ?? string.Empty;
        if (canvas is null)
        {
            return;
        }
        if (Status.Length > 0)
        {
            useMessage!.TextDelay = TextDelay;
            PartyRosterPanel.PrintBottomLine(canvas, useMessage, Status);
            if (useMessage.IsWaiting)
            {
                return;
            }
        }
        ContinueItems();
    }

    private bool TakesInput => canvas is not null && !exit && ItemUseRequest is null && !useMessage!.IsWaiting;

    private void ContinueItems()
    {
        items!.Continue(canvas!);
        ItemsAnswered();
    }

    private void ItemsAnswered()
    {
        switch (items!.Request)
        {
            case ItemsRequest.Redraw:
                ContinueItems();
                break;
            case ItemsRequest.Use when ItemUseRequest is null:
                ItemUseRequest = Character.Inventory[items.UseItem];
                // The host prints "<name> uses an item" in the message window (charhlp.pas:PrintCreatureMessage).
                CanvasText.ClearRect(canvas!, 1, 17, 38, 22);
                CanvasText.ClearRect(canvas!, 0, 24, 39, 24);
                break;
            case ItemsRequest.Closed when itemMenuOnly:
                // UseItemMenu returns to its caller on Exit or when no items are left (viewchar.pas:478).
                exit = true;
                break;
            case ItemsRequest.Closed:
                view!.Continue(canvas!);
                ViewAnswered();
                break;
        }
    }

    private void ViewAnswered()
    {
        switch (view!.Request)
        {
            case CharacterViewRequest.Redraw:
                view.Continue(canvas!);
                ViewAnswered();
                break;
            case CharacterViewRequest.Items:
                items!.Open(canvas!);
                ItemsAnswered();
                break;
            case CharacterViewRequest.Spells:
                if (!OpenSpells())
                {
                    view.Continue(canvas!);
                    ViewAnswered();
                }
                break;
            case CharacterViewRequest.Closed:
                exit = true;
                break;
        }
    }

    // viewchar.pas:SpellMenu(0, 0, ...) through magic.pas:GenerateSpellList (lines 717-786): the castable memorized spells by level, each
    // level under its heading, a repeated spell once with its count. An empty list shows nothing and the sheet stays.
    private bool OpenSpells()
    {
        var rows = new SpellMenuListBuilder().Build(Character, SpellMenuMode.Memorized, inCombat: inCombat).Rows ?? [];
        if (rows.Count == 0)
        {
            return false;
        }
        spells!.Open(
            canvas!,
            Character.Identity.Name,
            Characters.CreatureNameColor.For(Character, IsEnemy),
            "Spells in Memory",
            rows.Select(SpellMenuMembers.From).Select(member => new VerticalMenuRow(member.Text, member.IsLabel)).ToArray());
        Layer = CharacterViewLayer.Spells;
        spellsShown = true;
        return true;
    }

    private void LeaveSpells()
    {
        spellsShown = false;
        view!.Continue(canvas!);
        ViewAnswered();
    }

    private bool IsEnemy => inCombat && Character.Runtime.Hostile == 1;

    private bool DetectMagic => party.Members.Any(member => member.HasEffect(KnownEffectIds.DetectMagic));

    private IReadOnlyList<IPartyMember> PartyViews =>
        party.Members.Select(member => (IPartyMember)new PartyMemberView(member)).ToArray();

    private int CurrentIndex => party.Members.ToList().IndexOf(Character);

    private bool CanTrade =>
        !inCombat && (Character.Identity.Npc < 0x80 || !Character.InPlay || Character.Status == CreatureStatus.Animated);

    private IReadOnlyList<CoinType> HeldCoins =>
        Enum.GetValues<CoinType>().Where(type => (byte)type != 0 && Character.Money[type] > 0).ToArray();

    /// <summary>What the sheet's bottom line offers (viewchar.pas:ViewCharMenu), for the shared menu.</summary>
    // DECIDED (user, 2026-12-24): Heal (Lay on Hands) as DKK; the CoK source's CanHeal and CanCure are stubs (viewchar.pas:1155-1191).
    public ViewCharacterOffer SheetOffer => new(
        HasItems: Character.Inventory.Count > 0,
        HasSpells: Character.Spells.Memorized.Any(slot => slot is not null),
        HasMoney: HeldCoins.Count > 0,
        MayTrade: CanTrade,
        InVault: false,
        CanHeal: PaladinCharacterService.CanHeal(Character, inCombat),
        CanCure: PaladinCharacterService.CanCure(Character, inCombat));

    private CharacterSheetView BuildSheet()
    {
        try
        {
            return sheetBuilder.Build(Character, baseItems, DetectMagic);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or OverflowException)
        {
            Status = $"Character stats are partial: {exception.Message}";
            return sheetBuilder.Build(Character);
        }
    }

    /// <summary>
    /// The item as charhlp.pas:PrintItemString prints it without the
    /// Ready column (inventoryView False), as UseItem does on row 22
    /// (viewchar.pas:790): "* " when anyone in the party has Detect
    /// Magic and the item is magical (lines 477-487), then quantity and
    /// name.
    /// </summary>
    public string ItemUseLine(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return ItemText(item, inventoryView: false);
    }

    private string ItemText(Item item, bool inventoryView) =>
        ItemText(
            item,
            inventoryView,
            party.Members.Any(
                member => member.HasEffect(KnownEffectIds.DetectMagic)));

    internal static string ItemText(
        Item item,
        bool inventoryView,
        bool detectMagic)
    {
        if (HasNameComponents(item))
        {
            return inventoryView
                ? " " + ItemDisplayNameService.Format(
                    item,
                    detectMagic,
                    inventoryView: true)
                : ItemDisplayNameService.Format(item, detectMagic);
        }
        var name = StripStoredItemDisplayPrefix(item.Name);
        var label = !inventoryView
            ? string.Empty
            : item.Equipped ? " Yes  " : " No   ";
        if (detectMagic &&
            (item.Plus > 0 ||
             item.SaveBonus > 0 ||
             item.Cursed))
        {
            label += "* ";
        }
        if (item.Quantity > 0 &&
            item.Variant is not ScrollData)
        {
            label += $"{item.Quantity} ";
        }
        return label + name;
    }

    private static string FormatItemName(Item? item)
    {
        if (item is null)
        {
            return "that slot";
        }
        if (HasNameComponents(item))
        {
            return ItemDisplayNameService.Format(item);
        }
        var name = StripStoredItemDisplayPrefix(item.Name);
        return item.Quantity > 0 && item.Variant is not ScrollData
            ? $"{item.Quantity} {name}"
            : name;
    }

    private static bool HasNameComponents(Item item) =>
        item.FirstNameId != 0 ||
        item.SecondNameId != 0 ||
        item.ThirdNameId != 0;

    private sealed class ViewHost(CharacterViewSession owner) : ICharacterViewHost
    {
        private Character Current => owner.Character;

        public IReadOnlyList<IPartyMember> Party => owner.PartyViews;
        public int CurrentIndex => owner.CurrentIndex;
        public InterfaceState Interface => owner.Interface;
        public byte TextDelay => owner.TextDelay;
        public ViewCharacterOffer Offer => owner.SheetOffer;

        public void DrawSheet(IndexedCanvas canvas)
        {
            CanvasText.ClearRect(canvas, 1, 1, 38, 22);
            CanvasText.ClearRect(canvas, 0, 24, 39, 24);
            var contents = CharacterSheetContentsBuilder.Build(Current, owner.BuildSheet(), enemy: owner.IsEnemy);
            owner.sheetPanel!.Draw(canvas, contents, Interface);
            owner.Layer = CharacterViewLayer.Sheet;
        }

        public void DrawMoney(IndexedCanvas canvas) =>
            owner.sheetPanel!.PrintMoney(canvas, CharacterSheetContentsBuilder.Build(Current, owner.BuildSheet()));

        public IReadOnlyList<SheetMoney> Coins =>
            owner.HeldCoins.Select(type => new SheetMoney(type.ToString(), Current.Money[type])).ToArray();

        // money.pas:387-393 DropMoney (viewchar.pas:1057): the coins leave the character and, with a pool to receive them (loot or shop),
        // are added to it.
        public void DropCoins(int coin, ushort amount)
        {
            var type = owner.HeldCoins[coin];
            if (owner.money.Drop(Current, type, amount, Money.Empty, retainInPool: false).Succeeded)
            {
                owner.moneyDropped?.Invoke(type, amount);
            }
        }

        public bool TradeCoins(int coin, int member, ushort amount) =>
            owner.money.Trade(Current, owner.party.Members[member], owner.HeldCoins[coin], amount);

        // DECIDED (user, 2026-12-24, compare/viewchar.md VC-10): the list opens on the last trade target, or on this character when there
        // is none (DKK viewchar.pas:682-690; CoK viewchar.pas:681-690 starts at GDVars.tempCr2).
        public int TradeTarget
        {
            get => Math.Max(owner.party.Members.ToList().IndexOf(owner.lastTradeTarget ?? Current), 0);
            set => owner.lastTradeTarget = owner.party.Members[value];
        }

        public void ShowTarget(IndexedCanvas canvas, int member) => owner.ShowTarget(canvas, member);

        public string CureDisease(int member)
        {
            var target = owner.party.Members[member];
            var cured = PaladinCharacterService.CureDisease(Current, target);
            return cured ? $"{target.Identity.Name} is cured" : $"{target.Identity.Name} is unaffected";
        }

        public string LayOnHands(int member)
        {
            var target = owner.party.Members[member];
            var healed = PaladinCharacterService.LayOnHands(Current, target);
            return healed ? $"{target.Identity.Name} feels better" : $"{target.Identity.Name} is unaffected";
        }
    }

    private void ShowTarget(IndexedCanvas target, int member)
    {
        if (baseItems is not null)
        {
            foreach (var each in party.Members)
            {
                new EquipmentRecalculationService(baseItems).Recalculate(each);
            }
        }
        CanvasText.ClearRect(target, 1, 1, 38, 22);
        panel!.DisplayParty(target, PartyViews, member, InterfaceState.MainMenu, false);
        Layer = CharacterViewLayer.Party;
    }

    private sealed class ItemsHost(CharacterViewSession owner) : IItemsHost
    {
        private Character Current => owner.Character;
        private Item At(int item) => Current.Inventory[item];

        private ItemInventoryService? Inventory =>
            owner.baseItems is { } catalog ? new(new CharacterInventoryCalculator(catalog)) : null;

        public IReadOnlyList<IPartyMember> Party => owner.PartyViews;
        public int CurrentIndex => owner.CurrentIndex;
        public InterfaceState Interface => owner.Interface;
        public byte TextDelay => owner.TextDelay;

        // viewchar.pas:UseItemMenu lines 485-491.
        public ItemsOffer Offer => new(Current.InPlay && !owner.antiMagic && owner.itemUseAllowed, owner.CanTrade);

        public IReadOnlyList<string> Rows
        {
            get
            {
                var detect = owner.DetectMagic;
                return Current.Inventory.Select(item => ItemText(item, inventoryView: true, detect)).ToArray();
            }
        }

        public string Name(int item) => ItemText(At(item), inventoryView: false, owner.DetectMagic).TrimEnd() + " ";
        public IStackableItem Item(int item) => At(item);
        public bool IsReadable(int item) => At(item).Type.Value is 39 or 40;

        // viewchar.pas:UseItemMenu 'U', lines 520-528: a readable scroll, or an item with an effect and no special bit ($80).
        public bool IsUsable(int item) =>
            ScrollCastingRules.IsReadable(At(item)) || At(item).Variant is StandardItemData { Effect: > 0, Special: < 0x80 };

        public void DrawListFrame(IndexedCanvas canvas)
        {
            CanvasText.ClearRect(canvas, 1, 1, 38, 22);
            CanvasText.ClearRect(canvas, 0, 24, 39, 24);
            owner.Layer = CharacterViewLayer.Items;
        }

        public IReadOnlyList<string> Ready(int item) => owner.ToggleReady(At(item));

        public bool Halve(int item)
        {
            var nextId = new ItemId(checked(Current.Inventory.Max(each => each.Id.Value) + 1));
            return Inventory?.TryHalve(Current, At(item), nextId) is not null;
        }

        public void Join(int item) => Inventory?.JoinStacks(Current, At(item));

        public int TradeTarget
        {
            get => Math.Max(owner.party.Members.ToList().IndexOf(owner.lastTradeTarget ?? Current), 0);
            set => owner.lastTradeTarget = owner.party.Members[value];
        }

        public void ShowTarget(IndexedCanvas canvas, int member) => owner.ShowTarget(canvas, member);

        public bool Give(int item, int member) => Inventory?.TryTransfer(Current, owner.party.Members[member], At(item)) == true;

        public void Drop(int item) => Inventory?.TryRemove(Current, At(item));

        // CoK has no vault, so the word is never offered.
        public void Deposit(int item)
        {
        }

        public int SalePrice(int item) => owner.shop!.Appraise(At(item));

        // viewchar.pas:SellItem, lines 847-864.
        public bool Sell(int item)
        {
            var chosen = At(item);
            var price = owner.shop!.Appraise(chosen);
            var result = owner.shop.Sell(Current, chosen);
            return result.Succeeded && result.Amount < price;
        }

        // viewchar.pas:IdentifyItem, lines 881-910: the fee, then the reveal.
        public bool PayIdentify() => owner.shop!.PayIdentification(Current);

        public bool HasHiddenName(int item) => ItemServiceRules.HasHiddenName(At(item).UnidentifiedMask);

        public void Identify(int item) => owner.shop!.Reveal(At(item));

        public void Recalculate()
        {
            if (owner.baseItems is { } catalog)
            {
                new EquipmentRecalculationService(catalog).Recalculate(Current);
            }
        }
    }

    // viewchar.pas:ToggleReadyItem (569-612); the messages to show.
    private IReadOnlyList<string> ToggleReady(Item item)
    {
        if (baseItems is null)
        {
            return ["Ready/unready requires a loaded ITEMS file."];
        }
        try
        {
            // The dice of the handler an item coming off runs (viewchar.pas:598-602).
            Character.EffectDice = random;
            var result = new EquipmentCommand(baseItems).Toggle(Character, item);
            if (!result.Succeeded)
            {
                return
                [
                    result.Failure == EquipmentToggleFailure.Cursed
                        ? ReadyRules.CursedText
                        : ReadyItemRules.Message(
                            result.Failure switch
                            {
                                EquipmentToggleFailure.WrongClass => ReadyRefusal.WrongClass,
                                EquipmentToggleFailure.SlotOccupied => ReadyRefusal.SlotOccupied,
                                EquipmentToggleFailure.HandsFull => ReadyRefusal.HandsFull,
                                EquipmentToggleFailure.WrongMagicalOrder => ReadyRefusal.WrongMagicalOrder,
                                EquipmentToggleFailure.KenderOnly => ReadyRefusal.KenderOnly,
                                _ => ReadyRefusal.ThiefLevelTooLow,
                            },
                            result.Failure == EquipmentToggleFailure.SlotOccupied
                                ? FormatItemName(FindItem(result.OccupyingItem))
                                : string.Empty),
                ];
            }
            // The handler runs inside ToggleItemEffect, before the RecalcStats that ends UseItemMenu (viewchar.pas:565). In a fight the
            // session's effect engine has run it already.
            // PORT DEFECT: the source prints each handler message in the creature message window (effhndlr.pas:775-779, 868, 1008-1010,
            // 1588; charhlp.pas:973-994); the view prints each on the bottom line.
            return (result.EffectRemoval?.Messages ?? []).Select(message => $"{Character.Identity.Name} {message.Text}").ToArray();
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or OverflowException)
        {
            return [$"Could not change readiness: {exception.Message}"];
        }
    }

    private Item? FindItem(ItemId? id) =>
        id is { } itemId ? Character.Inventory.FirstOrDefault(item => item.Id == itemId) : null;

    private static string StripStoredItemDisplayPrefix(string name)
    {
        var text = name.TrimStart();
        if (text.StartsWith(
                "Yes  ",
                StringComparison.OrdinalIgnoreCase))
        {
            text = text[5..].TrimStart();
        }
        else if (text.StartsWith(
                     "No   ",
                     StringComparison.OrdinalIgnoreCase))
        {
            text = text[5..].TrimStart();
        }
        if (text.StartsWith(
                "* ",
                StringComparison.Ordinal))
        {
            text = text[2..].TrimStart();
        }
        var separator = text.IndexOf(' ');
        if (separator > 0 &&
            byte.TryParse(
                text.AsSpan(0, separator),
                out _))
        {
            text = text[(separator + 1)..].TrimStart();
        }
        return text;
    }
}
