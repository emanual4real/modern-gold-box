using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Items.Shop;

public static class ShopPricingRules
{
    public static ushort ListingPrice(Item item, byte priceLevel)
    {
        ArgumentNullException.ThrowIfNull(item);
        var value = item.EnsureShopValue();
        return priceLevel switch
        {
            1 => (ushort)(value / 16),
            2 => (ushort)(value / 8),
            4 => (ushort)(value / 4),
            8 => (ushort)(value / 2),
            32 => Multiply(value, 2),
            64 => Multiply(value, 4),
            128 => Multiply(value, 8),
            _ => value,
        };
    }

    public static bool TryPurchasePrice(
        Item item,
        byte priceLevel,
        out ushort price)
    {
        ArgumentNullException.ThrowIfNull(item);
        var value = item.EnsureShopValue();
        switch (priceLevel)
        {
            case 1:
                price = (ushort)(value / 16);
                return true;
            case 2:
                price = (ushort)(value / 8);
                return true;
            case 4:
                price = (ushort)(value / 4);
                return true;
            case 8:
                price = (ushort)(value / 2);
                return true;
            case 16:
                price = value;
                return true;
            case 32:
                price = Multiply(value, 2);
                return true;
            case 64:
                price = Multiply(value, 4);
                return true;
            case 128:
                price = Multiply(value, 8);
                return true;
            default:
                price = 0;
                return false;
        }
    }

    private static ushort Multiply(ushort value, int multiplier) =>
        unchecked((ushort)(value * multiplier));
}
