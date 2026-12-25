using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Characters;

public sealed class CharacterViewSession
{
    private readonly Party party;
    private readonly BaseItemCatalog? baseItems;
    private readonly ShopSession? shop;
    private readonly Action<CoinType, long>? moneyDropped;
    private readonly CharacterSheetBuilder sheetBuilder = new();
    private readonly PartyMoneyService money = new();
    private Item? selectedItem;
    private CoinType? selectedCoin;
    private Character? selectedTarget;
    private MoneyOperation moneyOperation;
    private ItemOperation itemOperation;
    private ConfirmationOperation confirmationOperation;
    private readonly bool inCombat;
    private Character? lastTradeTarget;
    // Receives a removal whose handler the core could not finish, so the
    // combat host can run its combat part (viewchar.pas:598-602,
    // fxengine.pas:286-287).
    private readonly Action<EffectRemovalResult>? itemEffectRemoved;
    private readonly IRandom? random;
    private readonly bool itemUseAllowed;
    private readonly bool antiMagic;
    private readonly bool itemMenuOnly;
    private LabeledVerticalMenu? spellMenu;
    private HorizontalMenuSession? spellCommands;

    /// <summary>
    /// viewchar.pas:SpellMenu(0, ...) rows 5-22 of the title-inset window
    /// (magic.pas:SpellSelection, MenuVertical 1, 5, 38, 22).
    /// </summary>
    public const int SpellMenuRows = 18;

    public CharacterViewSession(
        Party party,
        Character character,
        BaseItemCatalog? baseItems = null,
        ShopSession? shop = null,
        bool inCombat = false,
        bool itemUseAllowed = false,
        bool itemMenuOnly = false,
        bool antiMagic = false,
        Action<EffectRemovalResult>? itemEffectRemoved = null,
        Action<CoinType, long>? moneyDropped = null,
        IRandom? random = null)
    {
        this.itemEffectRemoved = itemEffectRemoved;
        this.random = random;
        // money.pas:387-393 DropMoney: in the LOOT and SHOP_TEMPLE
        // interface states the dropped coins go into treasureMoney, the
        // pool; elsewhere they are lost. A shop's pool is the default.
        this.moneyDropped = moneyDropped ??
            (shop is not null ? shop.AddDroppedMoney : null);
        this.party = party ??
            throw new ArgumentNullException(nameof(party));
        Character = character ??
            throw new ArgumentNullException(nameof(character));
        if (!party.Members.Contains(character))
        {
            throw new ArgumentException(
                "The character must belong to the party.",
                nameof(character));
        }
        this.baseItems = baseItems;
        // viewchar.pas:ItemMenu, lines 498-501: Sell and Id are offered
        // only in a shop or temple (interface state SHOP_TEMPLE).
        this.shop = shop;
        // viewchar.pas:ViewCharMenu line 357 and UseItemMenu line 491:
        // Trade is not offered while the interface is IN_COMBAT.
        this.inCombat = inCombat;
        // viewchar.pas:UseItemMenu lines 485-489: Use needs an interface
        // of CAMPING, OVERLAND or VIEW_3D, or IN_COMBAT with the round's
        // itemUseAllowed set; the host decides that.
        this.itemUseAllowed = itemUseAllowed;
        // viewchar.pas:UseItemMenu line 485: Use is also withheld while
        // zone 0's ANTI_MAGIC word ($4BE5) is nonzero.
        this.antiMagic = antiMagic;
        RefreshSheet();
        // combat.pas:257-262: the combat Use command runs UseItemMenu by
        // itself; leaving it returns to the caller, not to a sheet.
        this.itemMenuOnly = itemMenuOnly;
        if (itemMenuOnly)
        {
            if (character.Inventory.Count == 0)
            {
                throw new ArgumentException(
                    "The item menu needs at least one item.",
                    nameof(character));
            }
            Mode = CharacterViewMode.Items;
        }
    }

    public Character Character { get; }
    public CharacterViewMode Mode { get; private set; } =
        CharacterViewMode.Sheet;
    public int Selection { get; private set; }
    public int ItemActionSelection { get; private set; }
    public int MoneyActionSelection { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public string TextInput { get; private set; } = string.Empty;
    public CharacterSheetView Sheet { get; private set; } = null!;
    public bool ExitRequested { get; private set; }
    public bool AcceptsTextInput =>
        Mode == CharacterViewMode.MoneyAmount;
    public Item? SelectedItem => selectedItem;

    /// <summary>
    /// The readied, usable item the player chose Use for
    /// (viewchar.pas:520-528). The host screen runs
    /// viewchar.pas:UseItem for it, then calls
    /// <see cref="CompleteItemUse"/>.
    /// </summary>
    public Item? ItemUseRequest { get; private set; }
    public CoinType? SelectedCoin => selectedCoin;
    public Character? SelectedTarget => selectedTarget;
    public Character? CurrentMoneyTarget =>
        Mode == CharacterViewMode.MoneyTarget &&
        PartyMoneyTargets.Count > Selection
            ? PartyMoneyTargets[Selection]
            : selectedTarget;
    public Character? CurrentItemTarget =>
        Mode == CharacterViewMode.ItemTarget &&
        party.Members.Count > Selection
            ? party.Members[Selection]
            : selectedTarget;
    public Character? CurrentHealTarget =>
        Mode == CharacterViewMode.HealTarget && party.Members.Count > Selection
            ? party.Members[Selection]
            : null;
    public IReadOnlyList<string> ItemRows =>
        Character.Inventory
            .Select(ItemLabel)
            .ToArray();
    public IReadOnlyList<string> MoneyRows => MoneyTypes();
    public int ItemSelection =>
        Mode == CharacterViewMode.Items
            ? Selection
            : SelectedItemIndex();
    public string ConfirmationPrompt =>
        confirmationOperation switch
        {
            ConfirmationOperation.LosePendingScribing =>
                "is it Okay to lose it? ",
            ConfirmationOperation.DropItem => "Drop It? ",
            ConfirmationOperation.SellItem or
                ConfirmationOperation.IdentifyItem => "Is It a Deal? ",
            _ => string.Empty,
        };
    /// <summary>
    /// True while CheckItemAvail asks whether pending scribing may be lost
    /// (viewchar.pas:400-405): the message is the character's name, then
    /// <see cref="PendingScribeWarning"/> flowed after it.
    /// </summary>
    public bool ConfirmsLostScribing =>
        Mode == CharacterViewMode.Confirmation &&
        confirmationOperation == ConfirmationOperation.LosePendingScribing;

    /// <summary>
    /// The colour of the character's name (viewchar.pas:401); see
    /// <see cref="Characters.CreatureNameColor"/>.
    /// </summary>
    public byte CreatureNameColor =>
        Characters.CreatureNameColor.For(
            Character,
            inCombat && Character.Runtime.Hostile == 1);

    /// <summary>viewchar.pas:404: the text printed after the name.</summary>
    public const string PendingScribeWarning =
        " was going to scribe from that scroll";

    public string ConfirmationMessage =>
        confirmationOperation switch
        {
            ConfirmationOperation.LosePendingScribing =>
                Character.Identity.Name + PendingScribeWarning,
            ConfirmationOperation.DropItem when selectedItem is not null =>
                $"Your {FormatItemName(selectedItem)} " +
                "will be gone forever",
            // viewchar.pas:SellItem, lines 845-846.
            ConfirmationOperation.SellItem when
                selectedItem is not null && shop is not null =>
                $"I'll give you {shop.Appraise(selectedItem)} steel " +
                $"pieces for your {FormatItemName(selectedItem)}",
            // viewchar.pas:IdentifyItem, lines 879-880.
            ConfirmationOperation.IdentifyItem when
                selectedItem is not null =>
                "For 100 steel pieces I'll identify your " +
                FormatItemName(selectedItem),
            _ => string.Empty,
        };
    public string MoneyAmountPrompt =>
        selectedCoin is { } type
            // viewchar.pas:981, 1055: 'How much ' + typeName + 'will you ...'; ParseMoneyType's typeName already ends in a space
            // (money.pas:418-), which MoneyTypeName adds, so no second space goes before "will".
            ? $"How much {MoneyTypeName(type)}will you " +
              (moneyOperation == MoneyOperation.Trade
                  ? "trade? "
                  : "drop? ")
            : string.Empty;

    public IReadOnlyList<string> Options => Mode switch
    {
        CharacterViewMode.Sheet => SheetOptions(),
        CharacterViewMode.Items => ItemRows,
        CharacterViewMode.Spells =>
            spellCommands?.Options.Select(option => option.Text).ToArray() ??
            [],
        CharacterViewMode.ItemTarget or CharacterViewMode.HealTarget =>
            party.Members
                .Select(member => member.Identity.Name)
                .ToArray(),
        CharacterViewMode.MoneyTarget => PartyMoneyTargets
            .Select(member => member.Identity.Name)
            .ToArray(),
        CharacterViewMode.MoneyTypes => MoneyTypes(),
        CharacterViewMode.MoneyAmount => [],
        CharacterViewMode.Confirmation => ["Yes", "No"],
        _ => throw new InvalidOperationException(
            $"Unknown view mode {Mode}."),
    };

    public string Title => Mode switch
    {
        CharacterViewMode.Sheet => "VIEW CHARACTER",
        CharacterViewMode.Items => "ITEMS",
        // viewchar.pas:SpellMenu, lines 1127 and 1146: drawn after the
        // character's possessive name.
        CharacterViewMode.Spells => "Spells in Memory",
        CharacterViewMode.ItemTarget => "TRADE WITH WHOM?",
        CharacterViewMode.HealTarget => "HEAL WHOM?",
        CharacterViewMode.MoneyTarget => "TRADE TO?",
        CharacterViewMode.MoneyTypes => "SELECT TYPE OF COIN",
        CharacterViewMode.MoneyAmount => moneyOperation switch
        {
            MoneyOperation.Trade => $"HOW MUCH WILL YOU TRADE?",
            MoneyOperation.Drop => $"HOW MUCH WILL YOU DROP?",
            _ => "ENTER AMOUNT",
        },
        CharacterViewMode.Confirmation => confirmationOperation switch
        {
            ConfirmationOperation.LosePendingScribing =>
                "LOSE PENDING SCRIBE?",
            ConfirmationOperation.DropItem => "DROP ITEM FOREVER?",
            ConfirmationOperation.SellItem => "SELL ITEM?",
            ConfirmationOperation.IdentifyItem => "IDENTIFY ITEM?",
            _ => "CONFIRM?",
        },
        _ => "VIEW CHARACTER",
    };

    /// <summary>The Spells in Memory list (null outside Spells).</summary>
    public LabeledVerticalMenu? SpellMenu =>
        Mode == CharacterViewMode.Spells ? spellMenu : null;

    /// <summary>The Spells list's bottom-row command menu.</summary>
    public HorizontalMenuSession? SpellCommands =>
        Mode == CharacterViewMode.Spells ? spellCommands : null;

    /// <summary>
    /// Left and Right: the bottom-row menu of the current mode (the sheet's
    /// options, the item or money actions, or the spell list's commands).
    /// </summary>
    public void MoveHorizontal(int amount)
    {
        switch (Mode)
        {
            case CharacterViewMode.Items:
                MoveItemActionSelection(amount);
                return;
            case CharacterViewMode.ItemTarget or
                CharacterViewMode.HealTarget or
                CharacterViewMode.MoneyTarget or
                CharacterViewMode.MoneyTypes:
                MoveMoneyActionSelection(amount);
                return;
            case CharacterViewMode.Spells:
                spellCommands?.Move(amount);
                return;
            default:
                MoveSelection(amount);
                return;
        }
    }

    public void MoveSelection(int amount)
    {
        if (Mode == CharacterViewMode.Spells)
        {
            // MenuVertical: Up and Down move one line at a time.
            for (var step = 0; step < Math.Abs(amount); step++)
            {
                spellMenu?.MoveLine(down: amount > 0);
            }
            return;
        }
        var count = Options.Count;
        if (count == 0)
        {
            return;
        }
        Selection = SelectionCursor.Move(
            Selection,
            amount,
            count);
        Status = string.Empty;
    }

    public void MoveItemActionSelection(int amount)
    {
        if (Mode != CharacterViewMode.Items)
        {
            return;
        }
        var count = ItemActionOptions.Count;
        if (count == 0)
        {
            return;
        }
        ItemActionSelection = SelectionCursor.Move(
            ItemActionSelection,
            amount,
            count);
        Status = string.Empty;
    }

    public void MoveMoneyActionSelection(int amount)
    {
        if (Mode is not CharacterViewMode.MoneyTarget and not
                CharacterViewMode.MoneyTypes and not
                CharacterViewMode.ItemTarget and not
                CharacterViewMode.HealTarget)
        {
            return;
        }
        MoneyActionSelection = SelectionCursor.Move(
            MoneyActionSelection,
            amount,
            2);
    }

    /// <summary>Enter: runs the highlighted choice.</summary>
    public CharacterViewResult Activate()
    {
        ActivateSelection();
        return Result;
    }

    /// <summary>A typed key: a hotkey runs its choice at once.</summary>
    public CharacterViewResult Type(char value)
    {
        TypeCharacter(value);
        return Result;
    }

    /// <summary>
    /// What the host must do after an input. A pending item Use comes
    /// first; it holds until <see cref="CompleteItemUse"/>.
    /// </summary>
    private CharacterViewResult Result =>
        ItemUseRequest is { } item
            ? CharacterViewResult.UseItem(item)
            : ExitRequested
                ? CharacterViewResult.Exit
                : CharacterViewResult.Continue;

    private void ActivateSelection()
    {
        switch (Mode)
        {
            case CharacterViewMode.Sheet:
                ActivateSheet();
                return;
            case CharacterViewMode.Items:
                if (Character.Inventory.Count > 0)
                {
                    selectedItem = Character.Inventory[Selection];
                    ActivateItemAction();
                }
                return;
            case CharacterViewMode.Spells:
                // MenuHorizontal returns the highlighted option's hotkey.
                if (spellCommands is { } commands)
                {
                    RunSpellCommand(commands.SelectedHotkey);
                }
                return;
            case CharacterViewMode.ItemTarget:
                if (MoneyActionSelection == 0)
                {
                    SelectItemTarget();
                }
                else
                {
                    Mode = CharacterViewMode.Items;
                    Selection = SelectedItemIndex();
                    MoneyActionSelection = 0;
                }
                return;
            case CharacterViewMode.HealTarget:
                if (MoneyActionSelection == 0)
                {
                    SelectHealTarget();
                }
                else
                {
                    ReturnToSheet();
                }
                return;
            case CharacterViewMode.MoneyTarget:
                if (MoneyActionSelection == 0)
                {
                    SelectMoneyTarget();
                }
                else
                {
                    ReturnToSheet();
                }
                return;
            case CharacterViewMode.MoneyTypes:
                if (MoneyActionSelection == 0)
                {
                    selectedCoin = AvailableMoneyTypes()[Selection];
                    BeginMoneyAmount();
                }
                else
                {
                    Cancel();
                }
                return;
            case CharacterViewMode.MoneyAmount:
                CompleteMoney();
                return;
            case CharacterViewMode.Confirmation:
                Confirm(Selection == 0);
                return;
            default:
                throw new InvalidOperationException(
                    $"Cannot activate {Mode}.");
        }
    }

    public bool Cancel()
    {
        if (Mode == CharacterViewMode.Sheet ||
            (itemMenuOnly && Mode == CharacterViewMode.Items))
        {
            ExitRequested = true;
            return true;
        }

        var nextMode = Mode switch
        {
            CharacterViewMode.Items or
                CharacterViewMode.Spells =>
                CharacterViewMode.Sheet,
            CharacterViewMode.Confirmation =>
                CharacterViewMode.Items,
            CharacterViewMode.ItemTarget =>
                CharacterViewMode.Items,
            CharacterViewMode.MoneyTarget or CharacterViewMode.HealTarget =>
                CharacterViewMode.Sheet,
            CharacterViewMode.MoneyTypes =>
                moneyOperation == MoneyOperation.Trade
                    ? CharacterViewMode.MoneyTarget
                    : CharacterViewMode.Sheet,
            CharacterViewMode.MoneyAmount =>
                CharacterViewMode.MoneyTypes,
            _ => CharacterViewMode.Sheet,
        };
        Mode = nextMode;
        Selection = nextMode == CharacterViewMode.Items
            ? SelectedItemIndex()
            : 0;
        Status = string.Empty;
        TextInput = string.Empty;
        return false;
    }

    private void TypeCharacter(char value)
    {
        if (Mode == CharacterViewMode.Sheet)
        {
            var options = SheetOptions();
            var index = options
                .ToList()
                .FindIndex(option =>
                    char.ToUpperInvariant(option[0]) ==
                    char.ToUpperInvariant(value));
            if (index >= 0)
            {
                Selection = index;
                ActivateSheet();
            }
            return;
        }
        if (Mode == CharacterViewMode.Confirmation)
        {
            var normalized = char.ToUpperInvariant(value);
            if (normalized is 'Y' or 'N')
            {
                Selection = normalized == 'Y' ? 0 : 1;
                Confirm(Selection == 0);
            }
            return;
        }
        if (Mode == CharacterViewMode.Spells)
        {
            // MenuHorizontal returns only a hotkey on the menu (lines
            // 395-410), so N and P work only while Next and Prev show.
            if (spellCommands is { } commands &&
                commands.TrySelect(value))
            {
                RunSpellCommand(commands.SelectedHotkey);
            }
            return;
        }
        if (Mode == CharacterViewMode.MoneyTarget)
        {
            var normalized = char.ToUpperInvariant(value);
            if (normalized == 'S')
            {
                MoneyActionSelection = 0;
                SelectMoneyTarget();
            }
            else if (normalized == 'E')
            {
                ReturnToSheet();
            }
            return;
        }
        if (Mode == CharacterViewMode.HealTarget)
        {
            var normalized = char.ToUpperInvariant(value);
            if (normalized == 'S')
            {
                MoneyActionSelection = 0;
                SelectHealTarget();
            }
            else if (normalized == 'E')
            {
                ReturnToSheet();
            }
            return;
        }
        if (Mode == CharacterViewMode.ItemTarget)
        {
            var normalized = char.ToUpperInvariant(value);
            if (normalized == 'S')
            {
                MoneyActionSelection = 0;
                SelectItemTarget();
            }
            else if (normalized == 'E')
            {
                Mode = CharacterViewMode.Items;
                Selection = SelectedItemIndex();
                MoneyActionSelection = 0;
            }
            return;
        }
        if (Mode == CharacterViewMode.MoneyTypes)
        {
            var normalized = char.ToUpperInvariant(value);
            if (normalized == 'S' &&
                AvailableMoneyTypes().Count > 0)
            {
                MoneyActionSelection = 0;
                selectedCoin = AvailableMoneyTypes()[Selection];
                BeginMoneyAmount();
            }
            else if (normalized == 'E')
            {
                Cancel();
            }
            return;
        }
        if (Mode == CharacterViewMode.Items &&
            Character.Inventory.Count > 0)
        {
            var index = ItemActionOptions
                .ToList()
                .FindIndex(option =>
                    char.ToUpperInvariant(option[0]) ==
                    char.ToUpperInvariant(value));
            if (index >= 0)
            {
                ItemActionSelection = index;
                selectedItem = Character.Inventory[Selection];
                ActivateItemAction();
            }
            return;
        }
        if (!AcceptsTextInput ||
            !char.IsAsciiDigit(value) ||
            TextInput.Length >= 5)
        {
            return;
        }
        var candidate = TextInput + value;
        var maximum = selectedCoin is { } type
            ? Math.Min(Character.Money[type], ushort.MaxValue)
            : ushort.MaxValue;
        TextInput = long.TryParse(candidate, out var amount) &&
                    amount > maximum
            ? maximum.ToString()
            : candidate;
        Status = string.Empty;
    }

    public void Backspace()
    {
        if (!AcceptsTextInput ||
            TextInput.Length == 0)
        {
            return;
        }
        TextInput = TextInput[..^1];
    }

    private void ActivateSheet()
    {
        var option = Options[Selection];
        switch (option)
        {
            case "Items":
                if (Character.Inventory.Count > 0)
                {
                    Mode = CharacterViewMode.Items;
                }
                break;
            case "Spells":
                // viewchar.pas:SpellMenu: an empty list shows nothing and the
                // sheet stays.
                if (!BeginSpellMenu())
                {
                    return;
                }
                Status = string.Empty;
                return;
            case "Trade":
                BeginMoneyTrade();
                return;
            case "Drop":
                moneyOperation = MoneyOperation.Drop;
                Mode = CharacterViewMode.MoneyTypes;
                MoneyActionSelection = 0;
                break;
            case "Heal":
                BeginHeal();
                return;
            case "Exit":
                ExitRequested = true;
                return;
            default:
                throw new InvalidOperationException(
                    $"Unknown sheet option {option}.");
        }
        Selection = 0;
        Status = string.Empty;
    }

    /// <summary>What the sheet's bottom line offers (viewchar.pas:ViewCharMenu), for the shared menu.</summary>
    // DECIDED (user, 2026-12-24): Heal (Lay on Hands) as DKK; the CoK source's CanHeal and CanCure are stubs (viewchar.pas:1155-1191).
    // Unimplemented: Cure; CoK's character record has no cure ability (see PaladinCharacterService.CanCure).
    public ViewCharacterOffer SheetOffer => new(
        HasItems: Character.Inventory.Count > 0,
        HasSpells: Character.Spells.Memorized.Any(slot => slot is not null),
        HasMoney: AvailableMoneyTypes().Count > 0,
        MayTrade: CanTrade,
        InVault: false,
        CanHeal: PaladinCharacterService.CanHeal(Character, inCombat),
        CanCure: PaladinCharacterService.CanCure(Character));

    /// <summary>The Heal word of the sheet's menu: DKK viewchar.pas:PaladinLayOnHands asks "Heal whom?" over the party.</summary>
    public void BeginHeal()
    {
        if (!PaladinCharacterService.CanHeal(Character, inCombat))
        {
            return;
        }
        Mode = CharacterViewMode.HealTarget;
        Selection = 0;
        MoneyActionSelection = 0;
        Status = string.Empty;
    }

    private void SelectHealTarget()
    {
        var target = party.Members[Selection];
        var healed = PaladinCharacterService.LayOnHands(Character, target);
        Mode = CharacterViewMode.Sheet;
        Selection = 0;
        MoneyActionSelection = 0;
        Status = healed ? $"{target.Identity.Name} feels better" : $"{target.Identity.Name} is unaffected";
    }

    private IReadOnlyList<string> SheetOptions()
    {
        var options = new List<string>();
        if (Character.Inventory.Count > 0)
        {
            options.Add("Items");
        }
        if (Character.Spells.Memorized.Any(slot => slot is not null))
        {
            options.Add("Spells");
        }
        if (CanTrade && AvailableMoneyTypes().Count > 0)
        {
            options.Add("Trade");
        }
        if (AvailableMoneyTypes().Count > 0)
        {
            options.Add("Drop");
        }
        if (PaladinCharacterService.CanHeal(Character, inCombat))
        {
            options.Add("Heal");
        }
        options.Add("Exit");
        return options;
    }

    private bool CanTrade =>
        !inCombat &&
        (Character.Identity.Npc < 0x80 ||
         !Character.InPlay ||
         Character.Status == CreatureStatus.Animated);

    public IReadOnlyList<string> ItemActionOptions
    {
        get
        {
            var options = new List<string> { "Ready" };
            // viewchar.pas:UseItemMenu lines 485-489.
            if (Character.InPlay && !antiMagic && itemUseAllowed)
            {
                options.Add("Use");
            }
            if (CanTrade)
            {
                options.Add("Trade");
            }
            options.Add("Drop");
            if (Character.Inventory.Count < 16)
            {
                options.Add("Halve");
            }
            options.Add("Join");
            if (shop is not null)
            {
                // viewchar.pas:ItemMenu, lines 498-501.
                if (CanTrade)
                {
                    options.Add("Sell");
                }
                options.Add("Id");
            }
            options.Add("Exit");
            return options;
        }
    }

    /// <summary>
    /// The host finished (or abandoned) the requested use: the item menu
    /// is shown again with the list refreshed, as when UseItem leaves
    /// done False (viewchar.pas:525-526).
    /// </summary>
    public void CompleteItemUse(string? status = null)
    {
        ItemUseRequest = null;
        Status = status ?? string.Empty;
        selectedItem = null;
        Mode = CharacterViewMode.Items;
        Selection = Character.Inventory.Count == 0
            ? 0
            : Math.Min(Selection, Character.Inventory.Count - 1);
        RefreshSheet();
    }

    /// <summary>
    /// viewchar.pas:UseItemMenu 'U', lines 520-528: an unreadied item
    /// prints "Must be Readied"; a readable scroll or an item with an
    /// effect and no special bit ($80) is used; anything else is ignored.
    /// </summary>
    private void RequestItemUse(Item item)
    {
        if (!item.Equipped)
        {
            Status = "Must be Readied";
            return;
        }
        if (ScrollCastingRules.IsReadable(item) ||
            item.Variant is StandardItemData
            {
                Effect: > 0,
                Special: < 0x80,
            })
        {
            ItemUseRequest = item;
        }
    }

    private void ActivateItemAction()
    {
        var item = selectedItem ??
            throw new InvalidOperationException(
                "No item is selected.");
        var action = ItemActionOptions[ItemActionSelection];
        ItemActionSelection = 0;
        switch (action)
        {
            case "Ready":
                ToggleReady(item);
                return;
            case "Use":
                RequestItemUse(item);
                return;
            case "Trade":
                BeginItemTrade(item);
                return;
            case "Drop":
                BeginItemDrop(item);
                return;
            case "Halve":
                Halve(item);
                return;
            case "Join":
                Join(item);
                return;
            case "Sell":
                BeginItemSale(item);
                return;
            case "Id":
                BeginConfirmation(ConfirmationOperation.IdentifyItem);
                return;
            case "Exit":
                ReturnToSheet();
                return;
            default:
                throw new InvalidOperationException(
                    "Unknown item action.");
        }
    }

    private void ToggleReady(Item item)
    {
        if (baseItems is null)
        {
            Status =
                "Ready/unready requires a loaded ITEMS file.";
            return;
        }
        try
        {
            var result = new EquipmentCommand(baseItems)
                .Toggle(Character, item);
            if (!result.Succeeded)
            {
                Status = result.Failure switch
                {
                    EquipmentToggleFailure.Cursed =>
                        "It's Cursed",
                    EquipmentToggleFailure.WrongClass =>
                        "Wrong Class",
                    EquipmentToggleFailure.SlotOccupied =>
                        $"Already using {FormatItemName(FindItem(result.OccupyingItem))}",
                    EquipmentToggleFailure.HandsFull =>
                        "Your hands are full!",
                    EquipmentToggleFailure.WrongMagicalOrder =>
                        "Wrong Magical Order",
                    EquipmentToggleFailure.KenderOnly =>
                        "Usable Only By Kender",
                    _ => "The item could not be readied.",
                };
                return;
            }
            // The handler runs inside ToggleItemEffect, before the
            // RecalcStats that ends UseItemMenu (viewchar.pas:565). Outside
            // combat the combat-only layers have nothing to act on, so the
            // noncombat test decides (EffectRemovalResult
            // .NoncombatHandlerIncomplete).
            if (result.EffectRemoval is { } removal &&
                (inCombat
                    ? removal.HandlerIncomplete
                    : removal.NoncombatHandlerIncomplete))
            {
                itemEffectRemoved?.Invoke(removal);
            }
            var removalMessages = !inCombat &&
                result.EffectRemoval is { } removed &&
                removed.NoncombatHandlerIncomplete &&
                NoncombatItemRemoval.Handles(removed.Effect!.Id)
                ? NoncombatItemRemoval.Apply(Character, removed, random)
                : [];
            new EquipmentRecalculationService(baseItems)
                .Recalculate(Character);
            RefreshSheet();
            // PORT DEFECT: the source prints each handler message in the
            // creature message window with a pause (effhndlr.pas:775-779,
            // 868, 1008-1010, 1588; charhlp.pas:973-994); the view shows
            // them as one status line.
            Status = string.Join(
                " ",
                removalMessages.Select(message =>
                    $"{Character.Identity.Name} {message.Text}"));
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or
                ArgumentException or OverflowException)
        {
            Status = $"Could not change readiness: {exception.Message}";
        }
    }

    private void BeginItemTrade(Item item)
    {
        if (baseItems is null)
        {
            Status = "Trading requires a loaded ITEMS file.";
            return;
        }
        var availability = CheckRemoval(item);
        if (availability != ItemRemovalAvailability.Available)
        {
            if (availability == ItemRemovalAvailability.MustUnready)
            {
                Status = "Must be unreadied";
            }
            else
            {
                itemOperation = ItemOperation.Trade;
                confirmationOperation =
                    ConfirmationOperation.LosePendingScribing;
                Mode = CharacterViewMode.Confirmation;
                Selection = 1;
            }
            return;
        }
        BeginItemTargetSelection();
    }

    private void BeginItemTargetSelection()
    {
        if (party.Members.All(
                member => ReferenceEquals(member, Character)))
        {
            Status = "There is no other party member.";
            return;
        }
        Mode = CharacterViewMode.ItemTarget;
        // DECIDED (user, 2026-12-24, compare/viewchar.md VC-10): the list opens on the last trade target, or on this character when
        // there is none (DKK viewchar.pas:682-690; CoK viewchar.pas:681-690 starts at GDVars.tempCr2, which ViewCharMenu sets to the
        // current character, and nil from another entry). The port started on the first member.
        var start = party.Members.ToList().IndexOf(lastTradeTarget ?? Character);
        Selection = Math.Max(0, start);
        MoneyActionSelection = 0;
        Status = string.Empty;
    }

    private void SelectItemTarget()
    {
        var targets = party.Members;
        if (targets.Count == 0 || selectedItem is null || baseItems is null)
        {
            Status = baseItems is null
                ? "Trading requires a loaded ITEMS file."
                : "Trade canceled.";
            Mode = CharacterViewMode.Items;
            Selection = SelectedItemIndex();
            ItemActionSelection = 0;
            return;
        }
        var target = targets[Selection];
        lastTradeTarget = target;
        var inventory = CreateInventoryService();
        var transferredIndex = SelectedItemIndex();
        if (!inventory.TryTransfer(Character, target, selectedItem))
        {
            Status = "Overloaded";
            Mode = CharacterViewMode.Items;
            Selection = SelectedItemIndex();
            ItemActionSelection = 0;
            return;
        }
        Status = string.Empty;
        selectedItem = null;
        if (Character.Inventory.Count == 0)
        {
            ReturnToSheet();
        }
        else
        {
            Mode = CharacterViewMode.Items;
            Selection = Math.Min(
                transferredIndex,
                Character.Inventory.Count - 1);
            RefreshSheet();
        }
    }

    private void BeginItemDrop(Item item)
    {
        var availability = CheckRemoval(item);
        if (availability == ItemRemovalAvailability.MustUnready)
        {
            Status = "Must be unreadied";
            return;
        }
        itemOperation = ItemOperation.Drop;
        confirmationOperation =
            availability == ItemRemovalAvailability.PendingScribing
                ? ConfirmationOperation.LosePendingScribing
                : ConfirmationOperation.DropItem;
        Mode = CharacterViewMode.Confirmation;
        Selection = 1;
        Status = string.Empty;
    }

    /// <summary>
    /// viewchar.pas:ItemMenu, line 561: Sell first checks the item can be
    /// given up (CheckItemAvail, lines 392-410).
    /// </summary>
    private void BeginItemSale(Item item)
    {
        var availability = CheckRemoval(item);
        if (availability == ItemRemovalAvailability.MustUnready)
        {
            Status = "Must be unreadied";
            return;
        }
        itemOperation = ItemOperation.Sell;
        BeginConfirmation(
            availability == ItemRemovalAvailability.PendingScribing
                ? ConfirmationOperation.LosePendingScribing
                : ConfirmationOperation.SellItem);
    }

    private void BeginConfirmation(ConfirmationOperation operation)
    {
        confirmationOperation = operation;
        Mode = CharacterViewMode.Confirmation;
        Selection = 1;
        Status = string.Empty;
    }

    /// <summary>viewchar.pas:SellItem, lines 847-864.</summary>
    private void CompleteSale()
    {
        if (selectedItem is not { } item || shop is null)
        {
            ReturnToItems();
            return;
        }
        var price = shop.Appraise(item);
        var soldIndex = SelectedItemIndex();
        var result = shop.Sell(Character, item);
        if (!result.Succeeded)
        {
            Status = "No item is selected.";
            ReturnToItems();
            return;
        }
        Status = result.Amount < price
            ? "Overloaded.  Money will be put in pool."
            : "Sold!";
        if (baseItems is not null)
        {
            new EquipmentRecalculationService(baseItems)
                .Recalculate(Character);
        }
        selectedItem = null;
        if (Character.Inventory.Count == 0)
        {
            ReturnToSheet();
            return;
        }
        Mode = CharacterViewMode.Items;
        Selection = Math.Min(soldIndex, Character.Inventory.Count - 1);
        ItemActionSelection = 0;
        RefreshSheet();
    }

    /// <summary>viewchar.pas:IdentifyItem, lines 881-910.</summary>
    private void CompleteIdentification()
    {
        if (selectedItem is not { } item || shop is null)
        {
            ReturnToItems();
            return;
        }
        var result = shop.Identify(Character, item);
        Status = !result.Paid
            ? "Not Enough Money"
            : result.Revealed
                ? $"It looks like some sort of {FormatItemName(item)}"
                : $"I can't tell anything new about your {FormatItemName(item)}";
        RefreshSheet();
        ReturnToItems();
    }

    private void ReturnToItems()
    {
        Mode = CharacterViewMode.Items;
        Selection = SelectedItemIndex();
        ItemActionSelection = 0;
    }

    private void Confirm(bool yes)
    {
        if (!yes)
        {
            Mode = CharacterViewMode.Items;
            Selection = SelectedItemIndex();
            ItemActionSelection = 0;
            return;
        }
        if (confirmationOperation ==
            ConfirmationOperation.LosePendingScribing)
        {
            if (selectedItem is null)
            {
                ReturnToSheet();
                return;
            }
            if (itemOperation == ItemOperation.Trade)
            {
                BeginItemTargetSelection();
                return;
            }
            if (itemOperation == ItemOperation.Sell)
            {
                BeginConfirmation(ConfirmationOperation.SellItem);
                return;
            }
            confirmationOperation = ConfirmationOperation.DropItem;
            Mode = CharacterViewMode.Confirmation;
            Selection = 1;
            return;
        }
        if (confirmationOperation == ConfirmationOperation.SellItem)
        {
            CompleteSale();
            return;
        }
        if (confirmationOperation == ConfirmationOperation.IdentifyItem)
        {
            CompleteIdentification();
            return;
        }
        if (selectedItem is null || baseItems is null)
        {
            Status = baseItems is null
                ? "Dropping requires a loaded ITEMS file."
                : "No item is selected.";
            Mode = CharacterViewMode.Items;
            Selection = SelectedItemIndex();
            ItemActionSelection = 0;
            return;
        }
        var droppedIndex = SelectedItemIndex();
        CreateInventoryService().TryRemove(Character, selectedItem);
        Status = string.Empty;
        selectedItem = null;
        if (Character.Inventory.Count == 0)
        {
            ReturnToSheet();
        }
        else
        {
            Mode = CharacterViewMode.Items;
            Selection = Math.Min(
                droppedIndex,
                Character.Inventory.Count - 1);
            RefreshSheet();
        }
    }

    private void Halve(Item item)
    {
        if (baseItems is null)
        {
            Status = "Halving requires a loaded ITEMS file.";
            return;
        }
        var nextId = AllocateItemId();
        var split = CreateInventoryService()
            .TryHalve(Character, item, nextId);
        Status = split is null
            ? "Can't halve that"
            : string.Empty;
        RefreshSheet();
    }

    private void Join(Item item)
    {
        if (baseItems is null)
        {
            Status = "Joining requires a loaded ITEMS file.";
            return;
        }
        CreateInventoryService().JoinStacks(Character, item);
        Status = string.Empty;
        RefreshSheet();
    }

    private ItemRemovalAvailability CheckRemoval(Item item) =>
        new ItemInventoryService(
                new CharacterInventoryCalculator(
                    baseItems ?? EmptyCatalog()))
            .CheckRemoval(item);

    private void BeginMoneyTrade()
    {
        if (PartyMoneyTargets.Count == 0)
        {
            Status = "There is no other party member.";
            return;
        }
        moneyOperation = MoneyOperation.Trade;
        Mode = CharacterViewMode.MoneyTarget;
        Selection = 0;
        MoneyActionSelection = 0;
        Status = string.Empty;
    }

    private void SelectMoneyTarget()
    {
        selectedTarget = PartyMoneyTargets.ElementAt(Selection);
        Mode = CharacterViewMode.MoneyTypes;
        Selection = 0;
        MoneyActionSelection = 0;
    }

    private IReadOnlyList<CoinType> AvailableMoneyTypes() =>
        Enum.GetValues<CoinType>()
            .Where(type => (byte)type != 0 &&
                Character.Money[type] > 0)
            .ToArray();

    private IReadOnlyList<string> MoneyTypes() =>
        AvailableMoneyTypes()
            .Select(FormatMoneyRow)
            .ToArray();

    /// <summary>
    /// A coin menu row: Trade pads the name to 14 columns
    /// (viewchar.pas:TradeTreasureMenu, lines 964-968) and Drop right-aligns
    /// the amount in 18 (DropMoneyMenu, lines 1038-1042).
    /// </summary>
    private string FormatMoneyRow(CoinType type)
    {
        var name = type.ToString();
        var amount = Character.Money[type].ToString();
        return moneyOperation == MoneyOperation.Trade
            ? name.PadRight(14) + amount
            : name.PadRight(
                  Math.Max(name.Length, 18 - amount.Length)) +
              amount;
    }

    private IReadOnlyList<Character> PartyMoneyTargets =>
        party.Members;

    /// <summary>
    /// viewchar.pas:1057 Money.DropMoney (money.pas:387-393): the coins
    /// leave the character and, with a pool to receive them (loot or
    /// shop), are added to it.
    /// </summary>
    private bool DropMoney(CoinType type, long amount)
    {
        var result = money.Drop(
            Character,
            type,
            amount,
            Money.Empty,
            retainInPool: false);
        if (result.Succeeded)
        {
            moneyDropped?.Invoke(type, amount);
        }

        return result.Succeeded;
    }

    private void BeginMoneyAmount()
    {
        TextInput = string.Empty;
        Mode = CharacterViewMode.MoneyAmount;
        Status = string.Empty;
    }

    private void CompleteMoney()
    {
        if (selectedCoin is not { } type)
        {
            Status = "Enter a valid amount.";
            return;
        }
        var amount = TextInput.Length == 0
            ? 0
            : long.Parse(TextInput);
        if (amount > ushort.MaxValue)
        {
            Status = "Amount cannot exceed 65535.";
            return;
        }
        if (amount > Character.Money[type])
        {
            Status = "Amount exceeds available coins.";
            return;
        }
        var success = moneyOperation == MoneyOperation.Trade
            ? selectedTarget is not null &&
                money.Trade(
                    Character,
                    selectedTarget,
                    type,
                    amount)
            : DropMoney(type, amount);
        if (!success)
        {
            Status = moneyOperation == MoneyOperation.Trade
                ? "Overloaded"
                : "Money transfer failed.";
            return;
        }
        Status = string.Empty;
        RefreshSheet();
        if (AvailableMoneyTypes().Count == 0)
        {
            ReturnToSheet();
        }
        else
        {
            Mode = CharacterViewMode.MoneyTypes;
            Selection = 0;
            TextInput = string.Empty;
        }
    }

    /// <summary>
    /// viewchar.pas:SpellMenu(0, 0, ...) through magic.pas:GenerateSpellList
    /// (lines 717-786): the castable memorized spells by level, each level
    /// under its heading, a repeated spell once with its count.
    /// </summary>
    private bool BeginSpellMenu()
    {
        var rows = new SpellMenuListBuilder()
            .Build(
                Character,
                SpellMenuMode.Memorized,
                inCombat: inCombat)
            .Rows ?? [];
        if (rows.Count == 0)
        {
            return false;
        }
        spellMenu = new LabeledVerticalMenu(
            rows.Select(SpellMenuMembers.From).ToArray(),
            SpellMenuRows);
        spellCommands = new HorizontalMenuSession(spellMenu.CommandText);
        Mode = CharacterViewMode.Spells;
        Selection = 0;
        return true;
    }

    private void RunSpellCommand(char hotkey)
    {
        var menu = spellMenu!;
        switch (hotkey)
        {
            case 'N':
                menu.MovePage(down: true);
                break;
            case 'P':
                menu.MovePage(down: false);
                break;
            case 'E':
                spellMenu = null;
                spellCommands = null;
                ReturnToSheet();
                return;
        }
        // The command row is rebuilt each pass, keeping the highlighted
        // option unless it no longer exists (lines 205-206).
        var choice = spellCommands!.Selection;
        spellCommands = new HorizontalMenuSession(menu.CommandText);
        if (choice < spellCommands.Options.Count)
        {
            spellCommands.Select(choice);
        }
    }

    private void ReturnToSheet()
    {
        if (itemMenuOnly)
        {
            // UseItemMenu returns to its caller on Exit or when no items
            // are left (viewchar.pas:478).
            ExitRequested = true;
            return;
        }
        Mode = CharacterViewMode.Sheet;
        Selection = 0;
        RefreshSheet();
    }

    private void RefreshSheet()
    {
        try
        {
            Sheet = sheetBuilder.Build(
                Character,
                baseItems,
                party.Members.Any(
                    member => member.HasEffect(KnownEffectIds.DetectMagic)));
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or
                ArgumentException or OverflowException)
        {
            Sheet = sheetBuilder.Build(Character);
            Status = $"Character stats are partial: {exception.Message}";
        }
    }

    private ItemInventoryService CreateInventoryService() =>
        new(new CharacterInventoryCalculator(
            baseItems ?? throw new InvalidOperationException(
                "Inventory recalculation requires a loaded ITEMS file.")));

    private BaseItemCatalog EmptyCatalog() => new([]);

    private ItemId AllocateItemId()
    {
        var value = Character.Inventory.Count == 0
            ? 0
            : Character.Inventory.Max(item => item.Id.Value) + 1;
        return new(checked(value));
    }

    private int SelectedItemIndex()
    {
        if (selectedItem is null)
        {
            return 0;
        }
        for (var index = 0;
             index < Character.Inventory.Count;
             index++)
        {
            if (ReferenceEquals(
                    Character.Inventory[index],
                    selectedItem))
            {
                return index;
            }
        }
        return 0;
    }

    private Item? FindItem(ItemId? id) =>
        id is { } itemId
            ? Character.Inventory.FirstOrDefault(
                item => item.Id == itemId)
            : null;

    private string ItemLabel(Item item) =>
        ItemText(item, inventoryView: true);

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

    private static string MoneyTypeName(CoinType type) =>
        type switch
        {
            CoinType.Silver => "silver",
            CoinType.Copper => "Copper",
            CoinType.Bronze => "bronze",
            CoinType.Platinum => "platinum",
            CoinType.Steel => "steel",
            CoinType.Gems => "Gems",
            CoinType.Jewelry => "Jewelry",
            _ => type.ToString(),
        } + " ";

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

    private enum MoneyOperation
    {
        Trade,
        Drop,
    }

    private enum ItemOperation
    {
        Trade,
        Drop,
        Sell,
    }

    private enum ConfirmationOperation
    {
        LosePendingScribing,
        DropItem,
        SellItem,
        IdentifyItem,
    }
}
