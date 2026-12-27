namespace ModernGoldBox.Core.Items;

/// <summary>Selling and identifying an item in a shop (viewchar.pas:SellItem and IdentifyItem). Paying is each game's coins.</summary>
public static class ItemServiceRules
{
    /// <summary>The fee for identifying an item, in steel; it is paid as a purchase is (<see cref="ShopPaymentRules"/>).</summary>
    public const int IdentificationFee = 100;

    /// <summary>
    /// What a shop offers: half the item's value; for a stack, that times its quantity, divided by
    /// <paramref name="unitsPerValue"/> (how many units of a stack the value covers is the game's).
    /// </summary>
    public static ushort SalePrice(ushort value, byte quantity, byte unitsPerValue = 1)
    {
        var price = (ushort)(value / 2);
        // Both sources multiply in a Word.
        return quantity > 1 ? (ushort)(unchecked((ushort)(price * quantity)) / unitsPerValue) : price;
    }

    /// <summary>Identifying an item with this unidentified mask tells something new: a name part is still hidden.</summary>
    public static bool HasHiddenName(byte unidentifiedMask) => (unidentifiedMask & 0x07) != 0;

    /// <summary>The mask with every name part known.</summary>
    public static byte Identified(byte unidentifiedMask) => (byte)(unidentifiedMask & 0xF8);
}
