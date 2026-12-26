using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core.Items;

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
        // The source's stack test uses `or` where `and` was meant (viewchar.pas:842), so arrows and quarrels also go by 20.
        return ItemServiceRules.SalePrice(item.Value, item.Quantity, unitsPerValue: 20);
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
