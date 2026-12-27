using ModernGoldBox.Core.Items;
using Item = ChampionsOfKrynn.Core.Items.Item;
using Krynn.Core.Items;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Formats.Items;

public static class ItemDisplayNameService
{
    public static string Format(
        Item item,
        bool detectMagic = false,
        bool inventoryView = false)
    {
        ArgumentNullException.ThrowIfNull(item);
        var scrollCountInName = item.Variant is ScrollData &&
            item.FirstNameId is 100 or 101 or 102;
        return ItemNameRules.Build(
            inventoryView ? item.Equipped ? "Yes  " : "No   " : "",
            detectMagic && (item.Plus > 0 || item.SaveBonus > 0 || item.Cursed),
            item.Quantity, [item.FirstNameId, item.SecondNameId, item.ThirdNameId], item.UnidentifiedMask,
            checked((byte)item.Type.Value), id => KrynnItemNameParts.Get(id), KrynnItemWords.Plurals,
            showQuantity: !scrollCountInName).TrimEnd();
    }
}
