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
        var text = inventoryView
            ? item.Equipped
                ? "Yes  "
                : "No   "
            : string.Empty;
        if (detectMagic &&
            (item.Plus > 0 ||
             item.SaveBonus > 0 ||
             item.Cursed))
        {
            text += "* ";
        }
        var scrollCountInName = item.Variant is ScrollData &&
            item.FirstNameId is 100 or 101 or 102;
        if (item.Quantity > 0 && !scrollCountInName)
        {
            text += item.Quantity + " ";
        }

        var ids = new byte[]
        {
            item.FirstNameId,
            item.SecondNameId,
            item.ThirdNameId,
        };
        var identificationMask = 0;
        for (var component = 0;
             component < ids.Length;
             component++)
        {
            if (ids[component] != 0 &&
                ((item.UnidentifiedMask >>
                  (2 - component)) & 1) == 0)
            {
                identificationMask |=
                    1 << component;
            }
        }
        var appended = false;
        for (var component = 2;
             component >= 0;
             component--)
        {
            var componentMask =
                1 << component;
            if ((identificationMask &
                 componentMask) == 0)
            {
                continue;
            }
            text += KrynnItemNameParts.Get(
                ids[component]);
            if (item.Quantity < 2 || appended)
            {
                text += " ";
                continue;
            }
            if (componentMask ==
                    identificationMask ||
                component == 0 &&
                    identificationMask > 4 &&
                    item.Type.Value != 55 ||
                component == 1 &&
                    (identificationMask & 1) == 0 ||
                component == 2 &&
                    item.Type.Value == 55 ||
                item.Type.Value is 30 or 5 or 12 &&
                    ids[2] != 93)
            {
                text += "s ";
                appended = true;
            }
            else
            {
                text += " ";
            }
        }
        return text.TrimEnd();
    }
}
