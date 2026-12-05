using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Items.Shop;

public sealed class ShopPurchaseService
{
    private readonly ItemInventoryService inventory;
    private readonly EquipmentRecalculationService equipment;

    public ShopPurchaseService(
        ItemInventoryService inventory,
        EquipmentRecalculationService equipment)
    {
        this.inventory = inventory ??
            throw new ArgumentNullException(nameof(inventory));
        this.equipment = equipment ??
            throw new ArgumentNullException(nameof(equipment));
    }

    public ShopPurchaseResult Buy(
        Character buyer,
        Item stockItem,
        Money pool,
        byte priceLevel)
    {
        ArgumentNullException.ThrowIfNull(buyer);
        ArgumentNullException.ThrowIfNull(stockItem);
        ArgumentNullException.ThrowIfNull(pool);

        if (!ShopPricingRules.TryPurchasePrice(
                stockItem,
                priceLevel,
                out var price))
        {
            return new(
                ShopPurchaseOutcome.UnsupportedPriceLevel,
                pool,
                null,
                null);
        }

        var characterValue = unchecked(
            (ushort)MoneyRules.CoinValueInSteel(buyer.Money));
        var payFromPool = characterValue < price;
        var poolValue = payFromPool
            ? MoneyRules.CoinValueInSteel(pool)
            : 0;
        if (payFromPool && poolValue < price)
        {
            return new(
                ShopPurchaseOutcome.InsufficientFunds,
                pool,
                price,
                null);
        }

        if (!GiveItemCopyToCreature(buyer, stockItem, out var copy))
        {
            return new(
                ShopPurchaseOutcome.Overloaded,
                pool,
                price,
                null);
        }

        if (payFromPool)
        {
            pool = MoneyRules.CoinsInSteel(
                pool,
                unchecked((ushort)(poolValue - price)));
        }
        else
        {
            MoneyRules.SetCharacterMoney(
                buyer,
                MoneyRules.CoinsInSteel(
                    buyer.Money,
                    unchecked((ushort)(characterValue - price))));
        }

        return new(ShopPurchaseOutcome.Bought, pool, price, copy);
    }

    public bool GiveItemCopyToCreature(
        Character owner,
        Item item,
        out Item? copy)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(item);
        if (inventory.CannotCarry(owner, item))
        {
            copy = null;
            return false;
        }

        copy = inventory.AddCopy(owner, item);
        equipment.Recalculate(owner);
        return true;
    }
}
