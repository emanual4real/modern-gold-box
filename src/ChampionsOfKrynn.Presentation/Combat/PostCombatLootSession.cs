using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class PostCombatLootSession
{
    private static readonly CoinType[] CoinTypes =
        Enum.GetValues<CoinType>();
    private static readonly SpellId[] DetectSpells =
    [
        new(5),
        new(11),
        new(77),
        new(103),
    ];

    private readonly Party party;
    private readonly PartyMoneyService money = new();
    private readonly ShopPurchaseService? shop;
    private readonly CampSpellHandlerDispatcher detectionSpells;
    private readonly List<Item> items;

    public PostCombatLootSession(
        Party party,
        PostCombatLoot loot,
        BaseItemCatalog? itemCatalog = null,
        IRandom? random = null)
    {
        this.party =
            party ?? throw new ArgumentNullException(nameof(party));
        ArgumentNullException.ThrowIfNull(loot);
        Money = loot.Money;
        items = loot.Items.ToList();
        detectionSpells = new(
            random ?? new SystemRandom());
        if (itemCatalog is not null)
        {
            shop = new(
                new ItemInventoryService(
                    new CharacterInventoryCalculator(itemCatalog)),
                new EquipmentRecalculationService(itemCatalog));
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

    public bool DetectMagic()
    {
        if (party.Current is not { } caster ||
            FindDetectSpell() is not { } spell ||
            items.Count == 0)
        {
            Status = "No Detect Magic spell.";
            return false;
        }

        if (!caster.Spells.RemoveMemorized(spell))
        {
            Status = "No Detect Magic spell.";
            return false;
        }
        detectionSpells.Dispatch(
            caster,
            [caster],
            spell);
        Status = "Detect Magic cast.";
        return true;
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
