namespace ModernGoldBox.Core.Items;

/// <summary>
/// The shop's price levels (shop.pas:ShopBuyMenu, CoK 154-163, DKK 128-137) and the price of an item. How many units of a stack an
/// item's value covers is the game's.
/// </summary>
public static class ShopPriceLevels
{
    /// <summary>
    /// The price of an item (DKK shop.pas:56-66, 128-140): its value at the price level, a value of 0 counting as 1; a stack
    /// costs its quantity times as much, divided by <paramref name="unitsPerValue"/>; nothing costs less than 1. A level outside the table gives the plain value.
    /// </summary>
    // DECIDED (user, 2026-12-23, Fix; SH-D3): the source multiplies in 16 bits, so a dear stack wraps to a low price; the price
    // is worked out in 32 bits.
    public static int Price(ushort value, byte quantity, byte level, byte unitsPerValue = 1)
    {
        TryScale(value == 0 ? (ushort)1 : value, level, out var price);
        if (quantity > 1)
        {
            price = price * quantity / unitsPerValue;
        }

        return Math.Max(price, 1);
    }

    /// <summary>
    /// An item's value at a price level: levels 1, 2, 4 and 8 divide it by 16, 8, 4 and 2; $10 is the value; $20, $40 and $80
    /// multiply it by 2, 4 and 8. False, with the plain value, for any other level.
    /// </summary>
    public static bool TryScale(ushort value, byte level, out int price)
    {
        price = level switch
        {
            1 => value / 16,
            2 => value / 8,
            4 => value / 4,
            8 => value / 2,
            0x20 => value * 2,
            0x40 => value * 4,
            0x80 => value * 8,
            _ => value,
        };
        return level is 1 or 2 or 4 or 8 or 0x10 or 0x20 or 0x40 or 0x80;
    }
}
