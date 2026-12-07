using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class PostCombatLootSession
{
    private readonly Party party;
    private readonly PartyMoneyService money = new();
    private readonly ShopPurchaseService? shop;
    private readonly List<Item> items;

    public PostCombatLootSession(
        Party party,
        PostCombatLoot loot,
        BaseItemCatalog? itemCatalog = null)
    {
        this.party =
            party ?? throw new ArgumentNullException(nameof(party));
        ArgumentNullException.ThrowIfNull(loot);
        Money = loot.Money;
        items = loot.Items.ToList();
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

    public bool SelectPreviousPartyMember() =>
        party.SelectPrevious();

    public bool SelectNextPartyMember() =>
        party.SelectNext();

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
        return result;
    }

    public bool TakeItem(int index)
    {
        if ((uint)index >= (uint)items.Count ||
            party.Current is not { } current)
        {
            return false;
        }
        if (shop is null)
        {
            return false;
        }

        if (!shop.GiveItemCopyToCreature(
                current,
                items[index],
                out _))
        {
            return false;
        }

        items.RemoveAt(index);
        return true;
    }

    public void PoolPartyMoney() =>
        Money = money.Pool(party, Money);

    public void SharePartyMoney() =>
        Money = money.Share(party, Money);

    public PostCombatLoot RemainingLoot() =>
        new(Money, items.ToArray());
}
