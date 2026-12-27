using ModernGoldBox.Core.Items;
using System.Text;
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
        var name = new StringBuilder();
        if (inventory)
        {
            name.Append(item.Equipped ? EquippedText : UnequippedText);
        }
        if (detectMagic && (item.Plus > 0 || item.SaveBonus > 0 || item.Cursed))
        {
            name.Append("* ");
        }
        if (item.Quantity > 0)
        {
            name.Append(item.Quantity).Append(' ');
        }
        var mask = 0;
        for (var part = 1; part <= 3; part++)
        {
            if (item.NameIds[part - 1] != 0 && ((item.UnidentifiedMask >> (3 - part)) & 1) == 0)
            {
                mask += 1 << (part - 1);
            }
        }
        var pluralAdded = false;
        for (var part = 3; part >= 1; part--)
        {
            if (((mask >> (part - 1)) & 1) == 0)
            {
                continue;
            }
            name.Append(ItemNameParts.Of(item.NameIds[part - 1]));
            if (item.Quantity < 2 || pluralAdded)
            {
                name.Append(' ');
            }
            else if ((1 << (part - 1)) == mask
                || (part == 1 && mask > 4 && item.Type != 55)
                || (part == 2 && (mask & 1) == 0)
                || (part == 3 && item.Type == 55)
                || ((item.Type == 30 || item.Type == 5 || item.Type == 12) && item.NameIds[2] != 93))
            {
                name.Append("s ");
                pluralAdded = true;
            }
            else
            {
                name.Append(' ');
            }
        }
        return name.ToString();
    }
}
