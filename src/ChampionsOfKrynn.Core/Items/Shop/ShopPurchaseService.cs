using ChampionsOfKrynn.Core.Characters;

using ModernGoldBox.Core.Items;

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
        // DECIDED (user, 2026-12-26; SH-3): a buyer who is short pays all they have and the pool pays the rest, as in Death
        // Knights of Krynn. In the source the pool then pays the whole price (shop.pas:173-187).
        var payFromPool = characterValue < price;
        var poolValue = payFromPool
            ? MoneyRules.CoinValueInSteel(pool)
            : 0;
        if (!ShopPaymentRules.TryPay(price, characterValue, poolValue, out var buyerLeft, out var poolLeft))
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
            pool = MoneyRules.CoinsInSteel(pool, unchecked((ushort)poolLeft));
        }

        // A buyer with less than a steel piece keeps their small coins.
        if (buyerLeft != characterValue)
        {
            MoneyRules.SetCharacterMoney(
                buyer,
                MoneyRules.CoinsInSteel(buyer.Money, unchecked((ushort)buyerLeft)));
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
        if (inventory.CannotCarry(owner, item, mayStack: true))
        {
            copy = null;
            return false;
        }

        // DECIDED (user, 2026-12-24; VC-5): CoK's shop.pas:100-126 leaves a bought stack separate; as DKK's (shop.pas:81-90
        // there) it takes in the matching stacks.
        var hadItems = owner.Inventory.Count > 0;
        copy = inventory.AddCopy(owner, item);
        if (copy.Quantity > 0 && hadItems)
        {
            inventory.JoinStacks(owner, copy);
        }

        equipment.Recalculate(owner);
        return true;
    }
}
