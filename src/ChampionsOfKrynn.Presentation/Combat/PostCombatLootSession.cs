using Krynn.Core.Spells;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class PostCombatLootSession
{
    private static readonly CoinType[] CoinTypes =
        Enum.GetValues<CoinType>();
    private static readonly SpellId[] DetectSpells =
    [
        new(SpellKind.DetectMagicCleric),
        new(SpellKind.DetectMagicMage),
        new(SpellKind.DetectMagicDruid),
        new(KrynnSpells.DetectMagicGift),
    ];

    private readonly Party party;
    private readonly PartyMoneyService money = new();
    private readonly ShopPurchaseService? shop;
    private readonly CampCastCommand castSpell;
    private readonly List<Item> items;

    public PostCombatLootSession(
        Party party,
        PostCombatLoot loot,
        BaseItemCatalog? itemCatalog = null,
        IRandom? random = null,
        Krynn.Core.Moons.IRobeMoonSource? moon = null)
    {
        this.party =
            party ?? throw new ArgumentNullException(nameof(party));
        ArgumentNullException.ThrowIfNull(loot);
        Money = loot.Money;
        items = loot.Items.ToList();
        random ??= new SystemRandom();
        var recalculation = itemCatalog is null
            ? null
            : new EquipmentRecalculationService(itemCatalog);
        castSpell = new(random, statsRecalculation: recalculation, moon: moon);
        if (itemCatalog is not null)
        {
            shop = new(
                new ItemInventoryService(
                    new CharacterInventoryCalculator(itemCatalog)),
                recalculation!);
        }
    }

    public Money Money { get; private set; }
    public IReadOnlyList<Item> Items => items;
    public bool HasTreasure =>
        Money != Money.Empty || items.Count > 0;
    public Character? CurrentCharacter => party.Current;
    public int CoinSelection { get; private set; }
    public int ItemSelection { get; private set; }
    public CoinType SelectedCoin => CoinTypes[CoinSelection];
    public string Status { get; private set; } =
        "Choose treasure to take.";
    public bool CanDetectMagic =>
        items.Count > 0 &&
        FindDetectSpell() is not null;
    /// <summary>
    /// The messages of the last Detect: the miscast message
    /// (magic.pas:935-941) and the spell's own target messages.
    /// </summary>
    public IReadOnlyList<SpellPresentationEvent> CastEvents
    {
        get;
        private set;
    } = [];

    public bool DetectsMagic =>
        party.Members.Any(member =>
            member.HasEffect(
                KnownEffectIds.DetectMagic));

    public bool SelectPreviousPartyMember() =>
        party.SelectPrevious();

    public bool SelectNextPartyMember() =>
        party.SelectNext();

    public void MoveCoinSelection(int amount) =>
        CoinSelection = MoveSelection(
            CoinSelection,
            amount,
            CoinTypes.Length);

    public void MoveItemSelection(int amount)
    {
        if (items.Count == 0)
        {
            return;
        }
        ItemSelection = MoveSelection(
            ItemSelection,
            amount,
            items.Count);
    }

    public MoneyTransferResult TakeSelectedMoney()
    {
        var coin = SelectedCoin;
        return TakeMoney(coin, Money[coin]);
    }

    public bool TryTakeMoney(string amountText)
    {
        if (!long.TryParse(amountText, out var requested) ||
            requested < 0)
        {
            Status = "Enter an amount.";
            return false;
        }

        var result = TakeMoney(SelectedCoin, requested);
        return result.Succeeded;
    }

    public MoneyTransferResult TakeMoney(
        CoinType coin,
        long requested)
    {
        if (party.Current is not { } current)
        {
            return new(false, 0, Money);
        }

        var result = money.Take(
            current,
            coin,
            requested,
            Money);
        Money = result.Pool;
        Status = result.Succeeded
            ? $"Took {result.Amount} {coin}."
            : "Cannot carry that money.";
        return result;
    }

    public bool TakeSelectedItem() =>
        TakeItem(ItemSelection);

    public string ItemPrefix(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return DetectsMagic &&
               (item.Plus > 0 ||
                item.SaveBonus > 0 ||
                item.Cursed)
            ? "* "
            : string.Empty;
    }

    /// <summary>
    /// postcbt.pas:494: Detect runs Magic.CastSpell(detectSpell, 0, 0, ext)
    /// with the spell LootMenu found (lines 470-480). The detect spells
    /// all have targeting 1, so NoncombatCastTargetMenu takes the caster
    /// (magic.pas:881-885). ai 0 prints no "casts" message (lines
    /// 943-944); a miscast (lines 935-941) keeps the spell.
    /// </summary>
    public bool DetectMagic()
    {
        CastEvents = [];
        if (party.Current is not { } caster ||
            FindDetectSpell() is not { } spell ||
            items.Count == 0)
        {
            Status = "No Detect Magic spell.";
            return false;
        }

        var result = castSpell.Execute(
            caster,
            [caster],
            spell,
            SpellCastSource.Memorized,
            new CampCastDecision(
                AnnounceCast: false,
                CampMenuChecked: true));
        CastEvents = result.PresentationEvents ?? [];
        Status = result.Succeeded
            ? "Detect Magic cast."
            : result.FailureReason ?? "Detect Magic failed.";
        return result.Succeeded;
    }

    public bool TakeItem(int index)
    {
        if ((uint)index >= (uint)items.Count ||
            party.Current is not { } current)
        {
            Status = "No item is selected.";
            return false;
        }
        if (shop is null)
        {
            Status = "Item catalog is not available.";
            return false;
        }

        if (!shop.GiveItemCopyToCreature(
                current,
                items[index],
                out _))
        {
            // shop.pas:GiveItemCopyToCreature, line 106.
            Status = "OverLoaded";
            return false;
        }

        items.RemoveAt(index);
        ItemSelection = items.Count == 0
            ? 0
            : Math.Min(ItemSelection, items.Count - 1);
        Status = "Item taken.";
        return true;
    }

    /// <summary>
    /// money.pas:387-393 DropMoney in the LOOT interface state
    /// (postcbt.pas:654): money a character drops from View
    /// (postcbt.pas:490, viewchar.pas:1057) is added to treasureMoney.
    /// Items dropped there are not added to the treasure list.
    /// </summary>
    public void AddDroppedMoney(CoinType type, long amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        Money = Money.With(type, checked(Money[type] + amount));
    }

    public void PoolPartyMoney()
    {
        Money = money.Pool(party, Money);
        Status = "Party money pooled.";
    }

    public void SharePartyMoney()
    {
        Money = money.Share(party, Money);
        Status = "Money shared.";
    }

    public PostCombatLoot RemainingLoot() =>
        new(Money, items.ToArray());

    private SpellId? FindDetectSpell()
    {
        if (party.Current is not { InPlay: true } current)
        {
            return null;
        }
        foreach (var memorized in current.Spells.Memorized)
        {
            if (memorized is { Pending: false } &&
                DetectSpells.Contains(memorized.Spell))
            {
                return memorized.Spell;
            }
        }
        return null;
    }

    private static int MoveSelection(
        int current,
        int amount,
        int count)
    {
        if (count == 0)
        {
            return 0;
        }
        return SelectionCursor.Move(current, amount, count);
    }
}
