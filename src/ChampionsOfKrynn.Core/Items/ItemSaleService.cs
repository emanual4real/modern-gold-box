using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Items;

public sealed class ItemSaleService
{
    private readonly ItemInventoryService inventory;
    private readonly PartyMoneyService money;

    public ItemSaleService(
        ItemInventoryService inventory,
        PartyMoneyService? money = null)
    {
        this.inventory = inventory ??
            throw new ArgumentNullException(nameof(inventory));
        this.money = money ?? new();
    }

    public ushort Quote(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var price = item.Value == 0
            ? (ushort)0
            : (ushort)(item.Value / 2);
        if (item.Quantity <= 1)
        {
            return price;
        }

        // Pascal's `or` condition is always true for a single item type.
        return unchecked((ushort)(
            unchecked((ushort)(price * item.Quantity)) / 20));
    }

    public MoneyTransferResult Sell(
        Character seller,
        Item item,
        Money pool)
    {
        ArgumentNullException.ThrowIfNull(seller);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(pool);
        if (!seller.Inventory.Contains(item))
        {
            return new(false, 0, pool);
        }

        var price = Quote(item);
        if (!inventory.TryRemove(seller, item))
        {
            throw new InvalidOperationException(
                $"Item {item.Id.Value} disappeared during sale.");
        }

        return money.GiveSteel(seller, price, pool);
    }
}
