using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core.Items;

namespace ChampionsOfKrynn.Core.Items.Shop;

// DECIDED (user, 2026-12-26; SH-1 and SH-2): a stack costs its value times its quantity over 20, as it sells
// (viewchar.pas:836-846), and nothing costs less than 1. The source charges an item's value once, whatever its quantity, and a
// price may be 0 (shop.pas:154-163); it also wraps a multiplied price at 16 bits, which is not done here.
public static class ShopPricingRules
{
    /// <summary>A stackable item's value is the price of this many.</summary>
    private const byte UnitsPerValue = 20;

    public static int ListingPrice(Item item, byte priceLevel)
    {
        ArgumentNullException.ThrowIfNull(item);
        return ShopPriceLevels.Price(item.EnsureShopValue(), item.Quantity, priceLevel, UnitsPerValue);
    }

    /// <summary>False, with no price, for a price level outside the table: this game sells nothing at it.</summary>
    public static bool TryPurchasePrice(
        Item item,
        byte priceLevel,
        out int price)
    {
        ArgumentNullException.ThrowIfNull(item);
        var known = ShopPriceLevels.TryScale(item.EnsureShopValue(), priceLevel, out _);
        price = known ? ListingPrice(item, priceLevel) : 0;
        return known;
    }
}
