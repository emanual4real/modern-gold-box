using ModernGoldBox.Core.Items;
using Krynn.Core.Items;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Items;

/// <summary>charhlp.pas (DKK) 461-520: the text PrintItemString builds for an item.</summary>
public static class ItemNames
{
    public const string EquippedText = " Yes ";
    public const string UnequippedText = " No  ";

    /// <summary>
    /// The item's name as the screens print it: the optional Yes/No column of an inventory list, a '*' when a party member
    /// detects magic and the item is magical or cursed, the quantity, then the name words from the third to the first with
    /// the plural 's' placed by the source's rules. Words still unidentified (the unidentified mask) are left out.
    /// </summary>
    /// <param name="inventory">True adds the equipped column.</param>
    /// <param name="detectMagic">True when some party member has the Detect Magic effect (charhlp.pas:477-483).</param>
    // SOURCE DEFECT: charhlp.pas:470 and 489-519 build the name into the item's own name field, so printing a name changes the item;
    // the port returns the text and leaves the item alone, which differs only in what the name field holds between prints.
    public static string Build(Item item, bool inventory, bool detectMagic)
    {
        ArgumentNullException.ThrowIfNull(item);
        return ItemNameRules.Build(
            inventory ? item.Equipped ? EquippedText : UnequippedText : "",
            detectMagic && (item.Plus > 0 || item.SaveBonus > 0 || item.Cursed),
            item.Quantity, item.NameIds, item.UnidentifiedMask, item.Type, id => ItemNameParts.Of(id), KrynnItemWords.Plurals);
    }
}
