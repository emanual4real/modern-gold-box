using System.Text;

namespace ModernGoldBox.Core.Items;

/// <summary>Where a game places the plural "s" differently.</summary>
/// <param name="ThirdPartType">The item type that pluralizes its third name part and not its first.</param>
/// <param name="PlainNameId">A third name id that keeps ammunition from pluralizing each part (silver).</param>
/// <param name="AmmunitionTypes">The item types whose first shown part takes the "s".</param>
public sealed record ItemNamePlurals(byte ThirdPartType, byte PlainNameId, IReadOnlyList<byte> AmmunitionTypes);

/// <summary>
/// The text of an item's line: CoK and DKK charhlp.pas:PrintItemString (DKK 461-520) and PoR RES12.PAS:417-471,
/// FormatItemLine. Each game supplies its words and columns.
/// </summary>
public static class ItemNameRules
{
    private const int ThirdNameBit = 4;

    /// <summary>
    /// The column, a "* " when marked, the quantity, then the name words from the third to the first with the plural "s"
    /// placed once. Words still hidden by the unidentified mask are left out. A space follows each word.
    /// </summary>
    /// <param name="column">The readied column of an item list, or empty.</param>
    /// <param name="marked">Someone detects magic and the item is magical or cursed.</param>
    /// <param name="showQuantity">False leaves a quantity above 0 out of the text; it still makes the name plural.</param>
    /// <param name="word">The word of a name id above 0.</param>
    public static string Build(
        string column, bool marked, byte quantity, IReadOnlyList<byte> nameIds, byte unidentifiedMask, byte type,
        Func<byte, string> word, ItemNamePlurals plurals, bool showQuantity = true)
    {
        ArgumentNullException.ThrowIfNull(nameIds);
        ArgumentNullException.ThrowIfNull(word);
        ArgumentNullException.ThrowIfNull(plurals);
        var name = new StringBuilder(column);
        if (marked)
        {
            name.Append("* ");
        }
        if (quantity > 0 && showQuantity)
        {
            name.Append(quantity).Append(' ');
        }
        var mask = 0;
        for (var part = 1; part <= 3; part++)
        {
            if (nameIds[part - 1] != 0 && ((unidentifiedMask >> (3 - part)) & 1) == 0)
            {
                mask |= 1 << (part - 1);
            }
        }
        var plural = false;
        for (var part = 3; part >= 1; part--)
        {
            if ((mask & (1 << (part - 1))) == 0)
            {
                continue;
            }
            name.Append(word(nameIds[part - 1]));
            if (quantity >= 2 && !plural &&
                ((1 << (part - 1)) == mask ||
                 (part == 1 && mask > ThirdNameBit && type != plurals.ThirdPartType) ||
                 (part == 2 && (mask & 1) == 0) ||
                 (part == 3 && type == plurals.ThirdPartType) ||
                 (plurals.AmmunitionTypes.Contains(type) && nameIds[2] != plurals.PlainNameId)))
            {
                name.Append('s');
                plural = true;
            }
            name.Append(' ');
        }
        return name.ToString();
    }
}
